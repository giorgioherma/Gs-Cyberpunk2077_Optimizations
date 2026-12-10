# GCO milestone recap

Completed milestones only, with bounded acceptance and evidence. The published versions, exact source and current scope are in [release documentation](distribution/RELEASE-v1.2.8.md) and [CURRENT-TASK.md](../CURRENT-TASK.md). Earlier investigations retain their original bounds.

| Completed milestone | Verified outcome | Evidence |
|---|---|---|
| Parallel GCO v1.2.8 publication (2026-12-10) | CP2.31 #1184 GREEN 1/1; CP2.50 #47 GREEN 2/2; promotion #4 GREEN; independent archive checks and re-download SHA-256 matched both published ZIPs. | [Release record](distribution/RELEASE-v1.2.8.md), [change map](distribution/CHANGES-v1.2.8.md), [publication CI](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/actions/runs/48465875105). |
| Final UI, distribution and controller support-only admission | Integrated development build #37 GREEN 2/2; functional WPF, owner composition/restoration, controller no-support-only admission and final package checks. No new full-stack live repeat. | [47934365458](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/actions/runs/47934365458), [artifact 16110134363](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/actions/runs/47934365458/artifacts/16110134363), source `8b3cfbe`. |
| Final CP2.5 engineering integration | GREEN 2/2; compiled managed/native owners, Direct/MO2, package integrity and restoration contracts. Development distribution only; new gameplay, measurement and full personal collection SCC deferred by owner. | [47700305288](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/actions/runs/47700305288), [artifact 16008138712](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/actions/runs/47700305288/artifacts/16008138712), source `0474fa9`. [Detail](#2026-12-06-final-cp25-engineering-integration) |
| Exact semantic replacement batch | Nine historical owners, 14 rules: 11 emitted/composed, two author-satisfied, one legacy CET implementation absent. Scoped SCC and repeat no-op verified; all 155 rules retained. No gameplay or measured gain claim. | [47669180476](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/actions/runs/47669180476) GREEN 2/2, source `2880e9d`. [Detail](#2026-12-06-exact-semantic-replacement-batch) |
| Integrated development package and live gameplay | Two exact-manifest F11-complete captures, 140 file hashes verified; owner reported working installer, optimizations, native and frameworks. Different source stacks; not a controlled performance comparison or release approval. | [47488653019](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/actions/runs/47488653019), [artifact 15920056266](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/actions/runs/47488653019/artifacts/15920056266), source `9be2570`. [Detail](#2026-12-05-integrated-development-gameplay-evidence) |
| Migration foundation, native correctness review and CI consolidation | Compiled foundation and bounded static/native corrections; 12→3 CP2.5 workflows, 16 jobs retained, nine production workflows unchanged. Not blanket native/runtime or semantic coverage. | [Foundation archive](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/blob/94f8c85a825aa9385e13ae4cb5a66279d5eb3ec8/docs/history/milestones/2026-12-04-cp25-migration-foundation.md); GRSP [47273132382](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/actions/runs/47273132382), G-Engine [47273132349](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/actions/runs/47273132349), source `b426611`; [CI containment](integration/CP25-CENTRAL-DEVELOPMENT.md#2026-12-04--consolidated-ci-entry-points). |
| Production freeze and central source import | 670 exact donor blobs; production 2.31 frozen. | [46825760437](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/actions/runs/46825760437). |

## 2026-12-06 final CP2.5 engineering integration

Native corrected-profiler parity [47678459135](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/actions/runs/47678459135) GREEN 3/3; SDK [47678831980](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/actions/runs/47678831980) GREEN 2/2, CTest 10/10; combined replay [47679112096](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/actions/runs/47679112096) GREEN 2/2, 196 CET transforms, 31 REDscript edits, 114 emitted files, repeat no-op, scoped official SCC 0.5.32 PASS. Exact package/native hashes and boundaries: [pinned integration evidence](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/blob/6dde751b1381eeabf48f9abf3ca4852e66ca1815/docs/MILESTONE-RECAP.md#2026-12-06-final-cp25-engineering-integration). The former pending final distribution snapshot is superseded by verified build #37 above.

## 2026-12-06 exact semantic replacement batch

Exact stock/generated SCC and actual Analyze/Generate replay passed within the nine-owner scope. Detailed source associations, failed intermediate experiments, corrections, evidence and exclusions: [pinned semantic evidence](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/blob/6dde751b1381eeabf48f9abf3ca4852e66ca1815/docs/MILESTONE-RECAP.md#2026-12-06-exact-semantic-replacement-batch). No independent whole-mod compatibility or whole collection claim.

## 2026-12-05 integrated development gameplay evidence

Both original capture manifests, F11 synchronization, provenance, counters and limitations: [pinned gameplay evidence](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/blob/6dde751b1381eeabf48f9abf3ca4852e66ca1815/docs/MILESTONE-RECAP.md#2026-12-05-integrated-development-gameplay-evidence).

## Historical evidence

- [Previous full milestone recap](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/blob/6dde751b1381eeabf48f9abf3ca4852e66ca1815/docs/MILESTONE-RECAP.md) retains all exact technical evidence, intermediate history and archival pointers.
- [Historical research and parked dispatch investigation](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/blob/6dde751b1381eeabf48f9abf3ca4852e66ca1815/docs/MILESTONE-RECAP.md#historical-evidence). Parked work is not completed or reopened by this recap.
- [Cross-component change-impact audit](integration/CP25-CHANGE-IMPACT-AUDIT.md).

The personal collection assessment and CP2.51 migration are paused; completed sub-checkpoints are not full stage acceptance. Keep this recap concise and add a milestone only when its defined acceptance is met. Git history retains superseded details.
