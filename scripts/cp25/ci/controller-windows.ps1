$ErrorActionPreference = 'Stop'
cmake -S components/controller -B components/controller/build -A x64
if ($LASTEXITCODE -ne 0) { throw 'Controller configure failed' }
$sdk = (git -C components/controller/build/_deps/red4ext_sdk-src rev-parse HEAD).Trim()
if ($LASTEXITCODE -ne 0 -or $sdk -ne '0f5eba42a4cf3a1161ad3de0b4ed6f1901ec169e') { throw 'SDK revision mismatch' }
cmake --build components/controller/build --config Release --parallel 2
if ($LASTEXITCODE -ne 0) { throw 'Controller compile failed' }
ctest --test-dir components/controller/build -C Release --output-on-failure
if ($LASTEXITCODE -ne 0) { throw 'Controller contract failed' }
$dll = 'components/controller/build/Release/G-Controller.dll'
if (!(Test-Path -LiteralPath $dll -PathType Leaf)) { throw 'Controller DLL missing' }
$exports = (& dumpbin /nologo /exports $dll | Out-String)
if ($LASTEXITCODE -ne 0) { throw 'Controller exports inspection failed' }
foreach ($export in @('Main','Query','Supports')) {
  if ($exports -notmatch ('(?m)\b' + $export + '\s*$')) { throw "Required RED4ext export absent: $export" }
}
$out = 'components/controller/build/candidate'
New-Item -ItemType Directory -Force $out | Out-Null
Copy-Item -LiteralPath $dll -Destination "$out/G-Controller.dll"
$hash = (Get-FileHash -LiteralPath "$out/G-Controller.dll" -Algorithm SHA256).Hash.ToLowerInvariant()
Write-Host "G-Controller.dll SHA256 $hash"
@{ sourceCommit=$env:GITHUB_SHA; producerRun=$env:GITHUB_RUN_ID; dllSha256=$hash; sdkCommit=$sdk; runtimeValidated=$false; automaticDormancyAdmitted=$false; automaticDormancyCandidate=$true; idleMilliseconds=8000; manualToggle=$false; menuDependency=$false } | ConvertTo-Json | Set-Content "$out/provenance.json" -Encoding utf8
