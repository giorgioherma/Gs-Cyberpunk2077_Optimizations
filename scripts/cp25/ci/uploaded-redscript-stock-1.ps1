dotnet build tests/GRedscript.Pass8.Checkpoint/GRedscript.Pass8.Checkpoint.csproj -c Release
if ($LASTEXITCODE -ne 0) { throw 'PASS8_BUILD_FAILED' }
foreach ($pattern in @('test_phase2_pass10_chipware_memo.py','test_phase2_ncr_tick.py','test_phase2_redwindows_find.py','test_phase2_redwindows_cursors.py','test_phase2_digitalvixen_ui.py')) {
  python -m unittest discover -s tests/GRedscript.Resolver.Tests -p $pattern
  if ($LASTEXITCODE -ne 0) { throw 'OWNER_GENERATOR_CONTRACT_FAILED' }
}
