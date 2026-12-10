# Current CP2.31 maintenance release assignment

Owner decision 2026-12-10: accept the exact last green CP2.31 v1.2.8 maintenance build #1184 and publish in parallel with a separate CP2.50 v1.2.8 build. No rebuild or additional optimization work. Preserve target-specific pins, standalone owner repos, both installations/staging folders and frozen main source; no CP2.5 merge into CP2.31.

## Verified implementation and build

A–K applicable findings from the [CP2.5 checklist](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/blob/30b5b4c27985979163a2f47fa4ee9d4b7bf7ea79/CURRENT-TASK.md) implemented in 8a1f715, 6651dcf, 31f409a. The exact owner adaptation initially failed patch application in #1183; 3e6b68b normalized patch bytes before strict Git check/apply. [#1184](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/actions/runs/48431158018) GREEN 1/1 confirms actual managed adaptation and compilation, 394 installation/CLI/package contracts, fixed G-GC, native-read overlap and local-budget recovery, CyberTrials, five affected REDscript synthetic-source contracts, MO2 ownership/restore, packaged runtime SCC against vanilla, WPF and combined report/identity checks. Full private collection source replay not run. No standalone source or native pin changes.

Approved package: [artifact 16349085345](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/actions/runs/48431158018/artifacts/16349085345), source `3e6b68b71a2acb387e48f0da104c269703735d90`, digest `9e16cf4526f0a78592612fa680b7cd7b2284535bfc9512ef05fdecc8140a9ff0`, 92,926,553 bytes, unexpired when checked. Controller DLL source build hash `31ad92da4ee00aad4eca491d52176db42b1844042e03046315bb9dfc2b3ef5a9` from successful CI log.

Owner reported successful optimized capture and accepted release despite unresolved startup access violation and separate watchdog timeout during saturated CPU recompilation. No claim of fixed crash or controlled stress-test stability.

## Publication — complete

Published [v1.2.8](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/releases/tag/v1.2.8) via [promotion #4 GREEN](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/actions/runs/48465875105). Both exact archives passed independent manifest/path/hash review (CP2.31 699 files, CP2.50 681 files) and re-downloaded public asset SHA-256 matched the approved CI artifacts. Release assets 858508484 (CP2.31) and 858508488 (CP2.50); tag points to exact #1184 source, CP2.50 source separately identified in provenance. Prior v1.2.7 preserved. No rebuild or game/native changes. Release task complete.

The earlier #3 failed HTTP 403 after verifying #1182. The corrected owner-authorized #4 succeeded with the ordinary GitHub token. The underlying permission difference was not independently determined; no bypass used. Original CP2.31 main source remains frozen. No further release action or CI required.
