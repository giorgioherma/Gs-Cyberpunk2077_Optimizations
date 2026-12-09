# Current assignment — CP2.5 local collection migration

**Updated 2026-12-08 | Project PAUSED by owner | Resume checkpoint: D10 prepared, not executed.**

## Owner-directed hold — CP2.51 release

Owner decision, 2026-12-08: suspend all collection compatibility and GCO development work pending clarity on CP2.51 and subsequent framework/mod releases. Wait for the owner's explicit instruction to resume; no scheduled checks, compilation, acquisition, implementation, CI or automatic retargeting. Preserve both existing installations, local workspace, acquired candidates and branch state. CP2.31 and CP2.5 remain the established research baselines; no decision to adopt CP2.51 or a later version has been made.

Published CP2.51 patch notes describe primarily corrective gameplay/content changes. The owner does not regard those changes alone as grounds to redo the compatibility investigation. Reports of CET/RED4ext issues do not establish native ABI, RTTI, compiler or framework implementation breakage; a version mismatch is plausible, not verified. Other framework status and binary-level deltas remain unknown. No CP2.51 technical test or compatibility determination has been performed in this project.

On explicit resumption, first establish the chosen game target, current upstream framework support and actual relevant deltas. If a newer target is selected, reuse existing ownership, acquisition and compatibility evidence where identities/dependencies still match; compare executable/native hooks, RTTI, SCC/base cache, archive/TweakDB and framework changes only as needed. Do not restart the entire investigation or assume prior compatibility extends to a new target. D10 remains the exact CP2.5 resume point if that target is retained. The plan below is parked, not an instruction to execute now.

## Owner-authorized exception — CP2.50 MO2 smoke test (2026-12-09)

Collection migration and CP2.51 remain paused. Owner authorizes scoped CP2.50 lifecycle cleanup: remove unnecessary checks and actionable dead ends, preserve all important rules, existing functionality, tempo, UI and user guidance; make shared managed logic target-neutral where practical. CP2.31 main remains frozen until verified CP2.5 changes and separate backport authorization.

**Bridge correction:** original public v1.2.7 bridge was absent from both installers' ownership allowlists. Actual installed bridge: 37,150 bytes, SHA-256 `7942ab098e89f49a09c8f79c34cf94c3b1dadb2c80eda39cffe917242529eba4`, LF-normalized SHA-256 `b913ef999889643ba7654f6670697af29f8e4d123aefd38cb33b74660d24ccf1`, source 824a42eb. CP2.5 correction e44d78d reproduces those exact installed bytes and tests cross-target replacement and modified/foreign-file refusal. [CI #39](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/actions/runs/48192227681) GREEN 2/2; independently reviewed actual job 147922816972 and artifact 16232920314, ZIP digest `d4f463aab76e67a7219f79fa0b3059c198189c5e428b0fae7bdf05b6e75af812`, 682 files. Owner's subsequent live VERIFY got through bridge/profile and displayed all four framework indicators green, 104 enabled mods. No CP2.31 correction or release authorized.

**Live smoke result — executable identity / INSTALL PROFILERS (run #41):** owner's new screenshot shows all four CP2.50 frameworks green, 104 enabled mods, bridge connected, but the inspected physical `F:\Cyberpunk 2077\bin\x64\Cyberpunk2077.exe` reports product 2.31, fixed PE 3.0.80.51928 and mismatched SHA-256. Required CP2.50 PE is 3.0.88.46235 and hash d36e74c47592e9c656ae250078cb40b2be63c782af5bfbeff2280d43e653fab4. The screenshot confirms a real mismatch of the inspected file, not a read/share failure. It does NOT establish which executable MO2 actually launches or whether an effective CP2.50 executable is provided by an overlay/root mapping. Earlier supplied CP2.50 executable was reported to match the reference; this is not evidence that the F: file matches.

**Implementation and verification:** b15b323 and 89e36c1 isolate collection/report/restoration from new-run eligibility, share managed target facts, preserve owner/session/profile/capture identity, and provide actionable diagnostic distinctions. CI #40 failed an existing diagnostic wording assertion; e8cdd86 restored the executable identity category without weakening tests. [CI #41](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/actions/runs/48200307623) GREEN 2/2; independently reviewed owner job 147950712884: both RED4ext versions in Direct and MO2, exact executable read/share refusal/recovery, actual WPF installer and functional tests, combined owner composition, final developer snapshot all passed. [Artifact 16236750939](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/actions/runs/48200307623/artifacts/16236750939), ZIP SHA-256 32e30750e9af5e990567d0d6dda9c01abc5a475c2eedd49a19437371317d1c42. Live installation acceptance remains blocked by the inspected executable discrepancy, not an established application defect. No new compatibility hash, native changes or additional CI authorized on this evidence.

**Live identity clarification:** owner acknowledged modifying the configured MO2 executable rather than selecting a separate game instance. No admission change required on that evidence. Owner is creating a CP2.50 global instance alongside the existing portable instance. Live smoke acceptance remains pending.

**Owner-authorized MO2 scope correction:** one user-selected MO2 application path; ordinary portable and global configurations under the current Windows user's OS-provided LocalAppData/ModOrganizer/<instance name>, including coexisting instances and one relocated common data base. No expanded support for individually relocated folders. Owner supplied the actual generated standard global directory tree; no additional picker, hardcoded account/drive, registry edits or file moves. Source inspection established premature portable return in Mo2InstallLocator; upstream MO2 2.5.2 establishes portable.txt lock and explicit -i selection. Commit 1291da4 corrects both and reuses the existing INI path resolver. [CI #42](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/actions/runs/48204300275) GREEN 2/2, actual owner job 147964243160 confirms mixed layout, profile isolation, portable lock, real Direct/MO2 admission/composition and final distribution. [Artifact 16238200512](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/actions/runs/48204300275/artifacts/16238200512), ZIP SHA-256 57dfde1000cdeb917ac714ced60b3e16fff3b7612334023063eff5c4896f52c1. Owner reports live liftoff with the new global instance and build #42; exact later lifecycle acceptance remains pending. Pinned #42 source audit confirms Overwrite is resolved from the chosen INI, compared with live bridge paths, journaled, rechecked before launch/collection, and used by Mo2NativeOutputReset for projection and scoped cleanup. Analyze/Generate re-resolve the capture-bound instance and effective sources. CI #42 owner composition exercised recorded native output in the selected Overwrite plus strict F11 and restoration. The relocated common base regression verifies discovery/profile isolation, not an actual global-instance game launch through every stage. No additional code change or CI is needed on this evidence.

Final scope clarification removes obsolete manual external INI admission in discovery (VERIFY already refused it), retains discovered alternatives and gives stale-selection/create-instance recovery guidance. Tests now enforce the explicitly narrowed supported configuration locations rather than promise an unlaunchable manual INI; no change to effective-source path reading, native safety or independent restore. This follow-up is not in #42; verify in next authorized integrated batch rather than duplicate a full build solely for an inaccessible legacy manual path. CP2.31 main frozen; backport shared fixes after verified CP2.50 and owner authorization. Collection migration and CP2.51 remain paused.

## Objective and boundaries

Assess the owner's effective CP2.31 collection against CP2.5 and deliver an actionable per-owner migration list. Latest owner decision: prefer the latest applicable CP2.5-compatible upstream versions even where the original works; preserve custom behavior unless the owner explicitly agrees otherwise. Acquisition is not acceptance.

This is developer-side local compatibility research, not GCO optimization, automated migration or a product feature. Work only on `dev/cp25-compatibility`; CP2.31 main v1.2.8 and production/component repositories are frozen. No optimization generation, version bump, release, unrelated engineering or new CI workflow. Follow [AGENTS](AGENTS.md) and [architecture](docs/ARCHITECTURE.md).

Both game installations, both staging folders and Vortex application data are strictly read-only. No deployment, purge, profile changes, live-cache writes, profiler installation, modified game launch or save loading. Never write through hardlinks or use them as mutable compiler copies. Use independent copies in the external workspace; avoid unsafe reparse paths, verify relevant input identities and drift. Owner authorized local batch acquisition of updates only; no automatic installation or bulk upload. Keep credentials, private paths, source, resource data and diagnostics local. Reduce redundant safety administration while retaining essential checks.

Local roots and WolvenKit locations are already recorded privately: `giorgioherma/original_cet_source`, branch `gco/cp25-local-collection`, `local-assessment/owner-paths.json`, commit `543d1384e48f6de199a6edd6c44a9d48fd7768c5`. Do not request them again. Owner runs the local tools; agent inspects small supplied reports. No persistent self-hosted runner. Reuse existing Python/.NET, RTTI, SCC and stock research; no new parallel engines. Do not query Nexus for confirmed local-only owners or split/reorganize merged packages.

## 1. Execution plan

Status refers to bounded checkpoints, not whole-mod compatibility. PASS = stated checkpoint verified; PARTIAL = remaining coverage; FAILED = actual test failed; READY = prepared but not executed; OPEN = work outstanding; PAUSED = execution suspended by owner; NOT AUTHORIZED = outside current scope.

| Stage | Status | Checkpoint / deliverable |
|---|---|---|
| A — Effective inventory and ownership | PARTIAL | A1–A4 complete within scanned scope; finish unknown attribution and target identity gaps |
| U — Latest applicable releases | PARTIAL | Fixed acquisition queue complete; candidate listing complete; resolve applicable variants and custom packages |
| B — Resources and records | PARTIAL | B1–B3 archive feasibility/index/overlap complete within scope; resolve resource risks and TweakDB feasibility |
| C — Executable code and dependencies | PARTIAL | C1–C2 RTTI/native inventory and targeted preflight complete; evaluate chosen updates, providers and native ABI |
| D — Isolated REDscript compilation | PAUSED | D1 baseline PASS; D9 seven errors; D10 READY; D11 target-only provider context planned |
| E — Migration report | OPEN | Join all evidence and deliver per-owner actions, reasons and coverage |
| F — Optional runtime verification | NOT AUTHORIZED | Separate owner-approved disposable environment only |

Parked execution order (only after owner resumes and confirms target): D10 → D11 → remaining script/update batches and custom cases; independent B/C review and unresolved A/U work without blocking on optional gameplay. E consolidates the chosen migration set. Do not repeat completed checks unless relevant inputs changed.

## 2. Preserved resume checkpoint — D10

**Last actual compiler execution: D9 FAILED**, official SCC 0.5.32, 2,540 files, 268 contexts, 7 errors, 6 warnings, no compiled output; no harness failure. Six errors from old custom Remorse/DF integration and one duplicate Cyberware-EX UserConfig. All 62 requested D9 stock updates were present with no attributed diagnostics; DVCore 5.0.6 resolved the seven previous Shattered Chrome definition errors. This is not a successful combined compile.

**D10 READY:** `scc_remorse_trial.py` SHA256 `b60a2cc4fc53c3beee312103eaa4cb7286f32940bedf6184df20cab181f4f6e1`. Exact D9 manifest and stock Remorse receipt verified. 2,539 scripts; four prior rows removed, three stock-derived rows added; no path collisions. Both stock narcotic callback bodies byte-identical. Reuse D1 exact Resolver/compiler/base and D9 source evidence.

Owner-approved trial choices:
- Keep Dark Future 3.0 and DigitalVixenCore 5.0.6.
- Restore stock Remorse 1.2.2a (18603/152204), omit old custom Remorse integration. Apply the community-described correction: remove obsolete GetConsumableNeedsData global override, add false fallback in IsCivilianRMS, correct two YAML BaseStats namespace typos. Reconstructed patch, not verified community-distributed bytes. YAML is separate evidence, not SCC input. Core NPC/faction/Good Intentions and narcotic hooks structurally retained; DF3 retains the relevant narcotic tag. DF3 now controls smoking/alcohol Nerve modifiers; old Remorse-specific modifiers not preserved. Gameplay remains unverified.
- Keep MordeakTechnica unchanged, omit the old custom Cyberware-EX UserConfig. In Extended mode extra cardiovascular/nervous/hands slots each change 2→1, legs 1→3, OS 2→3 (additional perk-gated slot); CombinedAbilityMode remains false.

**Deferred CP2.5 action (do not run until owner resumes):** owner runs in the external workspace:
```powershell
py -3 -B .\scc_remorse_trial.py
```
Return `d10-scc-summary.json` and `compile.log` (or `audit.log` if blocked). Target: seven errors → zero, real compiled output, unchanged source/cache. Record actual warnings; do not assume earlier warnings persist. No D10 SCC result yet.

**D11:** establish actual RedFunctions per-build external-provider admission; D7/D9/D10 contain both game/2_31 and game/2_50 markers deliberately for comparison. Reproduce target-only provider context before final SCC acceptance. Inspect VMF competing replacement, unrelated-type comparisons and CyberwareModExt duplicate overload warnings (not established new regressions). Resolve only meaningful conflicts.

## 3. Stage checkpoints and remaining acceptance

### A — Effective inventory and ownership

- [x] A1 inventory (`99d6190`, tests `7f7a109`): source 23,727 game files, 800 staging folders, 795 with hardlink winners; target 7,740 game files, 28 staging owners, 26 with winners. Both hardlink_activator and stable scanned metadata.
- [x] A2 manifest reconciliation (`f04d7a0`, tests `4bcc43a`, identity-summary.json): all 13,908 source and 1,109 target hardlink files individually match manifest; zero unmatched hardlink files. Source 754 Nexus candidates / 656 pages, 39 local metadata candidates, two unmatched backups; 51,146,490,015 deployed owner bytes. Target backup matches only three owners. Backup metadata is not content equivalence.
- [x] A3 exact historical join (verified stock artifact 15967293212, enum-reviewed artifact 15988805465): 81 owner candidates matched prior manifests (45 active ledger, 15 historical, 21 absent ledger). Reuse exact content/dependency evidence only when equivalent; 673 Nexus-linked owners lacked recovered exact manifest match. Historical 544 active archives are not this collection.
- [x] A4 cached Nexus metadata (`f86b697`, tests `beaa484`, nexus-summary.json): 646/656 pages OK, ten HTTP 403, 754 exact owner tuples. 205 linked replacement, 525 none linked, 13 chain review, 11 HTTP 403; 29 linked patch-mention hints. No broad repeat needed.
- [ ] A5 resolve or explicitly bound 9,815 source / 6,631 target unattributed game files (not automatically vanilla), four source scan issues, custom/merged and unmanaged/GCO/framework ownership, incomplete target metadata and actual framework identities. Prefer deployment evidence, Windows volume/file identity and targeted hashes; handle identical candidates, edits, case/reparse/merged conflicts, shadowed/staged-only and unusual roots. Do not access live LevelDB or create a fresh Vortex backup; independent read-only copy only if necessary.

Acceptance: each effective mod file attributed or explicitly unresolved, stable local owner IDs and conflict coverage; staged-only not active; mixed package file kinds correctly represented; targeted synthetic ownership/invalid-path contracts retained. Original inputs unchanged. Archive internal resource precedence belongs to B.

### U — Latest applicable releases (owner-approved extension)

- [x] U1 latest plan: all 795 owners covered; 318 no newer active file, 207 unlinked newer review, 10 installed file unlisted, 183 linked, 12 linked + newer review, 41 custom/unidentified, 11 metadata review, 13 branch review.
- [x] U2 fixed queue COMPLETE: 614 exact mod/file candidates across 355 owners, 579 downloaded +35 verified local, 19,496,481,012 bytes, zero failed/pending. Reuse receipts/cache, do not reacquire. 70 owners without selected same-kind candidates remain a review gap. Exact queue SHA256 `e94717d00fea2da443b432e275c682c47175d2d332a1c6f8b6ca16bf00e33f00`.
- [x] U3 candidate listing: all 614 archives listed (449 ZIP, 165 tar-list-only), 14,348 members. Owner triage: 118 single linked clean full-core, 24 other single clean, 15 multiple/one clean, six multiple/several clean, 30 full-core flagged, 41 partial, 20 non-core/basename, 101 no path match. Path fit is not content or compatibility proof.
- [ ] U4 select latest applicable main/optional/branch/variant and dependencies for remaining owners, resolve FOMOD, partial/multi-root/duplicate/cross-owner/unmapped and old-version/translation alternatives. Verify content/type where required; listing omits engine/tools and r6/storages, tar listing lacks entry-type/content validation. Review local custom upstream components without splitting or overwriting them. Preserve rejected alternatives and reason. No additional downloads unless needed and within owner approval.

Acceptance: one deliberate candidate or explicit unresolved/retained disposition per active owner, exact version/file identity, applicability and dependency evidence. Never admit solely from Nexus link, date or clean paths.

### B — Vanilla resources and TweakDB

- [x] B1 actual WolvenKit CLI 9.1.0 / GUI 9.1.1 feasibility: CLI JSON exposes keys and sizes but not full index SHA/segments/dependencies; binary index v12 reader selected from upstream source.
- [x] B2/B3 local index + probe (`c9f6b93`, recovery `19ca5d4`, tests `9d3fa99`): 57/57 base archive sets each; all 1,311 source mod archives have key listings, 1,309 full indexes; AMM Props and Downtown Hair Saloon partial. Base union 554,177 keys: 363,132 equal stored signatures, 154,732 different (different stored SHA1 confirmed), 26,099 multiple, 9,507 added, 707 removed. Among 564 archive-bearing owners, 416 fully indexed unflagged, 146 fully indexed flagged, two partial. Do not rescan broadly or speculate on parser fixes. Stored signatures/size do not prove fully decompressed identity or vanilla provenance; actual archive precedence and CR2W imports remain bounded.
- [ ] B4 assess chosen archive updates and remaining flagged overlaps: prioritize removed keys, entity/appearance/mesh/garment/material, vehicle/population, world/sector, UI/environment. CyberScript Core Animation Archive references two removed base dependency keys with no indexed target/source-mod provider; check actual necessity and updated candidate. Partial AMM/Downtown retain uncertainty. Compare official change reference, establish baseline provenance, effective collisions where possible, distinguish new assets vs override vs conflict. Extract/hash only discriminating resource samples, not the corpus.
- [ ] B5 TweakDB feasibility: paired trustworthy record/property dumps or appropriate read-only parser; distinguish added/removed/type/default changes, inspect XL/YAML/REDmod patches and references (including corrected Remorse YAML). No new game instrumentation without approval. Bound missing baseline/reader/dynamic references rather than infer incompatibility.

Acceptance: reproducible tool/baseline identities, actual sampled resource/record comparison and owner overlap, unsupported formats and coverage explicit; synthetic added/removed/unchanged/changed/collision/unknown cases retained. If unavailable, bound lane and continue C/D.

### C — Executable code and dependencies

- [x] C1/C2 deployed RTTI scan (`5258c1f`, tests `faef14e`) and targeted contexts: 148 owned Lua packages/1,054 files; 130 owners no detected breaking delta, 18 review; 165 dynamic targets across 51 owners, missing-both and zero-recognition coverage gaps. GameSession (17 owners, six source variants) SetMetadata retains consumed first argument, adds Bool; likely survives, CET dispatch unproven. Hotscenes GetCrosshairData adds leading entEntityID; old conditional drone call likely needs adaptation. D3 Cannibalism compiler error corroborates signature delta.
- [x] C1 native identity: all 132 source and 187 target DLL/ASI parsed; 30 owned source binaries across 26 owners, 14 differing, 15 absent target, one exact. 14 absent owners (12 linked, RadioExt/cybercmd no linked in A4); RadioExt later identified candidate 4591/168536, bundled fmod.dll is not intrinsically missing. PE imports not ABI/runtime proof.
- [ ] C3 evaluate chosen effective Lua/native candidates against paired RTTI and target framework/SDK/provider versions. Reuse `cet_rtti_compatibility.py`, `audit_enum_context.py`, `audit_rtti_context.py` and `deployed_code.py`; inspect actual hook signatures, inheritance, enum numeric context, dynamic/missing references and arguments. Review native imports/exports, ABI, hook constraints and author evidence; never load unknown old binaries in target. Check optional provider dependencies, input/UI and changed gameplay hooks. Keep verified target framework winners.

Acceptance: per-file/owner actionable findings, removed/changed symbols and dependency vs migration reasons, explicit dynamic/native uncertainty; retain meaningful unchanged-overload, inheritance, enum, missing-provider and unknown tests. No arbitrary Lua execution.

### D — REDscript SCC

- [x] D1 target baseline PASS: official SCC 0.5.32, exact prior vanilla cache, run37 Resolver, 887 files including 14 external, 4.41 s, zero errors, real output. Preserve local D1 artifacts.
- [x] D2 composition preflight: 2,320 source and 887 target scripts, 17 overlapping owner pairs, no target baseline drift.
- [x] D3 original combined trial executed: 2,409 files, FAILED 56 errors across 14 source owners. D4–D6 diagnostic isolation completed; prior missing dependency fallout explained. D7 updated trial FAILED 14 errors; D8 DVCore input verified; D9 FAILED seven errors. These are completed experiments, not completed stage. Exact historical manifests and diagnostics retained at pinned evidence below.
- [ ] D10 execute trial from section 2; D11 prove target-only provider context.
- [ ] D12 resolve residual script/update scope: remaining applicable candidates, custom Neuralware/Chipware Expansion port requirement (stock 1.2.5 already tested; preserve original custom delta, port only with owner authorization), IVP legacy DF override behavioral merge review (compiled absence of error is not behavior proof), omitted Ripperdoc Service Charge and Humanity on Interaction (no linked replacement found). Reintroduce/replace omitted packages deliberately or record explicit exclusion. Preserve D3 original evidence.
- [ ] D13 compile final chosen effective stack with actual target providers and no duplicate variants. Attribute every error to owner/dependency or explicitly unresolved; isolate only necessary closures. Use official pinned SCC via existing `scc-headless`, `scc-proof`, `source-audit`; independent scratch copies of vanilla base and sources, no generated optimizer overlay. Preserve actual custom code unless explicitly superseded; no source repairs beyond approved trials. Verify outputs and input identities; detailed compiler log authoritative when summary errorCodeCounts is empty.

Acceptance: real baseline and combined SCC results with reproducible exact source/provider/compiler/base identities, no stale output or input mutation; failures and cascades attributed, omissions and unresolved cases visible. Compilation is not asset/native/gameplay acceptance. Retain tests for wrong compiler/base, missing providers, stale output, errors, source drift and successful combined stack.

### E — Actionable migration report

- [ ] Join A/U/B/C/D evidence by stable owner and actual effective content; every active owner accounted for, staged-only separately counted.
- [ ] Deliver local HTML/CSV/JSON with installed/chosen version, identity, per-domain evidence, reason/confidence, affected file/reference, dependency and update order, suggested action and missing proof. Distinguish KEEP (covered scope), UPDATE REQUIRED (verified mismatch/dependency), voluntary latest applicable update, INCOMPATIBLE (concrete failure in valid context, no assumed fix), REVIEW/UNKNOWN and NOT ACTIVE. Separate root failures from cascades and stock from GCO outputs.
- [ ] Verify deterministic repeat for unchanged inputs, stage invalidation on relevant changes, counts and bytes, no silent drops, no generated install ZIP or changes to inputs.

Acceptance: one actionable disposition per effective owner with traceable evidence and scope limits. No universal compatibility from absence of errors, compile success, metadata, or archive-only status.

### F — Optional runtime

Not authorized. Static evidence cannot establish all gameplay; disposable environment and controlled runtime checks require a separate owner decision. No modified game launch, installation or save transfer in this task.

## 4. Evidence and maintenance

- [Pinned full collection evidence through D10 preparation](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/blob/6dde751b1381eeabf48f9abf3ca4852e66ca1815/CURRENT-TASK.md) — exact source/adapter commits, report/archive hashes, prior experiments, warnings, acquisition receipts and acceptance detail. Refer only to relevant sections; its historical next actions are superseded by this plan.
- [Upstream changes / resource risk](docs/integration/CP25-RELEVANT-UPSTREAM-CHANGELOG.md#9-collection-migration-risk-reference-2026-12-08), [change-impact audit](docs/integration/CP25-CHANGE-IMPACT-AUDIT.md), [SCC proof](docs/integration/CP25-SCC-PROOF.md), [semantic evidence](docs/integration/CP25-SEMANTIC-NEXUS-PORTS.md). Prior stock ledgers and provenance: [8b3cfbe handoff](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/blob/8b3cfbe0bcafad2fb4f901424c272b946e3b2a7b/CURRENT-TASK.md). Optimization applicability remains separate.
- Latest integrated development package #37 GREEN 2/2; see [milestone recap](docs/MILESTONE-RECAP.md). No full collection runtime or SCC proof follows from that build.

At each meaningful checkpoint replace the affected status and next action in place. Keep only the current result, remaining work, acceptance and exact evidence reference. Git history retains superseded outcomes and detailed diagnostics; do not append a running diary or create another active plan. Mark milestones complete only at their actual acceptance boundary. No full A/B/C/D/E acceptance yet.
