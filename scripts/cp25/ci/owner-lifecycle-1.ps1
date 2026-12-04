$ErrorActionPreference='Stop'
$pins=(Import-PowerShellDataFile 'integrations/three-profiler-test/Cet-PackagePins.psd1').Cp25
$pins | ConvertTo-Json -Depth 10 | Set-Content "$env:RUNNER_TEMP/cp25-pins.json" -Encoding UTF8
python scripts/cp25/stage-profiler-inputs.py --pins "$env:RUNNER_TEMP/cp25-pins.json" --work "$env:RUNNER_TEMP/cp25-owner"
if ($LASTEXITCODE -ne 0) { throw 'CP2.5 verified profiler staging failed' }
