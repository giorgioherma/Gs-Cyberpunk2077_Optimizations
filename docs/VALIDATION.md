# GCO validation evidence

[Published v1.2.8](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/releases/tag/v1.2.8) · [Exact build provenance](distribution/BUILD-PROVENANCE.md) · [Source changes](distribution/CHANGES-v1.2.8.md).

## Release checkpoints

| Checkpoint | Verified scope | Result |
|---|---|---|
| v1.2.7 CP2.31 [#1172](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/actions/runs/46629829608) | 524 REDscript source-state tests; official 0.5.31 SCC on 2,319-file test stack; 388 installation/CLI/package contracts; CET live-source replay, partial completion and repeat no-op; MO2 restore. | GREEN; [release record](distribution/RELEASE-v1.2.7.md) |
| v1.2.8 CP2.31 [#1184](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/actions/runs/48431158018) | Exact CET donor patch and managed compilation, 394 installation/CLI/package contracts, fixed G-GC and local-budget/native-read/CyberTrials contracts, affected REDscript synthetic-source contracts, packaged WPF, owner restore, actual combined report and standalone G-REDruntime SCC against vanilla. | GREEN 1/1; no full private collection replay |
| v1.2.8 CP2.50 [#47](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/actions/runs/48459593602) | Exact component input identity, owner lifecycle on inert fixture, actual Direct/MO2 admission with both supported RED4ext host versions, WPF controls and functional contracts, combined owner composition, final package/launcher checks. | GREEN 2/2; native-runtime evidence flags retained |
| Release promotion [#4](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/actions/runs/48465875105) | Exact branch/SHA/run/attempt, archive SHA-256, read-only path and manifest audit for both packages, public asset re-download hashes. | GREEN; 699 and 681 archive files, no rebuild |

The exact ZIPs and source are identified in the [release record](distribution/RELEASE-v1.2.8.md). Earlier failed runs remain part of the evidence: [#1183](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/actions/runs/48426911836) failed exact patch application, corrected by normalized patch bytes before strict application; [prior promotion #3](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/actions/runs/47981036018) failed public release creation with HTTP 403 after its archive checks, while #4 succeeded. These are resolved build/publication outcomes, not gameplay fixes.

## CP2.50 supporting evidence

- [Central source import](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/actions/runs/46825760437): 670 exact donor blobs.
- [Native corrected-profiler parity](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/actions/runs/47678459135) and [SDK build](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/actions/runs/47678831980): green bounded compiled dispatch/transaction and SDK contracts, including 10/10 CTest in SDK run.
- [Scoped combined replay](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/actions/runs/47679112096): 196 CET transforms, 31 REDscript edits, 114 emitted files, repeat no-op, official SCC 0.5.32 PASS within the supplied nine-owner scope. Not the entire personal collection.
- [Semantic CI](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/actions/runs/48324079403): source-aware CyberTrials and Dark Future contracts, other covered source states; exact scope in [semantic migration evidence](integration/CP25-SEMANTIC-NEXUS-PORTS.md).
- [Isolated SCC proof](integration/CP25-SCC-PROOF.md), [cross-component audit](integration/CP25-CHANGE-IMPACT-AUDIT.md), [milestones](MILESTONE-RECAP.md).

## Evidence boundaries

CI compilation, source contracts and artifact hashes are not proof of universal runtime compatibility or guaranteed performance. The owner reported successful optimized CP2.31 gameplay and a same-save idle comparison with approximately 38% higher average FPS; this is installation-specific and not a universal improvement claim. Two startup failure signatures remain recorded: unresolved access violation and a separate 120-second watchdog timeout during saturated background compilation. Full private issue-set replay, complete personal collection migration and CP2.51 assessment are not release evidence. CP2.50 snapshot admission and controller runtimeValidated=false remain as shipped.

## Existing CI entry points

- [CP2.31 full integration workflow](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/blob/3e6b68b71a2acb387e48f0da104c269703735d90/.github/workflows/build-windows.yml) and [REDscript checkpoint](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/blob/3e6b68b71a2acb387e48f0da104c269703735d90/.github/workflows/redscript-phase2-checkpoint.yml).
- [CP2.50 native](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/blob/f7b15c05e952ad77b405bb87b9ab3536d9908a04/.github/workflows/cp25-native.yml), [optimization](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/blob/f7b15c05e952ad77b405bb87b9ab3536d9908a04/.github/workflows/cp25-optimization.yml) and [integration](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/blob/f7b15c05e952ad77b405bb87b9ab3536d9908a04/.github/workflows/cp25-integration.yml); [routing and scope](integration/CP25-CENTRAL-DEVELOPMENT.md).
- [Exact published release verification](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/actions/runs/48465875105); [verifier source](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/blob/0d57af6b48c583d1336706c4112618bb4004e202/scripts/ci/verify-distribution-archive.py).

Checkpoint pushes select only the relevant lanes; source or documentation edits do not implicitly authorize builds. Use the actual workflow job result and exact commit, not a summary alone. Historical tests and build records remain in Git and Actions.
