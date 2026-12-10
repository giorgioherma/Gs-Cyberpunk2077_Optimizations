# CP2.5 isolated SCC proof

> Dated CP2.50 engineering evidence. The [v1.2.8 change map](../distribution/CHANGES-v1.2.8.md) and [release record](../distribution/RELEASE-v1.2.8.md) describe the published state. Earlier pending work, branch policy and version references below describe the recorded checkpoint, not additional release requirements. [Original snapshot](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/blob/94f8c85a825aa9385e13ae4cb5a66279d5eb3ec8/docs/integration/CP25-SCC-PROOF.md).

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

## 2026-12-02 — Actual Windows SCC 0.5.32 proof GREEN

[CI 46835748357](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/actions/runs/46835748357), job `143303637603`, GCO source `27f4baafd0bf8116f0743cb61f35881528936bfd`. Exact private fixture and official compiler archive/member hashes verified. Existing managed Resolver built and executed the native SCC 0.5.32 API on Windows. Both scopes compiled successfully, exit 0, zero reported error codes, original cache unchanged: supplied single-script stack produced 16,772,182 bytes (0.40 s compiler time), standalone centralized G-REDruntime produced 16,853,920 bytes (0.41 s). Private checkout and raw logs removed; no game/compiler binaries published. This proves actual SCC execution and standalone REDruntime compilation against vanilla CP2.5. It does not prove full installed mod stack, combined generated overlay, gameplay, or G-Engine ABI. No native profiler rebuild.
