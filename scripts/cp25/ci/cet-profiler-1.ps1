$ErrorActionPreference = 'Stop'
python -m pip install capstone==5.0.6
if ($LASTEXITCODE -ne 0) { throw 'Capstone installation failed' }
$output = 'native-profiler-build/v2.11.0/BUILD_OUTPUT'
$pdbutil = Get-Command llvm-pdbutil.exe -ErrorAction SilentlyContinue
$extra = @()
if ($pdbutil) { $extra = @('--pdbutil', $pdbutil.Source) }
python native-static-locations/research/inspect_cp25_profiler_pair.py --image "$output/cyber_engine_tweaks.PROFILER.asi" --pdb "$output/cyber_engine_tweaks.PROFILER.pdb" --output "$env:RUNNER_TEMP/cp25-profiler-dispatch.json" @extra
if ($LASTEXITCODE -ne 0) { throw 'Profiler dispatch evidence failed' }
