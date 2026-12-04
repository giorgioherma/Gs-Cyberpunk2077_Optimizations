# CP2.5 milestone recap

Status snapshot at source [6a26d66b](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/commit/6a26d66be9dfbba0e80a9bc0608aa6bc9ffd8bed), 2026-12-04. D1 SDK port implemented and build requested; independent lanes unchanged. No game runtime validation. [Master plan](../CURRENT-TASK.md) owns acceptance criteria; [active milestone](LATEST-WORK.md#current-state-summary) owns next executable work.

| Milestone | Status | Evidence / remaining gate |
|---|---|---|
| Production freeze and central source import | Complete | [46825760437](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/actions/runs/46825760437), 670 exact donor blobs; production 2.31 frozen |
| A — Inputs/provenance | Partial | Exact stock cache, SCC pair and profiler candidate artifacts available; final package pins and complete dependency inputs outstanding |
| B — Profiler owner integration | Partial; fixture proof green | [46828740448](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/actions/runs/46828740448), [46829383261](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/actions/runs/46829383261): staging, owner publish and disposable install/F11/restore; GRSP prior positive live capture, CET 2.5 integrated runtime not established |
| C — Windows SCC/framework | Partial | [46835748357](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/actions/runs/46835748357) actual 0.5.32 supplied one-script and standalone framework compilation; [46937490233](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/actions/runs/46937490233) isolated seven-owner stock/generated proof; complete combined stack dependency-blocked |
| D — G-Engine native runtime | Active D1 SDK/services; dispatch D2/D3 incomplete and parked | Exact-image installer, lock and exception fixtures green ([47252613625](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/actions/runs/47252613625), [47253319966](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/actions/runs/47253319966), [47253623331](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/actions/runs/47253623331)); [archived dispatch resume state](history/milestones/2026-12-04-cp25-D-dispatch-incomplete.md). SDK pinned; [first actual SDK-linked build 47259688624](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/actions/runs/47259688624) in_progress; no CP2.5 runtime admission or package approval |
| E — Package/session compatibility | Partial | [46941086013](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/actions/runs/46941086013) exact framework identity preflight; target-bound package, journal, direct/MO2 lifecycle and generation integration outstanding |
| F — Existing semantic migration | Partial | [46937490233](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/actions/runs/46937490233) focused actual source generation, 157 REDscript edits / 45 files, repeat zero; 155 IDs retained; full SCC and runtime gates open. [Owner checklist](integration/CP25-SEMANTIC-NEXUS-PORTS.md) |
| G — Integrated development ZIP | Pending | Requires sufficient A–F evidence and explicit capability refusals; no package ready |
| H — Integrated live capture | Pending | One verified combined capture after G |
| I — Release readiness | Pending | Matched gameplay, performance, cleanup and approval |

## Historical evidence

- [D dispatch investigation — incomplete, parked on user direction](history/milestones/2026-12-04-cp25-D-dispatch-incomplete.md) · [exact original revision](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/blob/f64b86333f1fef0f4db6f0dc8bb3a3851fb47aea/docs/LATEST-WORK.md). Preserve all validated findings and outstanding obligations. Resume D2 official and D3 profiler independently after D1 SDK/service build. No milestone completion implied.

- [Pre-governance plan snapshot](history/milestones/2026-12-04-cp25-pre-governance/CURRENT-TASK.md) · [original pinned path](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/blob/91091327e86fa97206b1f517074f5bcfee38fd6e/CURRENT-TASK.md).
- [Pre-governance complete investigation ledger](history/milestones/2026-12-04-cp25-pre-governance/LATEST-WORK.md) · [original pinned path](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/blob/91091327e86fa97206b1f517074f5bcfee38fd6e/docs/LATEST-WORK.md). Contains exact early input/owner, SCC, corpus, semantic, preflight and native evidence. Original relative links resolve at the pinned paths; archived text is historical, not instructions.
- CP2.5 native investigation is still open; its detailed current lane history is retained in LATEST-WORK. No incomplete milestone promoted by this reorganization.
