python components/cet/tests/test_cp25_blm_emitted_lua.py "$env:RUNNER_TEMP/cp25-blm"
if ($LASTEXITCODE -ne 0) { throw 'LUAJIT_EMITTED_BEHAVIOR_FAILED' }
python components/cet/tests/test_cp25_ifp_emitted_lua.py "$env:RUNNER_TEMP/cp25-ifp"
if ($LASTEXITCODE -ne 0) { throw 'IFP_LUAJIT_SYNTAX_FAILED' }
python components/cet/tests/test_cp25_nif_emitted_lua.py "$env:RUNNER_TEMP/cp25-nif"
if ($LASTEXITCODE -ne 0) { throw 'NIF_LUAJIT_SCENE_CONTRACT_FAILED' }
