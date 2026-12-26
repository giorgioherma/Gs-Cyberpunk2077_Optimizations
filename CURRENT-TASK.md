# Current task — rolling checkpoint

**Updated 2026-12-26.** Repository: `giorgioherma/Gs-Cyberpunk2077_Optimizations`  
**Active branch:** `dev/cp25-compatibility`  
**Current HEAD:** `39816e07645d6b1e215eb3b32258e08682d14076` (PresentMon derived-frame validation fix; see record 1)

## Standing state

- CP2.51 compatibility and development remain **PAUSED** by owner decision (2026-12-08). Resume only on explicit owner direction; no scheduled checks or automatic retargeting.
- CP2.5 CET 1.38.0 exact admission is verified in CI #51, but live game/runtime validation remains open. CI/package admission is not proof of native runtime compatibility.
- Local collection migration is a separate read-only research lane. Its detailed checkpoint is preserved at [pinned D10 research state](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/blob/6dde751b1381eeabf48f9abf3ca4852e66ca1815/CURRENT-TASK.md); D10 has not run and the remaining assessment is parked. Do not modify game installs, staging or Vortex data.
- Main / CP2.31 v1.2.8 and production/component repositories remain frozen. No release, version/pin change, deployment or new workflow is authorized by the PresentMon fix.

## Rolling task records (maximum 10; newest first)

1. **2026-12-26 — PresentMon derived-frame resilience and report diagnostics — IMPLEMENTED; Windows verification BLOCKED**
   Commit [`39816e07645d6b1e215eb3b32258e08682d14076`](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/commit/39816e07645d6b1e215eb3b32258e08682d14076) on `dev/cp25-compatibility`. Preserves source CSV/hash, rejects at most two explicitly classified zero-interval/QPC-regression rows in derived chronology, validates accounting and reasons in both owner reporters, includes rejection details in JSON, and surfaces the underlying report exception in the UI. Added synthetic and disposable-fixture regression coverage; documentation is in [GCO PresentMon profiler reporting](docs/integration/GCO-PRESENTMON-PROFILER-REPORTING.md).
   Full integration workflow #1186 was manually dispatched against this commit, but failed in 9 seconds at the pre-build guard: `CP25_PACKAGE_NOT_ADMITTED: central source package integration pending; Current/CP2.31 fallback forbidden`. The report test did not run. No branch guard was bypassed; no local .NET SDK is available in this environment.
   **Next:** run the focused report fixture on an already-approved Windows validation route after the branch’s central source package integration is admitted. Do not backport to frozen CP2.31/main or alter the guard as part of this task.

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

10. **2026-12-07 — CP2.31 v1.2.8 release and production freeze — COMPLETE**
    Owner-approved release completed; main remains frozen. Exact dual-target provenance is in the distribution documentation linked above.

## Update rule

Keep these records newest first. Update the existing record when a task changes or closes. Before evicting an open obligation, move any still-open obligation or durable technical finding to the relevant existing research/architecture reference. Preserve exact evidence links and distinguish CI, package, live behavior and measured results.