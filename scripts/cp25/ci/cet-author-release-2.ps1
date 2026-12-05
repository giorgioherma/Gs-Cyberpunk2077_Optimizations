python components/cet/tests/test_cp25_blm_emitted_lua.py "$env:RUNNER_TEMP/cp25-blm"
if ($LASTEXITCODE -ne 0) { throw 'LUAJIT_EMITTED_BEHAVIOR_FAILED' }
python components/cet/tests/test_cp25_ifp_emitted_lua.py "$env:RUNNER_TEMP/cp25-ifp"
if ($LASTEXITCODE -ne 0) { throw 'IFP_LUAJIT_SYNTAX_FAILED' }
python components/cet/tests/test_cp25_nif_emitted_lua.py "$env:RUNNER_TEMP/cp25-nif"
if ($LASTEXITCODE -ne 0) { throw 'NIF_LUAJIT_SCENE_CONTRACT_FAILED' }

# Execute the actual source-generated adaptive router, not a copied fixture.
$router=Join-Path $env:RUNNER_TEMP 'cp25-adaptive-action-router.lua'
dotnet run --project components/cet/tests/AdaptiveProfilerUpdateContract/AdaptiveProfilerUpdateContract.csproj -c Release -- --adaptive-action-demand components/cet/resolver-runtime/0-Engine/modules/ActionRouter.lua.b64 $router
if ($LASTEXITCODE -ne 0) { throw 'ADAPTIVE_ACTION_SOURCE_GENERATION_FAILED' }
& ".cp25-luajit/src/luajit.exe" components/cet/tests/ActionRouterAdaptiveDemandContract.lua $router
if ($LASTEXITCODE -ne 0) { throw 'ADAPTIVE_ACTION_LUAJIT_CONTRACT_FAILED' }
$composed=Join-Path $env:RUNNER_TEMP 'cp25-adaptive-action-composed.lua'
dotnet run --project components/cet/tests/ZeroEngineDemandContract/ZeroEngineDemandContract.csproj -c Release -- --adaptive-action-native $router $composed
if ($LASTEXITCODE -ne 0) { throw 'ADAPTIVE_ACTION_NATIVE_COMPOSITION_FAILED' }
dotnet run --project components/cet/tests/AdaptiveProfilerUpdateContract/AdaptiveProfilerUpdateContract.csproj -c Release -- --adaptive-action-composed $composed
if ($LASTEXITCODE -ne 0) { throw 'ADAPTIVE_ACTION_NATIVE_REPEAT_FAILED' }
& ".cp25-luajit/src/luajit.exe" components/cet/tests/ActionRouterAdaptiveDemandContract.lua $composed
if ($LASTEXITCODE -ne 0) { throw 'ADAPTIVE_ACTION_COMPOSED_LUAJIT_CONTRACT_FAILED' }
Remove-Item -LiteralPath $router,$composed -Force
