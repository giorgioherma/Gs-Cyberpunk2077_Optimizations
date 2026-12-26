# Current task — rolling checkpoint

**Updated 2026-12-26.** Repository: `giorgioherma/Gs-Cyberpunk2077_Optimizations`  
**Active branch:** `dev/cp25-compatibility`  
**Current source checkpoint:** `1140d289363e92f1290c64753c6783e167939925` (CP2.5 PresentMon report isolation retry; see record 1)

## Standing state

- CP2.51 compatibility and development remain **PAUSED** by owner decision (2026-12-08). Resume only on explicit owner direction; no scheduled checks or automatic retargeting.
- CP2.5 CET 1.38.0 exact admission is verified in CI #51, but live game/runtime validation remains open. CI/package admission is not proof of native runtime compatibility.
- Local collection migration is a separate read-only research lane. Its detailed checkpoint is preserved at [pinned D10 research state](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/blob/6dde751b1381eeabf48f9abf3ca4852e66ca1815/CURRENT-TASK.md); D10 has not run and the remaining assessment is parked. Do not modify game installs, staging or Vortex data.
- The PresentMon fix itself did not authorize a release. The owner later explicitly authorized replacement of both v1.2.8 assets; release refresh #7 completed without changing the version/tag or component pins. No game installation, staging or Vortex data was modified.

## Rolling task records (maximum 10; newest first)

1. **2026-12-26 — CP2.5 distribution minimization — PHASE 1 COMPLETE; PHASE 2 IMPLEMENTED; #62/#70 REACHED SNAPSHOT; #70 DIAGNOSED HIDDEN RUNTIME MARKERS; FINAL ARTIFACT CHECK PENDING**
   Baseline is the exact current CP2.5 #59 archive: 681 files, 93,014,619 compressed bytes, 216,452,151 uncompressed bytes. It contains 221 non-English satellite resource DLLs (17 assemblies in each of 13 culture folders; 17,843,792 uncompressed bytes) and 7 PDBs (1,719,868 bytes). Removing those 228 entries saves 19,563,660 uncompressed bytes. The baseline inventory assigns all 681 paths by ownership: GCO app 20; CET 13; CET Resolver 21; GRSP 8; G-REDruntime 13; component manifests 2; PresentMon 2; assets 8; notices 112; root launcher/metadata 4; bundled runtime 478. Classification is 204 required, 1 optional (PresentMon.exe), 228 redundant (the 221 non-English satellites and 7 production PDBs), and 248 unresolved runtime files. The 9 currently required runtime files are the .NET host, hostfxr, coreclr, hostpolicy, Core/Desktop dependency manifests and core library, plus runtime notices; remaining runtime assets await dependency proof. The two identical G.CETProfiler.Core.dll copies are required by the separate CET profiler and Resolver executable probe paths, so keep both. Exact path/hash/byte rows are in the existing archive-inventory.json evidence for run #59.
   CP2.5-only publish now requests English satellite resources; the existing managed publish path stages all seven PDBs under a separate debug-symbol artifact and removes them from the portable package. The existing snapshot verifier checks no non-English satellites/PDBs and the expected 452 app files. CP2.5 #60 (#51902368912) built the managed app and runtime but correctly failed because filtering only at publish did not affect the later full Windows Desktop runtime copy; all 221 satellites remained. The verified source path copies the SDK runtime pack directly. Corrected the staging code to remove only non-English satellite DLLs from the private copied runtime, with a 221-count guard. The #61 WPF functional checks passed, but the same-process culture assertion failed after Set-Culture and blocked final package verification/upload; the child WPF process locale therefore remained unproven. Moved the assertion into the next PowerShell process that launches the app. In #62 attempt 2, the child process observed de-DE; WPF functional validation, owner lifecycle, PresentMon reporting, Direct and MO2 admissions, and component verification passed. Final snapshot check found 454 staging app files vs the 452 expected package files. Run #70 uploaded debug artifact `CP25-debug-symbols-run70-a1` (ID `17896699863`); comparing its SHA-256 inventory to the archived #59 ZIP identified both extras exactly: `runtime/shared/Microsoft.NETCore.App/10.0.16/.version` and `runtime/shared/Microsoft.WindowsDesktop.App/10.0.16/.version`, each 51 bytes. These are dot-prefixed metadata files from the official runtime packs. The existing `actions/upload-artifact@v4` package step excludes dot-prefixed files by default, so staging has 454 files while the actual artifact projection should have the expected 452 app files plus guide. Runs #66/#67 were invalid YAML at `.github/workflows/cp25-integration.yml:221` in the debug-symbol upload condition; fixed with a `${{ ... }}` expression in `83e308f58f3a9432d25301024591faa84cc0eab1`. Run #70 passed owner lifecycle, report, Direct/MO2 admission and WPF checks; it failed only the staging-vs-artifact file-count assertion. Implemented an exact two-marker projection guard, explicit hidden-file exclusion, artifact-visible inventory, and a temporary markerless runtime/app/WPF/owner-launcher probe that restores both marker files after testing. These changes are not validated yet. The visible-package byte estimate is 196,888,127 uncompressed bytes, pending final uploaded-artifact inspection. Do not retry until the workflow run-level failure can be diagnosed. No trimming, framework deletion, runtime component change, or native instrumentation change. Culture-check correction commit `d06fe765b0e449cd8fcee10fd951e4b8df61e16f`. Changes: runtime filter commit `37c74595ad899f7754f4a1d9a984cec6c8ba0ca0`; non-English test commit `21e83e5810ce64002cbbbd6bf4ca4a527b204711`; Build-Test commit `1111ab0e789a0a31e06bebafadfceb1b579737c5`; snapshot verifier `603da283bfb6f17b688e86a1809951bf8dc23486`; symbol upload `a1b2a5a404080fbb183b0445f99d8c88dedaf6f9`.
   **Next:** run the existing CP2.5 snapshot lane to validate the 452-file artifact projection and markerless runtime probe; inspect the uploaded artifact ZIP directly for exact count/bytes and verify the separate symbol artifact. Then complete managed/native dependency classification without deleting unresolved runtime files or changing component loading boundaries. Verify the final package and separate PDB artifact. Complete remaining runtime/component evidence; do not remove unresolved framework/native files or change component loading boundaries.

1. **2026-12-26 — PresentMon isolated timing anomalies, including reversed QPC order — IMPLEMENTED; CP2.5 #59 GREEN**
   The recovery preserves the sealed CSV/hash and source count, records up to two rejected frames and their recomputed reasons, and validates accepted/rejected accounting. The GCO-side resolver enforces the two-rejection limit. CP2.5 #58 failed only in the report fixture: historical derived reports were copied into a synthetic session, and production correctly rejected the stale session ID. The fixture now removes that copied `Reports` directory; archived capture and indexed profiler inputs remain untouched.
   Run [#59](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/actions/runs/51885436433), now published through release refresh [#7](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/actions/runs/51890616315), source `1140d289363e92f1290c64753c6783e167939925`: report passed with 13,369 source frames and exactly two rejected anomalies; Direct/MO2 lifecycle and admission checks passed; full CP2.5 package uploaded. Artifact ID `17887409148`, `Gs-Cyberpunk2077_v2.5_Optimizer-v1.2.8-run59-a1.zip`, SHA-256 `617651f70de1598a58c6fa485a5ef3c2a89eb0d9a74f58bbd714482f9c58e969`.
   CI verifies the implementation and package path, not gameplay or live-runtime performance.

2. **2026-12-26 — Documentation context consolidation — COMPLETE**
   Replaced startup rules with targeted retrieval and a 10-task rolling checkpoint. Docs-only; no CI required.

3. **2026-12-20 — CP2.5 CET 1.38.0 admission — CI VERIFIED; runtime OPEN**
   #51 GREEN 2/2; source `fe7fa27faa6bb18a2ab8833deddabdf8f4a81fb5`. Official CET 1.38.0 archive and exact ASI hashes verified; Direct/MO2 admission and restoration passed.
   Snapshot artifact 17368937460, SHA-256 `716b2f628549817bc9a41d3f88d086a6e240c71ce0dac4eb868529f593e5438c`.
   **Next:** owner validates the exact artifact in the intended CP2.5 runtime and reports the result; make no runtime claim before then.

4. **2026-12-20 — Personal collection migration assessment — PAUSED**
   No whole-collection compatibility claim. D9 SCC failed with seven errors; owner-approved D10 trial is prepared but not executed.
   Resume only on owner instruction; use the pinned checkpoint linked above.

5. **2026-12-20 — MO2 portable cold-launch correction — CI VERIFIED; launch symptom unresolved**
   Removed invalid valueless `-i` for portable mode; #48 GREEN 2/2. Owner later reproduced early exit in MO2 with and without profilers.
   Cause is not established. Stop speculative lifecycle fixes and further CI for this symptom.

6. **2026-12-20 — Closed incomplete-capture reset/reopen safety — VERIFIED**
   #44 exposed WPF cache repopulation after reset; #45 GREEN 2/2 verified reset, exact dated folder/journal/cache/transient state and reopen.
   This verifies recovery state only, not game launch.

7. **2026-12-09 — MO2 instance selection and lifecycle — CI VERIFIED**
   #42 GREEN 2/2 covered supported global/portable layouts, isolation, ownership and recovery. Portable uses normal current-instance state; global uses explicit named selection.
   Live MO2/game behavior is not established by CI.

8. **2026-12-09 — CP2.50 MO2 lifecycle smoke and recovery — CI VERIFIED; runtime caveat retained**
   #41 GREEN 2/2 covered executable identity refusal/recovery, owner composition and WPF contracts.
   The inspected executable mismatch was later clarified as the configured MO2 executable, not proof of the launched target.

9. **2026-12-10 — CP2.50 v1.2.8 integrated package and publication — COMPLETE**
   #47 GREEN 2/2; artifact 16361440566, SHA-256 `0d97c6e9f2e0913f5399e38ead36cc604009157669c059250542ad015a013ddd`; promoted through release workflow.
   Exact package provenance and bounded verification remain in [distribution docs](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/blob/b24ad4f503cd9e62ea43b988bad28bb69ead677a/docs/distribution/BUILD-PROVENANCE.md).

## Update rule

Keep these records newest first. Update the existing record when a task changes or closes. Before evicting an open obligation, move any still-open obligation or durable technical finding to the relevant existing research/architecture reference. Preserve exact evidence links and distinguish CI, package, live behavior and measured results.