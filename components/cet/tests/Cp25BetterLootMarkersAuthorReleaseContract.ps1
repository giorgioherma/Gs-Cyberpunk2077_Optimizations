param([Parameter(Mandatory=$true)][string]$ResolverRoot,
      [Parameter(Mandatory=$true)][string]$LegacyOwner,
      [Parameter(Mandatory=$true)][string]$OutputRoot)
$ErrorActionPreference='Stop'
$root=(New-Item -ItemType Directory -Force $OutputRoot).FullName
$exe=Join-Path (Resolve-Path $ResolverRoot).Path 'G-CET-Resolver.exe'
$asset=Join-Path $root 'author.zip'
Invoke-WebRequest -Uri 'https://github.com/rodikh/BetterLootMarkers-Cyberpunk-mod/releases/download/1.4.1/BetterLootMarkers-1.4.1.zip' -OutFile $asset
if((Get-FileHash $asset -Algorithm SHA256).Hash.ToLowerInvariant() -ne 'e0f77b22e12f913929b31baa0e442833ae9c9a196718d3bb5bf4a9cd15cb3d49'){throw 'AUTHOR_ASSET_HASH_MISMATCH'}
Expand-Archive -LiteralPath $asset -DestinationPath (Join-Path $root 'author')
$entry=@(Get-ChildItem (Join-Path $root 'author') -Recurse -File -Filter init.lua | Where-Object{(Get-Content $_.FullName -Raw).Contains('function BetterLootMarkers.ResolveHighestQualityByCategory')})
if($entry.Count -ne 1){throw 'AUTHOR_ENTRYPOINT_NOT_UNIQUE'}
$author=$entry[0].Directory.FullName
$cap=Join-Path $root 'capture'
New-Item -ItemType Directory -Force $cap|Out-Null
# Deliberately synthetic ranking input exercises the existing production
# resolver/generator pipeline, not a claimed live performance capture.
@{schemaVersion='2.0';callbacks=@(@{registrationId=1;owner='BetterLootMarkers';infrastructure=$false;kind='event';target='onUpdate';source=@{file='init.lua';lineStart=1;lineEnd=1000};callsPerSecond=120;exclusiveMsPerSecond=8;globalWorkSharePct=10;familyWorkSharePct=100;avgExclusiveUs=66.6;maxExclusiveMs=1;spikeCount=0});optimizerEvidence=@()} |
 ConvertTo-Json -Depth 20|Set-Content (Join-Path $cap 'CET_Resolver_Input.json') -Encoding utf8
$ruleIds=@('better-loot-markers','better-loot-markers-category-no-temporary-table')
function Invoke-Case([string]$Name,[string]$OwnerRoot,[string]$Source,[string[]]$Expected,[string]$TickSource=''){
 $case=Join-Path $root $Name
 $mods=Join-Path $case 'mods'
 $owner=Join-Path $mods 'BetterLootMarkers'
 New-Item -ItemType Directory -Force $owner,(Join-Path $mods '0-Engine')|Out-Null
 Copy-Item (Join-Path $OwnerRoot '*') $owner -Recurse -Force
 [IO.File]::WriteAllText((Join-Path $owner 'init.lua'),$Source)
 if($TickSource){[IO.File]::WriteAllText((Join-Path $owner 'Modules/ImmersiveMode.lua'),$TickSource)}
 $encoded=(Get-Content (Join-Path $ResolverRoot 'runtime/0-Engine/fixed-init.lua.gz.b64') -Raw).Trim()
 $stream=[IO.MemoryStream]::new([Convert]::FromBase64String($encoded))
 $gzip=[IO.Compression.GZipStream]::new($stream,[IO.Compression.CompressionMode]::Decompress)
 $out=[IO.MemoryStream]::new()
 try{$gzip.CopyTo($out);[IO.File]::WriteAllBytes((Join-Path $mods '0-Engine/init.lua'),$out.ToArray())}finally{$gzip.Dispose();$out.Dispose();$stream.Dispose()}
 $before=@(Get-ChildItem $owner -File -Recurse|Sort-Object FullName|ForEach-Object{(Get-FileHash $_.FullName).Hash})
 $raw=@(& $exe --capture $cap --mods $mods --generate-pass --pass-output (Join-Path $case 'pass.zip') --json 2>$null)
 $result=if($raw.Count){($raw -join [char]10)|ConvertFrom-Json}else{$null}
 $after=@(Get-ChildItem $owner -File -Recurse|Sort-Object FullName|ForEach-Object{(Get-FileHash $_.FullName).Hash})
 if(Compare-Object $before $after -SyncWindow 0){throw "$Name changed live owner source"}
 $applied=@()
 $output=$Source
 if($result -and $result.ok -and $result.pass.ManifestPath -and (Test-Path $result.pass.ManifestPath)){
  $manifest=Get-Content $result.pass.ManifestPath -Raw|ConvertFrom-Json
  $applied=@($manifest.transforms|Where-Object{$_.type -eq 'SEMANTIC_RULE' -and $_.RuleId -in $ruleIds}|ForEach-Object{$_.RuleId})
  if($result.pass.ZipPath -and (Test-Path $result.pass.ZipPath)){
   $zip=[IO.Compression.ZipFile]::OpenRead([string]$result.pass.ZipPath)
   try{
    $item=@($zip.Entries|Where-Object{$_.FullName.Replace('\','/').EndsWith('BetterLootMarkers/init.lua',[StringComparison]::OrdinalIgnoreCase)})
    if($item.Count -eq 1){$reader=[IO.StreamReader]::new($item[0].Open());try{$output=$reader.ReadToEnd()}finally{$reader.Dispose()}}
    elseif($item.Count -gt 1){throw "$Name duplicate output files"}
   }finally{$zip.Dispose()}
  }
 }
 if((@($applied|Sort-Object) -join ',') -ne (@($Expected|Sort-Object) -join ',')){throw "$Name wrong applied rules: $($applied -join ',') expected $($Expected -join ',')"}
 if($Expected.Count -gt 0 -and $output -eq $Source){throw "$Name no actual generated source"}
 [IO.File]::WriteAllText((Join-Path $case 'before.lua'),$Source)
 [IO.File]::WriteAllText((Join-Path $case 'after.lua'),$output)
 Write-Host "$Name PASS: $($applied -join ',')"
 return $output
}
$stock=Get-Content (Join-Path $author 'init.lua') -Raw
$legacy=Get-Content (Join-Path $LegacyOwner 'init.lua') -Raw
$done=Invoke-Case 'author-stock' $author $stock $ruleIds
$oldDone=Invoke-Case 'legacy-stock' $LegacyOwner $legacy $ruleIds
$null=Invoke-Case 'author-repeat' $author $done @()
$null=Invoke-Case 'legacy-repeat' $LegacyOwner $oldDone @()
# Independent stages must compose from either partial state.
$partial=[regex]::Replace($stock,'(?m)^([ \t]*)BetterLootMarkers\.ImmersiveMode\.Tick\(dt\)[ \t]*(?=\r?$)',{
 param($m)
 $i=$m.Groups[1].Value
 return $i+'if BetterLootMarkers.Settings.immersiveMode then' + [char]10 + $i+'    BetterLootMarkers.ImmersiveMode.Tick(dt)' + [char]10 + $i+'end'
})
if($partial -eq $stock){throw 'PARTIAL_FIXTURE_ANCHOR'}
$null=Invoke-Case 'author-partial-gate' $author $partial @($ruleIds[1])

$partialCategory=[regex]::Replace($done,'(?m)^([ \t]*)if BetterLootMarkers\.Settings\.immersiveMode then[ \t]*\r?\n[ \t]+BetterLootMarkers\.ImmersiveMode\.Tick\(dt\)[ \t]*\r?\n\1end[ \t]*(?=\r?$)',{
 param($m)
 return $m.Groups[1].Value+'BetterLootMarkers.ImmersiveMode.Tick(dt)'
})
if($partialCategory -eq $done){throw 'CATEGORY_PARTIAL_FIXTURE_ANCHOR'}
$null=Invoke-Case 'author-partial-category' $author $partialCategory @($ruleIds[0])
$badTick=(Get-Content (Join-Path $author 'Modules/ImmersiveMode.lua') -Raw).Replace('if not BetterLootMarkers.Settings.immersiveMode then','if BetterLootMarkers.Settings.immersiveMode then')
$null=Invoke-Case 'author-tick-drift' $author $stock @($ruleIds[1]) $badTick

$changed=$stock.Replace('return BetterLootMarkers.ItemTypes.Qualities[qualityValue] or -1','return BetterLootMarkers.ItemTypes.Qualities[qualityValue] or -2')
if($changed -eq $stock){throw 'SCORER_DRIFT_FIXTURE_ANCHOR'}
$null=Invoke-Case 'author-scorer-drift' $author $changed @($ruleIds[0])
$custom=$stock.Replace('function BetterLootMarkers.GetItemScore(itemData)',('-- unrelated user change'+[char]10+'function BetterLootMarkers.GetItemScore(itemData)'))
$customOut=Invoke-Case 'author-custom' $author $custom $ruleIds
if(!$customOut.Contains('-- unrelated user change')){throw 'UNRELATED_CHANGE_LOST'}
$marker='-- G-CET semantic:better-loot-markers-category-no-temporary-table'+[char]10+'-- G-CET semantic:better-loot-markers'+[char]10+$stock
$null=Invoke-Case 'author-marker-only' $author $marker $ruleIds
Write-Host 'Official 2.5 release and historical 2.31 source generation contracts PASS'
