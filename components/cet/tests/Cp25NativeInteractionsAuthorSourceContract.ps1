param([Parameter(Mandatory=$true)][string]$ResolverRoot,
      [Parameter(Mandatory=$true)][string]$AuthorOwner,
      [Parameter(Mandatory=$true)][string]$LegacyOwner,
      [Parameter(Mandatory=$true)][string]$OutputRoot)
$ErrorActionPreference='Stop'
$root=(New-Item -ItemType Directory -Force $OutputRoot).FullName
$exe=Join-Path (Resolve-Path $ResolverRoot).Path 'G-CET-Resolver.exe'
$cap=Join-Path $root 'capture'
New-Item -ItemType Directory -Force $cap|Out-Null
@{schemaVersion='2.0';callbacks=@(
 @{registrationId=1;owner='nativeInteractions';infrastructure=$false;kind='event';target='onUpdate';source=@{file='init.lua';lineStart=1;lineEnd=1000};callsPerSecond=120;exclusiveMsPerSecond=20;globalWorkSharePct=10;familyWorkSharePct=100;avgExclusiveUs=166.6;maxExclusiveMs=1;spikeCount=0},
 @{registrationId=2;owner='nativeInteractions';infrastructure=$false;kind='ObserveAfter';target='BaseMappinBaseController::UpdateRootState';source=@{file='modules/utils/worldInteraction.lua';lineStart=1;lineEnd=1000};callsPerSecond=120;exclusiveMsPerSecond=8;globalWorkSharePct=5;familyWorkSharePct=100;avgExclusiveUs=66.6;maxExclusiveMs=1;spikeCount=0}
);optimizerEvidence=@()}|ConvertTo-Json -Depth 20|Set-Content (Join-Path $cap 'CET_Resolver_Input.json') -Encoding utf8
$ruleIds=@('nativeinteractions','nativeinteractions-no-pins-observer')
$paths=@('init.lua','modules/projectsManager.lua','modules/utils/worldInteraction.lua','GCET_Semantic/nativeinteractions_engine_worker.lua')
function Invoke-Case([string]$Name,[string]$OwnerRoot,[hashtable]$Overrides,[string[]]$Expected){
 $case=Join-Path $root $Name
 $mods=Join-Path $case 'mods'
 $owner=Join-Path $mods 'nativeInteractions'
 New-Item -ItemType Directory -Force $owner,(Join-Path $mods '0-Engine')|Out-Null
 foreach($file in @(Get-ChildItem $OwnerRoot -File|Where-Object{$_.Extension -eq '.lua'})){Copy-Item $file.FullName $owner}
 Copy-Item (Join-Path $OwnerRoot 'modules') $owner -Recurse -Force
 foreach($rel in $Overrides.Keys){$dest=Join-Path $owner $rel;New-Item -ItemType Directory -Force (Split-Path $dest)|Out-Null;[IO.File]::WriteAllText($dest,[string]$Overrides[$rel])}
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
 foreach($rel in $paths){$dest=Join-Path $owner $rel;if(Test-Path $dest){$output[$rel]=[IO.File]::ReadAllText($dest)}}
 if($result.pass.ManifestPath -and (Test-Path $result.pass.ManifestPath)){
  $manifest=Get-Content $result.pass.ManifestPath -Raw|ConvertFrom-Json
  $applied=@($manifest.transforms|Where-Object{$_.type -eq 'SEMANTIC_RULE' -and $_.RuleId -in $ruleIds}|ForEach-Object{$_.RuleId})
  if($result.pass.ZipPath -and (Test-Path $result.pass.ZipPath)){
   $zip=[IO.Compression.ZipFile]::OpenRead([string]$result.pass.ZipPath)
   try{foreach($rel in $paths){
    $item=@($zip.Entries|Where-Object{$_.FullName.Replace('\','/').EndsWith('nativeInteractions/'+$rel,[StringComparison]::OrdinalIgnoreCase)})
    if($item.Count -eq 1){$reader=[IO.StreamReader]::new($item[0].Open());try{$output[$rel]=$reader.ReadToEnd()}finally{$reader.Dispose()}}
    elseif($item.Count -gt 1){throw "$Name duplicate output files"}
   }}finally{$zip.Dispose()}
  }
 }
 if((@($applied|Sort-Object) -join ',') -ne (@($Expected|Sort-Object) -join ',')){
  if($manifest){@($manifest.skipped|Where-Object{$_.RuleId -in $ruleIds}|ForEach-Object{Write-Host $_.reason})}
  throw "$Name wrong applied rules: $($applied -join ',') expected $($Expected -join ',')"
 }
 foreach($rel in $output.Keys){
  $dest=Join-Path (Join-Path $case 'emitted') $rel
  New-Item -ItemType Directory -Force (Split-Path $dest)|Out-Null
  [IO.File]::WriteAllText($dest,$output[$rel])
 }
 Write-Host "$Name PASS: $($applied -join ',')"
 return $output
}
$worker='GCET_Semantic/nativeinteractions_engine_worker.lua'
$world='modules/utils/worldInteraction.lua'
$new=Invoke-Case 'author-stock' $AuthorOwner @{} $ruleIds
if(!$new[$worker].Contains('local sceneActive = quests:GetFactStr("nif_scene_active") > 0') -or !$new[$worker].Contains('local runWorld = fullRate') -or !$new[$world].Contains('active.interaction.owner.startFactID ~= activeSceneID')){throw 'NIF_SCENE_ID_CLEANUP_LOST'}
if(!$new[$worker].Contains('if sceneActive then') -or !$new[$worker].Contains('world.update(player, position, nil, quests)')){throw 'NIF_POSITIVE_SCENE_RECONCILIATION_SKIP'}
if(!$new[$world].Contains('interaction.pinID.value == mappinID')){throw 'NIF_PIN_OWNERSHIP_INDEX_GUARD_MISSING'}
if($new['init.lua'].IndexOf('__gcetNifCadence.update(dt,') -lt 0 -or $new['init.lua'].IndexOf('resourceHelper.onUpdate()') -lt $new['init.lua'].IndexOf('__gcetNifCadence.update(dt,')){throw 'NIF_CURRENT_SCENE_RESOURCE_ORDER'}
$null=Invoke-Case 'author-repeat' $AuthorOwner $new @()
# Retain the completed cadence worker/pin index, remove ONLY the independent
# empty-pin observer stage, and require exactly that missing rule to return.
$partial=$new.Clone()
$partialWorld=[regex]::Replace($new[$world], '(?m)^[ \t]*-- __gcetNifEmptyPinIdleV1[^\r\n]*\r?\n[ \t]*if next\(world\.pinInteractions\) == nil and next\(world\.pinnedInteractions\) == nil then return end\r?\n', '')
if($partialWorld -eq $new[$world]){throw 'NIF_PARTIAL_FIXTURE_ANCHOR_MISSING'}
$partial[$world]=[regex]::Replace($partialWorld,'(?m)^[ \t]*-- G-CET semantic:nativeinteractions-no-pins-observer(?:-v\d+)?[ \t]*\r?\n','')
$completed=Invoke-Case 'author-partial-empty-pin' $AuthorOwner $partial @('nativeinteractions-no-pins-observer')
if($completed[$worker] -ne $new[$worker]){throw 'NIF_PARTIAL_REPLACED_EXISTING_WORKER'}
$null=Invoke-Case 'author-partial-repeat' $AuthorOwner $completed @()
$old=Invoke-Case 'legacy-stock' $LegacyOwner @{} $ruleIds
if(!$old[$worker].Contains('local sceneActive = quests:GetFactStr("nif_scene_active") == 1') -or !$old[$worker].Contains('local runWorld = fullRate and not sceneActive')){throw 'NIF_LEGACY_SCENE_CONTRACT_LOST'}
$null=Invoke-Case 'legacy-repeat' $LegacyOwner $old @()
$custom=[IO.File]::ReadAllText((Join-Path $AuthorOwner $world))+[char]10+'-- unrelated NIF fixture addition'
$c=Invoke-Case 'author-custom' $AuthorOwner @{$world=$custom} $ruleIds
if(!$c[$world].Contains('-- unrelated NIF fixture addition')){throw 'NIF unrelated edit lost'}
$drift=[IO.File]::ReadAllText((Join-Path $AuthorOwner $world)).Replace('active.interaction.owner.startFactID ~= activeSceneID','active.interaction.owner.startFactID == activeSceneID')
$null=Invoke-Case 'author-drift' $AuthorOwner @{$world=$drift} @()
Write-Host 'NIF pinned current author source and historical owner generation contracts PASS'
