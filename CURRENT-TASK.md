# Current CP2.31 maintenance release assignment

## Owner-directed PresentMon malformed-frame recovery — IMPLEMENTED; full CP2.31 validation RUNNING

Work remains isolated to `dev/cp231-backport`. The branch-local resolver now enforces the two-rejection maximum. The standalone CET owner correction is on its authorized development branch: [6f87fdd](https://github.com/giorgioherma/G-CET_Runtime_Profiler/commit/6f87fdd2a5288db3e4c3b646480c9906d6957058), validated by CET owner workflow [#2741](https://github.com/giorgioherma/G-CET_Runtime_Profiler/actions/runs/51882031838). GCO pins that exact source and its matching profiler/Resolver owner artifacts in `integrations/three-profiler-test/Cet-PackagePins.psd1`.

CP2.31 workflow #1188 found the source-owned CET verifier still demanded the original source row count after recovery. #1189 exposed that the disposable package patch guard still hard-coded the old CET donor. The guard now loads the exact verified pin. #1190/#1191 exposed a malformed duplicate tail in the adaptation script; the duplicate tail has been removed. Latest full integration [#1192](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/actions/runs/51884134473) is running from checkpoint commit `1ce3b9fddc2e9ca3f60b84e9d9fcf28db4a28019`; exact CET pin selection, GRSP native import and preceding contract checks have passed. Final package/report verification and artifact upload are not yet established.

**Next:** monitor #1192 through completion, inspect its report and downloadable artifact, then update this record with exact artifact metadata. No release or installation change is authorized.

## Owner-directed MO2 portable launch follow-up — 2026-12-20

Owner explicitly reopened this narrow maintenance scope after the 2.5 fix: backport only the portable MO2 startup argument correction to CP2.31. Do not edit frozen main, change package versions/pins, install into either game, or modify staging/Vortex data.

Source-level cause matches CP2.5: passing `-i` with no value makes official MO2 2.5.2 execute its instance-query path and return before opening the window. Added the shared launch-argument selector: portable returns no CLI arguments; global keeps `-i <instance name>`. Added both shapes to `Mo2ProfileSelectionTests.RunMixedLayouts`. Source commits: `b76b7d8` (selector), `a468aa4` (startup call), `f2401ff` (regression). CP2.31 full workflow [#1185](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/actions/runs/50636260277), attempt 2, produced the replacement artifact after the required GRSP owner-native build became available. GRSP native [#29](https://github.com/giorgioherma/GRSP-G-REDscript-Profiler/actions/runs/50640143343) succeeded and produced its native artifact. CP2.5 integration [#51](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/actions/runs/50632691397) produced the other replacement artifact.

The focused MO2 run #34 passed the selected-profile/launch argument contract step, including the portable-empty/global-explicit regression, then was cancelled during the overlapping build run before remaining native overlay and official MO2 smoke checks. [MO2 CI #34](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/actions/runs/50635963515). Therefore the new release artifacts have passed CI and archive-manifest verification, but no live MO2 launch or game test is claimed. Both game installations, staging folders, Vortex data and frozen main remain untouched.

## Verified CP2.31 v1.2.8 implementation and build

A–K applicable findings from the [CP2.5 checklist](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/blob/30b5b4c27985979163a2f47fa4ee9d4b7bf7ea79/CURRENT-TASK.md) implemented in 8a1f715, 6651dcf, 31f409a. The exact owner adaptation initially failed patch application in #1183; 3e6b68b normalized patch bytes before strict Git check/apply. [#1184](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/actions/runs/48431158018) GREEN 1/1 confirms actual managed adaptation and compilation, 394 installation/CLI/package contracts, fixed G-GC, native-read overlap and local-budget recovery, CyberTrials, five affected REDscript synthetic-source contracts, MO2 ownership/restore, packaged runtime SCC against vanilla, WPF and combined report/identity checks. Full private collection source replay not run. No standalone source or native pin changes.

Approved package: [artifact 16349085345](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/actions/runs/48431158018/artifacts/16349085345), source `3e6b68b71a2acb387e48f0da104c269703735d90`, digest `9e16cf4526f0a78592612fa680b7cd7b2284535bfc9512ef05fdecc8140a9ff0`, 92,926,553 bytes, unexpired when checked. Controller DLL source build hash `31ad92da4ee00aad4eca491d52176db42b1844042e03046315bb9dfc2b3ef5a9` from successful CI log.

Owner reported successful optimized capture and accepted release despite unresolved startup access violation and separate watchdog timeout during saturated CPU recompilation. No claim of fixed crash or controlled stress-test stability.

## Publication — complete

Owner requested replacing the two files while retaining the existing release version. Release refresh [#6](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/actions/runs/50647769397) succeeded against the existing release ID 476138201. The v1.2.8 tag, title, notes and source target were retained. The old CP2.31 and CP2.5 assets were removed after the replacement downloads and hashes were verified.

- CP2.31: [run #1185 attempt 2 artifact](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/actions/runs/50636260277); release asset 911423081, 92,928,774 bytes, SHA-256 `c9eecc899f871d1406112c111d82db91a161548a61b1911267b252bed3514fa3`, 699 files.
- CP2.5: [run #51 artifact](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/actions/runs/50632691397); release asset 911423570, 93,009,702 bytes, SHA-256 `716b2f628549817bc9a41d3f88d086a6e240c71ce0dac4eb868529f593e5438c`, 681 files.

Both archives passed exact digest and independent ZIP inventory/owner-manifest checks. No version bump or Nexus upload was performed. MO2 live smoke remains unverified.
