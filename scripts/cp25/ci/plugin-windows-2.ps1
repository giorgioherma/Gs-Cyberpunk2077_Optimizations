$ErrorActionPreference = 'Stop'
if ((Get-Content "$env:GITHUB_WORKSPACE/.ci/checkpoints/cp25-engine-sdk.txt" -TotalCount 1) -eq 'controller') {
    $dll = 'build/cp25-sdk/Release/G-Controller.dll'
    if (!(Test-Path -LiteralPath $dll -PathType Leaf)) { throw 'Controller DLL missing' }
    $exports = (& dumpbin /nologo /exports $dll | Out-String)
    if ($LASTEXITCODE -ne 0) { throw 'Controller export inspection failed' }
    foreach ($export in @('Main','Query','Supports')) {
        if ($exports -notmatch ('(?m)\b' + $export + '\s*
if (!(Test-Path -LiteralPath $dll -PathType Leaf)) { throw 'G-Engine.dll missing' }
$raw = [IO.File]::ReadAllBytes((Resolve-Path $dll).Path)
if ($raw.Length -lt 1024 -or $raw[0] -ne 0x4d -or $raw[1] -ne 0x5a) { throw 'Invalid PE payload' }
$exports = (& dumpbin /nologo /exports $dll | Out-String)
if ($LASTEXITCODE -ne 0) { throw 'Export inspection failed' }
foreach ($export in @('Main','Query','Supports')) {
  if ($exports -notmatch ('(?m)\b' + $export + '\s*$')) { throw "Required RED4ext export absent: $export" }
}
$text = [Text.Encoding]::Latin1.GetString($raw)
foreach ($api in @('GCETStaticReady','GCETPlayerVector4','GCETPlayerVector4Live','GCETPlayerSubscribe','GCETReadPlayerPoseV1','GCETReadSharedPlayerPoseV1','GCETReadPlayerPositionEulerV1','GCETReadBlackboard4IntV1','GCETReadBlackboard3IntBoolV1','GCETObserverPrepareLane','GCETObserverPrepareAfterLane','GCETObserverSetDemand','GCETObserverRelease','GCETObserverRetire')) {
  if (!$text.Contains($api)) { throw "Compiled RTTI registration identifier missing: $api" }
}
foreach ($marker in @('GCETBlackboardRegistryProbeV1','G-NativeRuntime DIAG ABI lane=','G-NativeRuntime DIAG Blackboard phase=','G-NativeRuntime DIAG cumulative summary boundary=')) {
  if ($text.Contains($marker)) { throw "Diagnostic-only identifier present: $marker" }
}
$out = 'build/cp25-sdk-candidate'
New-Item -ItemType Directory -Force $out | Out-Null
Copy-Item -LiteralPath $dll -Destination "$out/G-Engine.dll"
$hash = (Get-FileHash -LiteralPath "$out/G-Engine.dll" -Algorithm SHA256).Hash.ToLowerInvariant()
"$hash  G-Engine.dll" | Set-Content "$out/SHA256.txt" -Encoding ascii
@{
  producer='GCO_CP25_ENGINE_SDK_CANDIDATE'
  sourceCommit=$env:GITHUB_SHA
  producerRun=$env:GITHUB_RUN_ID
  targetGame='2.5'
  gameFileVersion='3.0.88.46235'
  red4extVersion='1.31.0'
  sdkCommit='0f5eba42a4cf3a1161ad3de0b4ed6f1901ec169e'
  dllSha256=$hash
  compiled=$true
  runtimeValidated=$false
  cp25PrivateDispatchAdmitted=$false
  packageReady=$false
} | ConvertTo-Json | Set-Content "$out/provenance.json" -Encoding utf8
Write-Host "Verified SDK-linked development candidate: $hash (not admitted for game installation)"
)) { throw "Controller export absent: $export" }
    }
    $out = 'build/cp25-controller-candidate'
    $plugin = "$out/red4ext/plugins/G-Controller"
    New-Item -ItemType Directory -Force $plugin | Out-Null
    Copy-Item -LiteralPath $dll -Destination "$plugin/G-Controller.dll"
    @('[Controller]','KeepEnabled=0') | Set-Content "$plugin/G-Controller.ini" -Encoding ascii
    $hash = (Get-FileHash -LiteralPath "$plugin/G-Controller.dll" -Algorithm SHA256).Hash.ToLowerInvariant()
    @{producer='GCO_CP25_CONTROLLER_EXPERIMENT';sourceCommit=$env:GITHUB_SHA;producerRun=$env:GITHUB_RUN_ID;dllSha256=$hash;compiled=$true;runtimeValidated=$false;packageReady=$false} | ConvertTo-Json | Set-Content "$out/provenance.json" -Encoding utf8
    Write-Host "Controller development candidate: $hash (not runtime validated)"
    return
}
$dll = 'build/cp25-sdk/Release/G-Engine.dll'
if (!(Test-Path -LiteralPath $dll -PathType Leaf)) { throw 'G-Engine.dll missing' }
$raw = [IO.File]::ReadAllBytes((Resolve-Path $dll).Path)
if ($raw.Length -lt 1024 -or $raw[0] -ne 0x4d -or $raw[1] -ne 0x5a) { throw 'Invalid PE payload' }
$exports = (& dumpbin /nologo /exports $dll | Out-String)
if ($LASTEXITCODE -ne 0) { throw 'Export inspection failed' }
foreach ($export in @('Main','Query','Supports')) {
  if ($exports -notmatch ('(?m)\b' + $export + '\s*$')) { throw "Required RED4ext export absent: $export" }
}
$text = [Text.Encoding]::Latin1.GetString($raw)
foreach ($api in @('GCETStaticReady','GCETPlayerVector4','GCETPlayerVector4Live','GCETPlayerSubscribe','GCETReadPlayerPoseV1','GCETReadSharedPlayerPoseV1','GCETReadPlayerPositionEulerV1','GCETReadBlackboard4IntV1','GCETReadBlackboard3IntBoolV1','GCETObserverPrepareLane','GCETObserverPrepareAfterLane','GCETObserverSetDemand','GCETObserverRelease','GCETObserverRetire')) {
  if (!$text.Contains($api)) { throw "Compiled RTTI registration identifier missing: $api" }
}
foreach ($marker in @('GCETBlackboardRegistryProbeV1','G-NativeRuntime DIAG ABI lane=','G-NativeRuntime DIAG Blackboard phase=','G-NativeRuntime DIAG cumulative summary boundary=')) {
  if ($text.Contains($marker)) { throw "Diagnostic-only identifier present: $marker" }
}
$out = 'build/cp25-sdk-candidate'
New-Item -ItemType Directory -Force $out | Out-Null
Copy-Item -LiteralPath $dll -Destination "$out/G-Engine.dll"
$hash = (Get-FileHash -LiteralPath "$out/G-Engine.dll" -Algorithm SHA256).Hash.ToLowerInvariant()
"$hash  G-Engine.dll" | Set-Content "$out/SHA256.txt" -Encoding ascii
@{
  producer='GCO_CP25_ENGINE_SDK_CANDIDATE'
  sourceCommit=$env:GITHUB_SHA
  producerRun=$env:GITHUB_RUN_ID
  targetGame='2.5'
  gameFileVersion='3.0.88.46235'
  red4extVersion='1.31.0'
  sdkCommit='0f5eba42a4cf3a1161ad3de0b4ed6f1901ec169e'
  dllSha256=$hash
  compiled=$true
  runtimeValidated=$false
  cp25PrivateDispatchAdmitted=$false
  packageReady=$false
} | ConvertTo-Json | Set-Content "$out/provenance.json" -Encoding utf8
Write-Host "Verified SDK-linked development candidate: $hash (not admitted for game installation)"
