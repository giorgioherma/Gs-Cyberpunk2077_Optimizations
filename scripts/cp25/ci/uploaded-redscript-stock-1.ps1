dotnet build tests/GRedscript.Pass8.Checkpoint/GRedscript.Pass8.Checkpoint.csproj -c Release
if ($LASTEXITCODE -ne 0) { throw 'PASS8_BUILD_FAILED' }
$env:GCO_DVC_PAIRED_FIXTURE=(Resolve-Path '.cp25-private/1_batch_of_mods_for_2.5/r6/scripts/DigitalVixenCore/DVCore_BodyMapWindow.reds').Path
foreach ($pattern in @('test_phase2_pass10_chipware_memo.py','test_phase2_ncr_tick.py','test_phase2_redwindows_find.py','test_phase2_redwindows_cursors.py','test_phase2_digitalvixen_ui.py','test_phase2_dark_future_icons.py')) {
  python -m unittest discover -s tests/GRedscript.Resolver.Tests -p $pattern
  if ($LASTEXITCODE -ne 0) { throw 'OWNER_GENERATOR_CONTRACT_FAILED' }
}
