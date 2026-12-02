param([Parameter(Mandatory=$true)][string]$ResolverRoot,
      [Parameter(Mandatory=$true)][string]$LegacyOwner,
      [Parameter(Mandatory=$true)][string]$OutputRoot)
$ErrorActionPreference='Stop'
$root=(New-Item -ItemType Directory -Force $OutputRoot).FullName
$exe=Join-Path (Resolve-Path $ResolverRoot).Path 'G-CET-Resolver.exe'
$asset=Join-Path $root 'author.zip'
Invoke-WebRequest -Uri 'https://github.com/cp2077/ImmersiveFirstPerson/releases/download/v2.2.0/Immersive.First.Person.zip' -OutFile $asset
if((Get-FileHash $asset -Algorithm SHA256).Hash.ToLowerInvariant() -ne 'f576d7fa67818f87e231f8afc4c1840d0afc82c0c1be26c74646efd478c15809'){throw 'IFP_AUTHOR_ASSET_HASH_MISMATCH'}
Expand-Archive -LiteralPath $asset -DestinationPath (Join-Path $root 'author')
$entry=@(Get-ChildItem (Join-Path $root 'author') -Recurse -File -Filter init.lua | Where-Object{(Get-Content $_.FullName -Raw).Contains('local function collectPlayerState')})
if($entry.Count -ne 1){throw 'IFP_AUTHOR_ENTRYPOINT_NOT_UNIQUE'}
$author=$entry[0].Directory.FullName
$cap=Join-Path $root 'capture'
New-Item -ItemType Directory -Force $cap|Out-Null
@{schemaVersion='2.0';callbacks=@(@{registrationId=1;owner='ImmersiveFirstPerson';infrastructure=$false;kind='event';target='onUpdate';source=@{file='init.lua';lineStart=1;lineEnd=1000};callsPerSecond=120;exclusiveMsPerSecond=20;globalWorkSharePct=10;familyWorkSharePct=100;avgExclusiveUs=166.6;maxExclusiveMs=1;spikeCount=0});optimizerEvidence=@()} |
 ConvertTo-Json -Depth 20|Set-Content (Join-Path $cap 'CET_Resolver_Input.json') -Encoding utf8
$rule='immersivefirstperson'
$paths=@('init.lua','Modules/Helpers.lua','Modules/GameSession.lua','Modules/CameraCore.lua')
function Invoke-Case([string]$Name,[string]$OwnerRoot,[hashtable]$Overrides,[bool]$Expected){
 $case=Join-Path $root $Name
 $mods=Join-Path $case 'mods'
 $owner=Join-Path $mods 'ImmersiveFirstPerson'
 New-Item -ItemType Directory -Force $owner,(Join-Path $mods '0-Engine')|Out-Null
 Copy-Item (Join-Path $OwnerRoot '*') $owner -Recurse -Force
 foreach($rel in $Overrides.Keys){[IO.File]::WriteAllText((Join-Path $owner $rel),[string]$Overrides[$rel])}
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
 if(!$result -or !$result.ok){throw "$Name Resolver failed"}
 $applied=@()
 $output=@{}
 foreach($rel in $paths){$output[$rel]=[IO.File]::ReadAllText((Join-Path $owner $rel))}
 if($result.pass.ManifestPath -and (Test-Path $result.pass.ManifestPath)){
  $manifest=Get-Content $result.pass.ManifestPath -Raw|ConvertFrom-Json
  $applied=@($manifest.transforms|Where-Object{$_.type -eq 'SEMANTIC_RULE' -and $_.RuleId -eq $rule})
  if($result.pass.ZipPath -and (Test-Path $result.pass.ZipPath)){
   $zip=[IO.Compression.ZipFile]::OpenRead([string]$result.pass.ZipPath)
   try{foreach($rel in $paths){
    $item=@($zip.Entries|Where-Object{$_.FullName.Replace('\','/').EndsWith('ImmersiveFirstPerson/'+$rel,[StringComparison]::OrdinalIgnoreCase)})
    if($item.Count -eq 1){$reader=[IO.StreamReader]::new($item[0].Open());try{$output[$rel]=$reader.ReadToEnd()}finally{$reader.Dispose()}}
    elseif($item.Count -gt 1){throw "$Name duplicate output files"}
   }}finally{$zip.Dispose()}
  }
 }
 if($applied.Count -ne [int]$Expected){
  if($manifest){@($manifest.skipped|Where-Object{$_.RuleId -eq $rule}|ForEach-Object{Write-Host $_.reason})}
  throw "$Name wrong applied rules: $($applied.Count) expected $Expected"
 }
 if($Expected -and !$output['Modules/Helpers.lua'].Contains('slowProbeElapsed')){throw "$Name missing sampling"}
 foreach($rel in $paths){
  $dest=Join-Path (Join-Path $case 'emitted') $rel
  New-Item -ItemType Directory -Force (Split-Path $dest)|Out-Null
  [IO.File]::WriteAllText($dest,$output[$rel])
 }
 Write-Host "$Name PASS"
 return $output
}
$stock=Invoke-Case 'author-stock' $author @{} $true
if(!$stock['init.lua'].Contains('state = Helpers.RefreshPlayerState(cachedPlayerState, nil)') -or !$stock['Modules/Helpers.lua'].Contains('if delta == nil then session.slowProbeElapsed = 1.0 end')){throw 'IFP_REBIND_FRESH_PROBE_MISSING'}
foreach($token in @('local needed = isLoaded and CameraCore.IsFreeLooking()','setApiSuspension','NativeCameraSampler.Update','CameraCore.Pause','CameraCore.BeginFreeLook(context)','zeroEngineOnAction(nil, action, consumer)')){
 if(!$stock['init.lua'].Contains($token)){throw "IFP author behavior missing: $token"}
}
$null=Invoke-Case 'author-repeat' $author $stock $false
$legacy=Invoke-Case 'legacy-stock' $LegacyOwner @{} $true
$null=Invoke-Case 'legacy-repeat' $LegacyOwner $legacy $false
# Author camera stage already present, other three files untouched.
$null=Invoke-Case 'author-partial-camera' $author @{'Modules/CameraCore.lua'=$stock['Modules/CameraCore.lua']} $true
$custom=[IO.File]::ReadAllText((Join-Path $author 'init.lua'))+[char]10+'-- unrelated fixture addition'
$c=Invoke-Case 'author-custom' $author @{'init.lua'=$custom} $true
if(!$c['init.lua'].Contains('-- unrelated fixture addition')){throw 'IFP unrelated edit lost'}
$drift=[IO.File]::ReadAllText((Join-Path $author 'Modules/Helpers.lua')).Replace('player:GetInspectionComponent()','player:GetDifferentInspectionComponent()')
$null=Invoke-Case 'author-drift' $author @{'Modules/Helpers.lua'=$drift} $false
Write-Host 'Official IFP 2.2.0 and legacy actual generation contracts PASS'
