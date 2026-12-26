# Current CP2.31 maintenance release assignment

## Owner-directed PresentMon malformed-frame recovery — IMPLEMENTED; CP2.31 #1192 GREEN; publication complete

Work remains isolated to `dev/cp231-backport`. The branch-local resolver now enforces the two-rejection maximum. The standalone CET owner correction is on its authorized development branch: [6f87fdd](https://github.com/giorgioherma/G-CET_Runtime_Profiler/commit/6f87fdd2a5288db3e4c3b646480c9906d6957058), validated by CET owner workflow [#2741](https://github.com/giorgioherma/G-CET_Runtime_Profiler/actions/runs/51882031838). GCO pins that exact source and its matching profiler/Resolver owner artifacts in `integrations/three-profiler-test/Cet-PackagePins.psd1`.

CP2.31 workflow [#1192 attempt 2](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/actions/runs/51884134473) completed GREEN from source `1ce3b9fddc2e9ca3f60b84e9d9fcf28db4a28019`. Its report path accounts for the malformed timing records while preserving the sealed capture; the exact package was archived and independently verified. Artifact 17887990987: `Gs-Cyberpunk2077_v2.31_Optimizer-v1.2.8-run1192-a2.zip`, SHA-256 `ccff7207cf87d984c4df5fbee8d9c2437807feff719743d3e7ea4b5745423825`, 92,932,967 bytes, 699 files.

Publication was subsequently owner-authorized and completed through release refresh #7. No installation or Nexus upload was performed.
# Current CP2.31 maintenance release assignment

## CP2.31 package minimization — PHASE 1 COMPLETE; PHASE 2 IMPLEMENTED; VALIDATION PENDING

Target is exclusively `dev/cp231-backport`. The current verified baseline is the exact run #1192 archive: 699 entries, 92,932,967 compressed bytes, 216,126,768 uncompressed bytes, and SHA-256 `ccff7207cf87d984c4df5fbee8d9c2437807feff719743d3e7ea4b5745423825`. It contains 221 non-English .NET satellite DLLs and seven production PDBs (1,704,940 bytes). The archive has 478 bundled runtime files and 112 third-party notice files. All license and notice files must remain.

The independent CP2.31 implementation in `integrations/three-profiler-test/Build-Test.ps1` now passes English-only satellite resource filtering to each managed publish; verifies/removes the 221 non-English satellite DLLs from the private copy of the official Windows Desktop runtime; stages the seven PDBs separately under `publish/debug-symbols`; and removes them from the production package. `.github/workflows/build-windows.yml` uploads production and debug artifacts separately through the existing workflow. It preserves self-contained portable runtime, multi-file layout, WPF/WinForms, dependency manifests, notices, component ownership and native instrumentation. No runtime trimming or native changes.

**Next:** run the existing full GCO workflow once from this branch to validate the minimized package through its existing integrated tests. Inspect both uploaded ZIPs for integrity, exact file counts, retained notices/runtime, zero production PDBs and zero non-English satellites; calculate actual before/after compressed and uncompressed savings. If runtime/component checks expose a regression, stop and correct it before claiming acceptance. The 248 fine-grain runtime candidates remain unresolved until dependency evidence proves a safe exclusion. Keep identical CET profiler core copies in their separate executable directories unless the workflow demonstrates existing shared loading support. After successful verification, record exact artifact IDs, hashes, sizes and bounded CI claims here.

## Owner-directed PresentMon malformed-frame recovery — IMPLEMENTED; CP2.31 #1192 GREEN; publication complete

Work remains isolated to `dev/cp231-backport`. The branch-local resolver now enforces the two-rejection maximum. The standalone CET owner correction is on its authorized development branch: [6f87fdd](https://github.com/giorgioherma/G-CET_Runtime_Profiler/commit/6f87fdd2a5288db3e4c3b646480c9906d6957058), validated by CET owner workflow [#2741](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/actions/runs/51882031838). GCO pins that exact source and its matching profiler/Resolver owner artifacts in `integrations/three-profiler-test/Cet-PackagePins.psd1`.

CP2.31 workflow [#1192 attempt 2](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/actions/runs/51884134473) completed GREEN from source `1ce3b9fddc2e9ca3f60b84e9d9fcf28db4a28019`. Its report path accounts for the malformed timing records while preserving the sealed capture; the exact package was archived and independently verified. Artifact 17887990987: `Gs-Cyberpunk2077_v2.31_Optimizer-v1.2.8-run1192-a2.zip`, SHA-256 `ccff7207cf87d984c4df5fbee8d9c2437807feff719743d3e7ea4b5745423825`, 92,932,967 bytes, 699 files.

Publication was subsequently owner-authorized and completed through release refresh #7. No installation or Nexus upload was performed.

## Owner-directed MO2 portable launch follow-up — 2026-12-20

Owner explicitly reopened this narrow maintenance scope after the 2.5 fix: backport only the portable MO2 startup argument correction to CP2.31. Do not edit frozen main, change package versions/pins, install into either game, or modify staging/Vortex data.

Source-level cause matches CP2.5: passing `-i` with no value makes official MO2 2.5.2 execute its instance-query path and return before opening the window. Added the shared launch-argument selector: portable returns no CLI arguments; global keeps `-i <instance name>`. Added both shapes to `Mo2ProfileSelectionTests.RunMixedLayouts`. Source commits: `b76b7d8` (selector), `a468aa4` (startup call), `f2401ff` (regression). CP2.31 full workflow [#1185](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/actions/runs/50636260277), attempt 2, produced the replacement artifact after the required GRSP owner-native build became available. GRSP native [#29](https://github.com/giorgioherma/GRSP-G-REDscript-Profiler/actions/runs/50640143343) succeeded and produced its native artifact. CP2.5 integration [#51](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/actions/runs/50632691397) produced the other replacement artifact.

The focused MO2 run #34 passed the selected-profile/launch argument contract step, including the portable-empty/global-explicit regression, then was cancelled during the overlapping build run before remaining native overlay and official MO2 smoke checks. [MO2 CI #34](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/actions/runs/50635963515). Therefore the new release artifacts have passed CI and archive-manifest verification, but no live MO2 launch or game test is claimed. Both game installations, staging folders, Vortex data and frozen main remain untouched.

## Initial CP2.31 v1.2.8 implementation and build — superseded by PresentMon refresh

A–K applicable findings from the [CP2.5 checklist](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/blob/30b5b4c27985979163a2f47fa4ee9d4b7bf7ea79/CURRENT-TASK.md) implemented in 8a1f715, 6651dcf, 31f409a. The exact owner adaptation initially failed patch application in #1183; 3e6b68b normalized patch bytes before strict Git check/apply. [#1184](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/actions/runs/48431158018) GREEN 1/1 confirms actual managed adaptation and compilation, 394 installation/CLI/package contracts, fixed G-GC, native-read overlap and local-budget recovery, CyberTrials, five affected REDscript synthetic-source contracts, MO2 ownership/restore, packaged runtime SCC against vanilla, WPF and combined report/identity checks. Full private collection source replay not run. No standalone source or native pin changes.

Initial package (superseded by #1192): [artifact 16349085345](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/actions/runs/48431158018/artifacts/16349085345), source `3e6b68b71a2acb387e48f0da104c269703735d90`, digest `9e16cf4526f0a78592612fa680b7cd7b2284535bfc9512ef05fdecc8140a9ff0`, 92,926,553 bytes, unexpired when checked. Controller DLL source build hash `31ad92da4ee00aad4eca491d52176db42b1844042e03046315bb9dfc2b3ef5a9` from successful CI log.

Owner reported successful optimized capture and accepted release despite unresolved startup access violation and separate watchdog timeout during saturated CPU recompilation. No claim of fixed crash or controlled stress-test stability.

## Publication — complete

Owner-authorized replacement of the v1.2.8 assets was completed through [release refresh #7](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/actions/runs/51890616315) against existing release ID 476138201. The v1.2.8 tag, title and tag target were retained. Previous assets were removed after the replacements were downloaded and their hashes verified.

- CP2.31: [run #1192 attempt 2 artifact](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/actions/runs/51884134473); release asset 944226990, 92,932,967 bytes, SHA-256 `ccff7207cf87d984c4df5fbee8d9c2437807feff719743d3e7ea4b5745423825`, 699 files.
- CP2.5: [run #59 artifact](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/actions/runs/51885436433); release asset 944227492, 93,014,619 bytes, SHA-256 `617651f70de1598a58c6fa485a5ef3c2a89eb0d9a74f58bbd714482f9c58e969`, 681 files.

Both archives passed exact digest and independent ZIP inventory/owner-manifest checks. No version bump or Nexus upload was performed. MO2 live smoke remains unverified.
