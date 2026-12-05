param([string]$BuildDirectory = 'build/dispatch', [switch]$DiscoveryOnly, [string]$PluginBuildDirectory = '')
$ErrorActionPreference = 'Stop'
$zip = "$env:RUNNER_TEMP/cp25-official-unwind.zip"
$dir = "$env:RUNNER_TEMP/cp25-official-unwind"
Invoke-WebRequest -Uri 'https://github.com/maximegmd/CyberEngineTweaks/releases/download/v1.38.1/cet_1_38_1.zip' -OutFile $zip
if ((Get-FileHash $zip -Algorithm SHA256).Hash.ToLowerInvariant() -ne '2e52be4ed431fad787e64ecbf75db346b4224577d2b89894912bc3f159020e73') { throw 'Official ZIP hash mismatch' }
Expand-Archive -LiteralPath $zip -DestinationPath $dir
$asi = @(Get-ChildItem -LiteralPath $dir -Recurse -File -Filter cyber_engine_tweaks.asi)
if ($asi.Count -ne 1 -or (Get-FileHash $asi[0].FullName -Algorithm SHA256).Hash.ToLowerInvariant() -ne 'f0acdad154bd0033583e0f6e675ea18b4bdb60cda28133d792a4674e6d7f228a') { throw 'Official ASI identity mismatch' }
if (!$DiscoveryOnly) {
  & "$BuildDirectory/Release/gcet_stackless_gate_proof.exe" $asi[0].FullName
  if ($LASTEXITCODE -ne 0) { throw 'Actual CP2.5 OS unwind proof failed' }
}
& "$BuildDirectory/Release/gcet_cet_dispatch_identity_test.exe" $asi[0].FullName cp25-official
if ($LASTEXITCODE -ne 0) { throw 'Actual official CP2.5 patch transaction proof failed' }
if ($PluginBuildDirectory) {
  & "$PluginBuildDirectory/Release/gcet_cet_dispatch_identity_test.exe" $asi[0].FullName cp25-official-live
  if ($LASTEXITCODE -ne 0) { throw 'Actual SDK-build official discovery identity failed' }
}
