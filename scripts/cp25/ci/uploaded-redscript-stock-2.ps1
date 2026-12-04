$game="$env:RUNNER_TEMP/cp25-uploaded-reds/cw-refusal-game"
$scripts=Join-Path $game 'r6/scripts'
New-Item -ItemType Directory -Force $scripts | Out-Null
Copy-Item '.cp25-private/1_batch_of_mods_for_2.5/r6/scripts/CyberwareEx' $scripts -Recurse
Copy-Item 'components/redruntime/r6/scripts/G-RedRuntime' $scripts -Recurse
$out="$env:RUNNER_TEMP/cp25-uploaded-reds/cw-refusal-result"
dotnet src/GRedscript.Resolver/bin/Release/net10.0/GRedscript.Resolver.dll phase2-cyberware-ex --game "$game" --out "$out" *> "$env:RUNNER_TEMP/cp25-uploaded-reds/cw-refusal.raw"
if ($LASTEXITCODE -ne 0) { throw 'CW25_REFUSAL_PROBE_FAILED' }
$r=Get-Content (Join-Path $out 'phase2-result.json') -Raw | ConvertFrom-Json
if ($r.status -ne 'REFUSED' -or $r.reason -ne 'CW_INPUT_OWNER_WRAPPERS_MISSING_OR_AMBIGUOUS' -or $r.appliedEdits -ne 0 -or !$r.sourceUnchanged -or @(Get-ChildItem $out -Recurse -Filter '*.reds').Count -ne 0) {
  throw ('CW25_WRONG_REFUSAL: '+$r.status+' '+$r.reason)
}
Write-Host 'PASS actual supplied Cyberware-EX: removed PlayerPuppet pad-release flow refused, no output'
