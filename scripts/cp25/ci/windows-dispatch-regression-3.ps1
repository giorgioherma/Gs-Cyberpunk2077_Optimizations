param([string]$BuildDirectory = 'build/dispatch', [switch]$DiscoveryOnly, [string]$PluginBuildDirectory = '')
$ErrorActionPreference = 'Stop'
$zip = "$env:RUNNER_TEMP/cp25-profiler-unwind.zip"
$dir = "$env:RUNNER_TEMP/cp25-profiler-unwind"
gh api repos/giorgioherma/Gs-Cyberpunk2077_Optimizations/actions/artifacts/18184576393/zip > $zip
if ($LASTEXITCODE -ne 0) { throw 'Profiler artifact download failed' }
if ((Get-FileHash $zip -Algorithm SHA256).Hash.ToLowerInvariant() -ne 'f7cfbabafae768c01e69da8ca3bfe96ad7d8cc5258f0487c2150873d5e2c978e') { throw 'Profiler ZIP hash mismatch' }
Expand-Archive -LiteralPath $zip -DestinationPath $dir
$dll = @(Get-ChildItem -LiteralPath $dir -Recurse -File -Filter cyber_engine_tweaks.PROFILER.dll)
if ($dll.Count -ne 1 -or (Get-FileHash $dll[0].FullName -Algorithm SHA256).Hash.ToLowerInvariant() -ne 'e7ef15c1f90c4492d69d309b34681d2e0e12f0bb653c6a04f036d9ce4cd0ba1b') { throw 'Profiler DLL identity mismatch' }
if (!$DiscoveryOnly) {
  & "$BuildDirectory/Release/gcet_stackless_gate_proof.exe" $dll[0].FullName
  if ($LASTEXITCODE -ne 0) { throw 'Actual CP2.5 profiler OS unwind proof failed' }
}
& "$BuildDirectory/Release/gcet_cet_dispatch_identity_test.exe" $dll[0].FullName cp25-profiler
if ($LASTEXITCODE -ne 0) { throw 'Actual profiler CP2.5 patch transaction proof failed' }
if ($PluginBuildDirectory) {
  & "$PluginBuildDirectory/Release/gcet_cet_dispatch_identity_test.exe" $dll[0].FullName cp25-profiler-live
  if ($LASTEXITCODE -ne 0) { throw 'Actual SDK-build corrected profiler mapped identity failed' }
}
