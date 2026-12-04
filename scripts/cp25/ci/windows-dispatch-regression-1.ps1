cmake -S native-static-locations -B build/dispatch -A x64 -DGCET_BUILD_PLUGIN=OFF
if ($LASTEXITCODE -ne 0) { throw 'Dispatch configuration failed' }
cmake --build build/dispatch --config Release --target gcet_stackless_gate_proof gcet_cet_dispatch_identity_test gcet_fh4_lifecycle_proof gcet_live_lifecycle_proof
if ($LASTEXITCODE -ne 0) { throw 'Dispatch proof build failed' }
ctest --test-dir build/dispatch -C Release -R 'native_cet_(stackless_dispatch|dispatch_missing_module|fh4_lifecycle|live_lifecycle)' --output-on-failure --verbose
if ($LASTEXITCODE -ne 0) { throw 'Dispatch proof failed' }
