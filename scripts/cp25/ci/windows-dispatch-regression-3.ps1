$ErrorActionPreference = 'Stop'
$zip = "$env:RUNNER_TEMP/cp25-profiler-unwind.zip"
$dir = "$env:RUNNER_TEMP/cp25-profiler-unwind"
gh api repos/giorgioherma/Gs-Cyberpunk2077_Optimizations/actions/artifacts/15782580966/zip > $zip
if ($LASTEXITCODE -ne 0) { throw 'Profiler artifact download failed' }
if ((Get-FileHash $zip -Algorithm SHA256).Hash.ToLowerInvariant() -ne '8904220a1bcfad5c45fb07c2a81123df1db42269a66ddbcacfc0f67da7b5378c') { throw 'Profiler ZIP hash mismatch' }
Expand-Archive -LiteralPath $zip -DestinationPath $dir
$dll = @(Get-ChildItem -LiteralPath $dir -Recurse -File -Filter cyber_engine_tweaks.PROFILER.dll)
if ($dll.Count -ne 1 -or (Get-FileHash $dll[0].FullName -Algorithm SHA256).Hash.ToLowerInvariant() -ne '474ece2ad74d525f8947d8216a581c2dff865bc845a8783355f857ff9edac318') { throw 'Profiler DLL identity mismatch' }
& build/dispatch/Release/gcet_stackless_gate_proof.exe $dll[0].FullName
if ($LASTEXITCODE -ne 0) { throw 'Actual CP2.5 profiler OS unwind proof failed' }
& build/dispatch/Release/gcet_cet_dispatch_identity_test.exe $dll[0].FullName cp25-profiler
if ($LASTEXITCODE -ne 0) { throw 'Actual profiler CP2.5 patch transaction proof failed' }
