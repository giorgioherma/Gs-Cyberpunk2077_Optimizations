# Current task — rolling checkpoint

**Updated 2026-12-29.** Repository: `giorgioherma/Gs-Cyberpunk2077_Optimizations`  
**Active branch:** `dev/cp25-compatibility`  
**Verified package source checkpoint:** `b956ce17de916f8709584fa483200aec9199a02d` (full CP2.5 v1.2.8 development snapshot #83 GREEN; CP2.31 branch untouched; no release or live-install changes).

## Standing state

- CP2.51 compatibility and development remain **PAUSED** by owner decision (2026-12-08). Resume only on explicit owner direction; no scheduled checks or automatic retargeting.
- CP2.5 CET 1.38.0 exact admission is verified in CI #51, but live game/runtime validation remains open. CI/package admission is not proof of native runtime compatibility.
- Local collection migration is a separate read-only research lane. Its detailed checkpoint is preserved at [pinned D10 research state](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/blob/6dde751b1381eeabf48f9abf3ca4852e66ca1815/CURRENT-TASK.md); D10 has not run and the remaining assessment is parked. Do not modify game installs, staging or Vortex data.
- The PresentMon fix itself did not authorize a release. The owner later explicitly authorized replacement of both v1.2.8 assets. Release refresh #9 published the minimized CP2.5 and CP2.31 packages without changing the version/tag or component pins. No game installation, staging or Vortex data was modified.

## Owner-authorized combined profiler report — CP2.5 FULL LIFECYCLE CI VERIFIED

The CP2.5 report path uses one v2 structural readiness gate in the report service and WPF UI. Missing, stale, wrong-session, corrupt or incomplete reports cannot enable CONTINUE. The generator rebuilds from the sealed CET/GRSP and raw PresentMon profiler results, without a Resolver handoff. It publishes the replacement report with rollback protection and does not require the old report schema.

Run [#81](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/actions/runs/52017469949) completed GREEN on `dev/cp25-compatibility`, source `a15d707c4e3ee73ab52701093faa4d74f3d5241d`. The report lifecycle used the exact packaged Core assembly and a real capture fixture: 13,369 PresentMon frames, 491,140 CET windows and 13,368 REDscript frames. It recorded the two isolated PresentMon timing anomalies, retained hash-accounted source evidence and confirmed stale v1 report regeneration. The actual CP2.5 WPF smoke passed, including report admission/readiness and first-click single-flight behavior. Direct and MO2 owner composition, framework admission, snapshot checks and package verification also passed. No game was launched; this is CI/package validation, not live gameplay validation.

Artifacts from #81:
- Main CP2.5 package: [artifact 17938868084](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/actions/runs/52017469949/artifacts/17938868084), `Gs-Cyberpunk2077_v2.5_Optimizer-v1.2.8-run81-a1`, 86,724,625 bytes; SHA-256 `0786977bb0f038e396f688873ae2726cb85a1047000518acef79dc6cf777a649`.
- Debug symbols: [artifact 17939097495](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/actions/runs/52017469949/artifacts/17939097495), `CP25-debug-symbols-run81-a1`, 706,169 bytes; SHA-256 `2b2d22b1fd1b8477ac9b32a46d5747007794d849efa98415656e809786a1ae62`.
- Verified input identity: artifact 17939411490, SHA-256 `d4a071dbed7e945053a54ec922930862d37bf6814304eb8cbcce4fc23aec6ee3`.

Report and Resolver continue to read profiler results independently; the report contains no Resolver handoff. No 2.31 files or branch were changed by this CP2.5 work. No release was published by this task.

## Rolling task records (maximum 10; newest first)

1. **2026-12-29 — CP2.5 transfer of verified retention and BeAJoyToy fixes — FULL DEVELOPMENT SNAPSHOT GREEN**
   CP2.31 remained untouched. Source transfer commit `3b3aa6ba8d2f6d959e2cf1bd8ed5a18ff988757d` brought in the reviewed CET uncapped retention correction, only the GRSP spike/hot-path cap removals, and the two approved BeAJoyToy rules/injectors. The CP2.5 semantic catalog contains 113 rules. Semantic workflow [#70](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/actions/runs/52603916860) passed generated-output, pristine/generic-input, repeated-run, safety and line-ending contracts.
   GRSP native workflow [#22](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/actions/runs/52602498104) passed standard and strict-F11 tests. Artifact [18180023124](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/actions/runs/52602498104/artifacts/18180023124): archive SHA-256 `4781148f713f2a5f5a6bdc27e893a4907bfbf18e1baed180bb237ea2e1e6c362`; DLL SHA-256 `1f279656dabf18a63a0018e1b37a347e48a37e780efe1bd0b329d4c8a7f721e0`.
   CET native workflow [#27](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/actions/runs/52611782345) produced the target CET 1.38.1/CP2.5 profiler from source `d4a27a6d727f7beb0a2dedbc5e16a3c771408482`: artifact [18184576393](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/actions/runs/52611782345/artifacts/18184576393), archive SHA-256 `f7cfbabafae768c01e69da8ca3bfe96ad7d8cc5258f0487c2150873d5e2c978e`, DLL SHA-256 `e7ef15c1f90c4492d69d309b34681d2e0e12f0bb653c6a04f036d9ce4cd0ba1b`; matching PDB evidence artifact [18184701034](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/actions/runs/52611782345/artifacts/18184701034), archive SHA-256 `f239294e7956eef36e5486e7aca4f0086667acf702d196c34019f674d39b5900`. Dispatch evidence and exact-image Windows unwind/transaction regression both passed in native workflow [#28](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/actions/runs/52616062963). The matched PDB confirms unchanged owner size/nested offsets and new singleton RVAs `0x78d5c8`/`0x78d600`; the profiler After-frame identity and source evidence boundaries were updated from that exact pair.
   G-Engine SDK workflow [#29](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/actions/runs/52616390067) passed against the rebuilt profiler identity. Artifact [18185341594](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/actions/runs/52616390067/artifacts/18185341594), source `3cf585131360bd7edbb79576661bfb0e740c9136`, archive SHA-256 `0c73586987fd9f8727b08d4edfdbd01782e5f8b6f0b699bd8986c98316db9bee`, DLL SHA-256 `668bfb147eaf41799849086eba33260c4a2567411877f12ae79245792b026cf4`. Its provenance retains `runtimeValidated=false` and `privateDispatchAdmitted=false`; the package admission is for this development snapshot only, and the conservative live-certification refusal and stock/Lua fallback remain.
   Full integration workflow [#83](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/actions/runs/52617770061) completed GREEN on package source `b956ce17de916f8709584fa483200aec9199a02d`. It verified exact producer provenance and generating-source parity, report fixture, lifecycle, Direct/MO2 admission, CET 1.38.0, installer behavior, combined owner composition, snapshot layout and launchers. Main GCO v1.2.8 CP2.5 development artifact [18185544211](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/actions/runs/52617770061/artifacts/18185544211), `Gs-Cyberpunk2077_v2.5_Optimizer-v1.2.8-run83-a1`, 86,733,517 bytes, archive SHA-256 `da088e9c16789aec338800a8c23c7c672e0e8461a39330f73a56318e5f103cab`. Separate debug-symbol artifact [18186761417](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/actions/runs/52617770061/artifacts/18186761417), SHA-256 `f7e3001a1241bcc73a3b6d3763ea8b016171d1aef119d983bb0ef22f52f99579`. Verified input identity artifact [18186691558](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/actions/runs/52617770061/artifacts/18186691558), SHA-256 `f01d70a1293b7654ff87e20a66b0db41d0d560847f022a649f4b6cd2c306c989`. No release was published.
   **Remaining:** owner live-game validation is still required for actual runtime compatibility and performance; green CI does not establish gameplay behavior or savings.
1. **2026-12-26 — CP2.5 distribution minimization — PHASES 1–5 COMPLETE; run #71 VERIFIED**
   Baseline is the exact current CP2.5 #59 archive: 681 files, 93,014,619 compressed bytes, 216,452,151 uncompressed bytes. It contains 221 non-English satellite resource DLLs and 7 PDBs. The package now excludes those 228 entries and keeps all seven PDBs in a separate debug artifact. The existing managed publish and private runtime staging copy were adjusted for English-only resources; explicit artifact upload policy excludes hidden files. Runtime marker files `.version` remain intact in staging; exact artifact-visible inventory expects those two hidden files to be omitted by artifact upload.
   Run #71 completed GREEN at source `367bf5e93a27663068eb8642101f83f5f852ea52`: [workflow run](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/actions/runs/51911413441). It passed 28/28 owner-lifecycle steps, the de-DE child WPF process, PresentMon report, Direct/MO2 admission and composition, actual package runtime discovery, apphost, WPF and owner launchers with both hidden `.version` markers absent, and exact artifact projection verification. The main ZIP is artifact `17897844280`, `Gs-Cyberpunk2077_v2.5_Optimizer-v1.2.8-run71-a1`: 453 entries (452 app files + guide), 196,888,127 uncompressed bytes, 86,164,935 compressed bytes, SHA-256 `28b8f38de654438ab858b1eb6ba355312810dd881dd35f80c15ddb08bf16694c`. The separate debug ZIP is artifact `17898371606`, `CP25-debug-symbols-run71-a1`: 10 entries (7 PDBs plus inventories/metrics), 705,202 compressed bytes, SHA-256 `89a624a5a1d8f75296bc7be591151a84c5ee56be61db74729ab6059dcf6f24e5`. Both downloaded ZIPs passed integrity checks. Against #59, the production archive has 228 fewer entries (33.48%), 19,564,024 fewer uncompressed bytes (9.04%) and 6,849,684 fewer compressed bytes (7.36%). The expected final layout is 453 total archive entries, compared with the Phase 2 target of 453 including the guide.
   Phase 3 review: the app targets self-contained `net10.0-windows`, explicitly enables WPF and Windows Forms, and explicitly disables single-file and trimming. Static app dependencies include SharpVectors.Wpf, System.Management, System.Text.Json reporting and XML-backed WPF/SVG paths. The Windows Desktop manifest includes WinForms design assemblies and WPF native assets; official runtime host, diagnostics and native support files remain in the portable distribution. No evidence proves any of the 248 previously unresolved runtime files removable, and no framework edits or trimming were attempted. Keep them.
   Phase 4 review: the two `G.CETProfiler.Core.dll` copies are byte-identical but belong to separate CET profiler and CET resolver executable directories, each with its own app dependency context and independent launch/ownership. Sharing them would change that loading boundary; no existing shared loader infrastructure supports it. Keep both. No native instrumentation was changed.
   Phase 5 is CI/package verified within its established scope. It establishes operation with the bundled runtime and multilevel lookup disabled in the markerless probe; it does not claim live Cyberpunk gameplay or a physically runtime-free host. Direct and MO2 were validated through integration/admission workflows, not a live installed Vortex/MO2 session.
   The minimized CP2.5 package was published by release refresh [#9](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/actions/runs/51932041360): release asset `945723146`, `Gs-Cyberpunk2077_v2.5_Optimizer-v1.2.8-run71-a1.zip`, 86,164,935 bytes, SHA-256 `28b8f38de654438ab858b1eb6ba355312810dd881dd35f80c15ddb08bf16694c`. The prior #59 asset was removed after the exact CI artifact was re-downloaded and hash-checked. The tag and version remain v1.2.8. CP2.31 was independently validated and published in the same refresh.
   **Next:** no further CP2.5 package minimization is supported by current dependency evidence.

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