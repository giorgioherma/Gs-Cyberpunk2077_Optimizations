# CP2.5 isolated SCC proof

Use a private working copy of the exact 2.5 game source/cache and any RED4ext script-provider sources. Prefer the actual game tree as read-only input or an isolated fixture with `r6/cache/final.redscripts`, `r6/scripts` and relevant `red4ext/plugins/**.reds`. Keep third-party content off public GitHub. The official 0.5.32 compiler files already exist in the nested framework archive; the separately supplied sccCOMPILER.zip is 0.5.31. No SCC redistribution in GCO packages.

## Local Windows verification (same .NET 10 resolver)
Build the resolver:
```powershell
dotnet build src/GRedscript.Resolver/GRSP.Resolver.csproj -c Release
```
Set paths to the read-only fixture/game root, official extracted compiler DLL, and a fresh external proof directory (must be outside the game and outside the overlay). The expected digest is checked by the actual headless native loader. First prove installed stock sources with an empty overlay:
```powershell
$dll = 'src/GRedscript.Resolver/bin/Release/net10.0/GRedscript.Resolver.dll'
$game = 'D:\CP25-fixture'
$native = 'D:\CP25-compiler\engine\tools\scc_lib.dll'
$work = 'D:\GCO-CP25-proof'
New-Item -ItemType Directory -Path "$work\empty-overlay\r6\scripts" -Force | Out-Null
dotnet $dll source-audit --game $game --out "$work\source-audit.json"
if ($LASTEXITCODE -ne 0) { throw 'source audit failed' }
$hash = (Get-Content "$work\source-audit.json" -Raw | ConvertFrom-Json).sourceStackSha256
dotnet $dll scc-proof --game $game --base-overlay "$work\empty-overlay" --workspace "$work\stock-compile" --scc-native $native --scc-version 0.5.32 --expected-source-sha256 $hash
if ($LASTEXITCODE -ne 0) { throw 'stock SCC proof failed' }
```

The existing pass compiler copies stock and overlay to a new marked workspace, adds discovered external scripts, calls official SCC exports with popups disabled, checks source drift and requires preserved cache plus generated .modded result. Repeat with a real generic-first generated overlay and a different fresh workspace only after stock passes. A previous .modded bundle is never silently selected. Return only aggregate result JSON and sanitized diagnostic categories; do not publish caches, third-party scripts or raw logs. Preserve ordinary 0.5.31 caller defaults. Neither this command nor header recognition admits a game installation or authorizes generation by itself.

The explicit CP2.5 checkpoint compiles the managed resolver and tests compiler-selection/header/refusal behavior with synthetic headers. It cannot prove native Windows SCC execution without authorized private fixtures. Use existing source-owner compiler infrastructure at later full-stack milestones; no second compiler implementation.

## Central private CI
The user supplied `Compiler_2.5/CP25-private-SCC-fixture.zip` in private `giorgioherma/original_cet_source` at commit `ec8d09d6922ab5097503da4067c4ad5af975f16c`. Its Git blob matches the locally prepared archive (`c06c822712df364d1ed828fd1a24b018c56162be`); CI verifies archive and member SHA-256, then downloads official SCC 0.5.32. Trigger `.ci/checkpoints/cp25-scc-fixture.txt` on GCO `dev/cp25-compatibility`. Tests use the actual supplied single-script stack and standalone REDruntime separately. Only aggregate proof is public; no proprietary cache, scripts or compiler artifacts are published. Full mod-stack and generated-pass proof remain separate.
