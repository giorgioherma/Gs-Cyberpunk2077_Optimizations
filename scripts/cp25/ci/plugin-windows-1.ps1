$ErrorActionPreference = 'Stop'
cmake -S native-static-locations -B build/cp25-sdk -A x64 -DGCET_BUILD_PLUGIN=ON -DGCET_NATIVE_DIAGNOSTICS=OFF
if ($LASTEXITCODE -ne 0) { throw 'CP2.5 SDK configuration failed' }
$sdk = (git -C build/cp25-sdk/_deps/red4ext_sdk-src rev-parse HEAD).Trim()
if ($LASTEXITCODE -ne 0 -or $sdk -ne '0f5eba42a4cf3a1161ad3de0b4ed6f1901ec169e') { throw 'SDK revision mismatch' }
$controller = (Get-Content "$env:GITHUB_WORKSPACE/.ci/checkpoints/cp25-engine-sdk.txt" -TotalCount 1) -eq 'controller'
if ($controller) {
    cmake --build build/cp25-sdk --config Release --target GController gcet_controller_gate_test --parallel 2
    if ($LASTEXITCODE -ne 0) { throw 'Controller candidate build failed' }
    ctest --test-dir build/cp25-sdk -C Release -R '^native_controller_gate
if ($LASTEXITCODE -ne 0) { throw 'Actual CP2.5 native DLL build failed' }
ctest --test-dir build/cp25-sdk -C Release --output-on-failure
if ($LASTEXITCODE -ne 0) { throw 'Native core or closed-gate test failed' }
 --output-on-failure
    if ($LASTEXITCODE -ne 0) { throw 'Controller gesture contract failed' }
    return
}
cmake --build build/cp25-sdk --config Release --parallel 2
if ($LASTEXITCODE -ne 0) { throw 'Actual CP2.5 native DLL build failed' }
ctest --test-dir build/cp25-sdk -C Release --output-on-failure
if ($LASTEXITCODE -ne 0) { throw 'Native core or closed-gate test failed' }
