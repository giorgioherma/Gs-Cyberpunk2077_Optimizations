param([switch]$DevelopmentSnapshot)
$ErrorActionPreference='Stop'
if ($DevelopmentSnapshot) {
    & dotnet run --project components/cet/tests/GgcCaptureCalibrationContract/GgcCaptureCalibrationContract.csproj -c Release
    if ($LASTEXITCODE -ne 0) { throw 'G-GC generation and calibration contract failed' }
    & dotnet run --project components/cet/tests/AdaptiveProfilerUpdateContract/AdaptiveProfilerUpdateContract.csproj -c Release -- --router-name-demand components/cet/resolver-runtime/0-Engine/modules/ActionRouter.lua.b64
    if ($LASTEXITCODE -ne 0) { throw 'ActionRouter source generation/partial compatibility contract failed' }
    & ./integrations/three-profiler-test/Build-Test.ps1 -Integrated -Target Cp25 -DevelopmentSnapshot
    if ($LASTEXITCODE -ne 0) { throw 'CP2.5 developer snapshot build failed' }
    # Keep the actual downloadable package pristine. All owner mutations and
    # captures occur in a disposable copy of those same compiled bytes.
    $source=(Resolve-Path "publish/release/G's Cyberpunk 2077 Optimization for v2.5").Path
    $target="$env:RUNNER_TEMP/cp25-owner/package"
    if (Test-Path -LiteralPath $target) { throw 'Disposable snapshot test root exists' }
    Copy-Item -LiteralPath $source -Destination $target -Recurse
    & dotnet run --project tests/GTotalOptimizer.Core.Tests/GTotalOptimizer.Core.Tests.csproj -c Release -- --verify-cp25-bundle $target
    if ($LASTEXITCODE -ne 0) { throw 'Actual CP2.5 snapshot failed managed target verification' }
    & dotnet run --project tests/GTotalOptimizer.Core.Tests/GTotalOptimizer.Core.Tests.csproj -c Release -- --cp25-package-target
    if ($LASTEXITCODE -ne 0) { throw 'CP2.5 package target regression failed' }
} else {
    & ./integrations/three-profiler-test/Build-Test.ps1 -Integrated -Target Cp25 -PrepareOnly
    if ($LASTEXITCODE -ne 0) { throw 'CP2.5 target-specific package preparation failed' }
}
