# CP2.5 milestone recap

Completed milestones only. Current progress, remaining obligations, scoped refusals and next steps live in [CURRENT-TASK.md](../CURRENT-TASK.md). A checkpoint within an unfinished milestone does not close that milestone. This recap is updated when a milestone closes, not after every test or commit.

| Completed milestone | Acceptance | Evidence |
|---|---|---|
| Integrated CP2.5 development package and live gameplay | Complete (tested stack and development scope; not release approval) | [47488653019](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/actions/runs/47488653019) GREEN 2/2; [package 15920056266](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/actions/runs/47488653019/artifacts/15920056266), source 9be2570; owner confirms no issues with installer, optimization, native and frameworks. Two exact-manifest F11-complete sessions and 140 inventoried hashes verified. See evidence below. |
| Migration foundation, native correctness review and CI consolidation | Complete (bounded scope) | [Foundation archive](history/milestones/2026-12-04-cp25-migration-foundation.md); native corrections b426611 GREEN (GRSP 47273132382 2/2; G-Engine 47273132349 1/1); [CI containment](integration/CP25-CENTRAL-DEVELOPMENT.md#2026-12-04--consolidated-ci-entry-points) 12→3, 16 jobs retained, nine production workflows unchanged |
| Production freeze and central source import | Complete | [46825760437](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/actions/runs/46825760437), 670 exact donor blobs; production 2.31 frozen |

Completion of the foundation covers the compiled foundation, bounded static correctness review/corrections and CI consolidation, not full native admission, game runtime, combined application or semantic coverage. Cross-component evidence: [CP2.5 change-impact audit](integration/CP25-CHANGE-IMPACT-AUDIT.md).

## 2026-12-05 integrated development gameplay evidence

Owner-supplied `RESULTS(20261205-071100).zip`, SHA256 `0b5e7962ad26060528f8521228deec7d19d7fa124571f4d91b53b4404055f506`. Archive CRC valid. Both capture manifests match the final package manifest SHA256 `6933a433d2907104557f5a848f7e5d32533ceba3c693a51c9ebce578eb533a18`. Verified each of 45 CET, 24 GRSP and one PresentMon file per capture by recorded size/SHA256 (140 total); no mismatch. Both receipts report Restored=true, CollectInvoked=true, PresentMonStopVerified=true, Skipped=[], TargetGame=2.5. Both GRSP markers F11_STOP, COMPLETE, frame quality GOOD, 12 merged thread shards, zero unresolved static calls/dropped spike/hotpath rows. Combined report F11 intersection verified. Owner states installer, optimizations, native and frameworks work; no observed issues.

| Chronological capture | 073600 | 075155 |
|---|---:|---:|
| Session | d76d6f9e798747c6a35a06c1c896e4fa | 818839e786844411aab6e785adaaba08 |
| Common duration (s) | 452.07 | 565.995 |
| Aligned PresentMon frames | 30770 | 46038 |
| CET calls/s | 7440.7 | 4988.166 |
| CET exclusive ms/s | 62.947686 | 71.267854 |
| GRSP calls/s | 411861.867 | 243938.048 |
| GRSP instrumented exclusive ms/s | 213.130922 | 111.955148 |
| Lua allocation requests/s | 17021.696 | 11477.163 |
| Positive allocated MiB/s | 1.991515 | 1.471903 |
| GC collector ms/s | 16.068112 | 13.0465 |
| Present interval P99 ms | 33.2271 | 28.737 |
| Worst present interval ms | 47.7382 | 68.1641 |
| REDscript generation plan source files | 1273 | 1286 |
| Eligible generic source edits / ready rule families | 41 / 5 | 0 / 0 |

All five formerly ready generic families are ALREADY_COMPLETE in the second source plan (source-cname-membership, blackboard-definitions, immutable-action-event-snapshot, shared-player-signal, stable-array-bound). Source-stack identities differ, so this is not a controlled replay or matched performance benchmark. 0-Engine measured exclusive attribution 10.766264 to 30.480481 ms/s despite zero instrumented workload-service clients in second capture; no causal claim or sum of CET/GRSP. Native logs, loaded DLL hashes, exact generated ZIP and SCC output are not in archive. Aggregate activity and current profiler adapter parity remain separate, as do combined SCC, wider semantics, and release approval. No stable release or CP2.31 changes.

## Historical evidence

- [D dispatch investigation — incomplete, parked on user direction](history/milestones/2026-12-04-cp25-D-dispatch-incomplete.md) · [exact original revision](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/blob/f64b86333f1fef0f4db6f0dc8bb3a3851fb47aea/docs/LATEST-WORK.md). Preserve all validated findings and outstanding obligations. Full dispatch parity remains outstanding; both capabilities explicitly refused for first development package with proven generated fallback. No repeat of established evidence or native live admission implied.

- [Pre-governance plan snapshot](history/milestones/2026-12-04-cp25-pre-governance/CURRENT-TASK.md) · [original pinned path](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/blob/91091327e86fa97206b1f517074f5bcfee38fd6e/CURRENT-TASK.md).
- [Pre-governance complete investigation ledger](history/milestones/2026-12-04-cp25-pre-governance/LATEST-WORK.md) · [original pinned path](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/blob/91091327e86fa97206b1f517074f5bcfee38fd6e/docs/LATEST-WORK.md). Contains exact early input/owner, SCC, corpus, semantic, preflight and native evidence. Original relative links resolve at the pinned paths; archived text is historical, not instructions.
- [Completed foundation report](history/milestones/2026-12-04-cp25-migration-foundation.md) · [exact original revision](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/blob/aa49223cf469a78db00f887151314b2ec758c353/docs/LATEST-WORK.md). Remaining native and runtime obligations are carried forward in CURRENT-TASK. No incomplete native capability promoted.

- [Retired central active journal](history/milestones/2026-12-05-cp25-retired-active-journal.md) · [exact original revision](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/blob/734b9c0a8b5b49bc076af6a65fdf2db31d9b82d5/docs/LATEST-WORK.md). Byte-identical archive at the 2026-12-05 documentation reset; includes the successful manual controller test, subsequent automatic-gate work and all preceding integration evidence. It is historical and contains superseded requirements. Original relative links resolve at the pinned original path. No new milestone completion is asserted by archiving it. [Prior active-status recap](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/blob/734b9c0a8b5b49bc076af6a65fdf2db31d9b82d5/docs/MILESTONE-RECAP.md) remains available in Git history.
