param([string]$BuildDirectory = 'build/dispatch', [switch]$DiscoveryOnly, [string]$PluginBuildDirectory = '')
$ErrorActionPreference = 'Stop'
$zip = "$env:RUNNER_TEMP/cp25-profiler-unwind.zip"
$dir = "$env:RUNNER_TEMP/cp25-profiler-unwind"
gh api repos/giorgioherma/Gs-Cyberpunk2077_Optimizations/actions/artifacts/18179374651/zip > $zip
if ($LASTEXITCODE -ne 0) { throw 'Profiler artifact download failed' }
if ((Get-FileHash $zip -Algorithm SHA256).Hash.ToLowerInvariant() -ne '0d3d02cdcae971f429fbdc661c74bf8a2dee5241c2b50ae75e29cf7f4bce2d95') { throw 'Profiler ZIP hash mismatch' }
Expand-Archive -LiteralPath $zip -DestinationPath $dir
$dll = @(Get-ChildItem -LiteralPath $dir -Recurse -File -Filter cyber_engine_tweaks.PROFILER.dll)
if ($dll.Count -ne 1 -or (Get-FileHash $dll[0].FullName -Algorithm SHA256).Hash.ToLowerInvariant() -ne '2922074de1cab51a33a1759e721c8fea4088fa0331edcb2e6ea33a7866d343e4') { throw 'Profiler DLL identity mismatch' }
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
