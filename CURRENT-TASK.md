# Current task — rolling checkpoint

**Updated 2026-12-26.** Repository: `giorgioherma/Gs-Cyberpunk2077_Optimizations`  
**Active branch:** `dev/cp25-compatibility`  
**Verified base HEAD before this documentation change:** `d6cfd0858fb9debc1fdcc956d06441f3541c97c8` (green CP2.5 CET 1.38.0 snapshot CI #51 checkpoint)

## Standing state

- CP2.51 compatibility and development remain **PAUSED** by owner decision (2026-12-08). Resume only on explicit owner direction; no scheduled checks or automatic retargeting.
- CP2.5 CET 1.38.0 exact admission is verified in CI #51, but live game/runtime validation remains open. CI/package admission is not proof of native runtime compatibility.
- Local collection migration is a separate read-only research lane. Its detailed checkpoint is preserved at [pinned D10 research state](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/blob/6dde751b1381eeabf48f9abf3ca4852e66ca1815/CURRENT-TASK.md); D10 has not run and the remaining assessment is parked. Do not modify game installs, staging or Vortex data.
- Main / CP2.31 v1.2.8 and production/component repositories remain frozen. This documentation task authorizes no release, version/pin change, deployment or new workflow.

## Rolling task records (maximum 10; newest first)

1. **2026-12-26 — Documentation context consolidation — COMPLETE**
   Replaced startup rules with targeted retrieval and a 10-task rolling checkpoint. Docs-only; no CI required.

2. **2026-12-20 — CP2.5 CET 1.38.0 admission — CI VERIFIED; runtime OPEN**
   #51 GREEN 2/2; source `fe7fa27faa6bb18a2ab8833deddabdf8f4a81fb5`. Official CET 1.38.0 archive and exact ASI hashes verified; Direct/MO2 admission and restoration passed.
   Snapshot artifact 17368937460, SHA-256 `716b2f628549817bc9a41d3f88d086a6e240c71ce0dac4eb868529f593e5438c`.
   **Next:** owner validates the exact artifact in the intended CP2.5 runtime and reports the result; make no runtime claim before then.

3. **2026-12-20 — Personal collection migration assessment — PAUSED**
   No whole-collection compatibility claim. D9 SCC failed with seven errors; owner-approved D10 trial is prepared but not executed.
   Resume only on owner instruction; use the pinned checkpoint linked above.

4. **2026-12-20 — MO2 portable cold-launch correction — CI VERIFIED; launch symptom unresolved**
   Removed invalid valueless `-i` for portable mode; #48 GREEN 2/2. Owner later reproduced early exit in MO2 with and without profilers.
   Cause is not established. Stop speculative lifecycle fixes and further CI for this symptom.

5. **2026-12-20 — Closed incomplete-capture reset/reopen safety — VERIFIED**
   #44 exposed WPF cache repopulation after reset; #45 GREEN 2/2 verified reset, exact dated folder/journal/cache/transient state and reopen.
   This verifies recovery state only, not game launch.

6. **2026-12-09 — MO2 instance selection and lifecycle — CI VERIFIED**
   #42 GREEN 2/2 covered supported global/portable layouts, isolation, ownership and recovery. Portable uses normal current-instance state; global uses explicit named selection.
   Live MO2/game behavior is not established by CI.

7. **2026-12-09 — CP2.50 MO2 lifecycle smoke and recovery — CI VERIFIED; runtime caveat retained**
   #41 GREEN 2/2 covered executable identity refusal/recovery, owner composition and WPF contracts.
   The inspected executable mismatch was later clarified as the configured MO2 executable, not proof of the launched target.

8. **2026-12-10 — CP2.50 v1.2.8 integrated package and publication — COMPLETE**
   #47 GREEN 2/2; artifact 16361440566, SHA-256 `0d97c6e9f2e0913f5399e38ead36cc604009157669c059250542ad015a013ddd`; promoted through release workflow.
   Exact package provenance and bounded verification remain in [distribution docs](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/blob/b24ad4f503cd9e62ea43b988bad28bb69ead677a/docs/distribution/BUILD-PROVENANCE.md).

9. **2026-12-07 — CP2.31 v1.2.8 release and production freeze — COMPLETE**
   Owner-approved release completed; main remains frozen. Exact dual-target provenance is in the distribution documentation linked above.

10. **2026-12-08 — CP2.51 target decision / hold — OPEN, PAUSED**
    No technical CP2.51 compatibility test was performed.
    Reassess target/framework deltas only after explicit owner resumption; do not infer ABI or compiler breakage from reports.

## Update rule

Keep these records newest first. Update the existing record when a task changes or closes. Before evicting record 10, move any still-open obligation or durable technical finding to the relevant existing research/architecture reference. Preserve exact evidence links and distinguish CI, package, live behavior and measured results.