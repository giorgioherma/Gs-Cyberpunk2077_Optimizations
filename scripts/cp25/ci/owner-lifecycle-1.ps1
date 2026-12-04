$ErrorActionPreference='Stop'
& ./integrations/three-profiler-test/Build-Test.ps1 -Integrated -Target Cp25 -PrepareOnly
if ($LASTEXITCODE -ne 0) { throw 'CP2.5 target-specific package preparation failed' }
