$ErrorActionPreference = 'Stop'
cmake -S native-static-locations -B build/cp25-sdk -A x64 -DGCET_BUILD_PLUGIN=ON -DGCET_NATIVE_DIAGNOSTICS=OFF
if ($LASTEXITCODE -ne 0) { throw 'CP2.5 SDK configuration failed' }
$sdk = (git -C build/cp25-sdk/_deps/red4ext_sdk-src rev-parse HEAD).Trim()
if ($LASTEXITCODE -ne 0 -or $sdk -ne '0f5eba42a4cf3a1161ad3de0b4ed6f1901ec169e') { throw 'SDK revision mismatch' }
cmake --build build/cp25-sdk --config Release --parallel 2
if ($LASTEXITCODE -ne 0) { throw 'Actual CP2.5 native DLL build failed' }
ctest --test-dir build/cp25-sdk -C Release --output-on-failure
if ($LASTEXITCODE -ne 0) { throw 'Native core or discovery-gate test failed' }

# Reuse the exact-image proof in this same focused SDK run, without
# compiling any other component or redoing the profiler evidence.
cmake -S native-static-locations -B build/cp25-discovery -A x64 -DGCET_BUILD_PLUGIN=OFF
if ($LASTEXITCODE -ne 0) { throw 'Discovery transaction configuration failed' }
cmake --build build/cp25-discovery --config Release --target gcet_cet_dispatch_identity_test --parallel 2
if ($LASTEXITCODE -ne 0) { throw 'Discovery transaction build failed' }
& "$env:GITHUB_WORKSPACE/scripts/cp25/ci/windows-dispatch-regression-2.ps1" -BuildDirectory 'build/cp25-discovery' -DiscoveryOnly -PluginBuildDirectory 'build/cp25-sdk'

& "$env:GITHUB_WORKSPACE/scripts/cp25/ci/windows-dispatch-regression-3.ps1" -BuildDirectory 'build/cp25-discovery' -DiscoveryOnly -PluginBuildDirectory 'build/cp25-sdk'
