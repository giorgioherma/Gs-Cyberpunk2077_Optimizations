# Current CP2.31 maintenance release assignment

## Owner-authorized GRSP retention cap removal — native CI GREEN; CP2.31 packaging pending

Owner authorized CP2.31 packaging of GRSP native commit `ad6eba346058247223bcf2bb3bc66ea076398840`: remove only the 100000 spike and 50000 hot-path retention caps, preserve existing vectors, exports, dropped counters and genuine integrity gates. The archived 561-second capture had 74445 spike events, 50000 retained hot paths and 24445 dropped hot paths, consistent with the fixed cap. Native owner [#30](https://github.com/giorgioherma/GRSP-G-REDscript-Profiler/actions/runs/52199803402) passed both jobs; artifact 18012283036, archive SHA-256 `781e921991d122b6e867547797f580403f2641eea9c0753ba7ce2ebd3f126d1a`. GCO existing full checkpoint imports and validates the owner DLL and its provenance; package verification and fresh long live capture remain pending. No resolver gate relaxation, CP2.5 changes or release promotion.

## Owner-reported CP2.31 Resolver rejection — historical evidence

The exact `RESULTS(20261227-230104).zip` session `7c83f4ac816549a3a48b2e2b6070ee83` was checked against the Resolver admission order. Its F11 completion flag is `F11_STOP`, GRSP is exactly `COMPLETE`, frame quality is `GOOD`, shard merge is true, dropped spike rows are zero, and all 69 indexed CET/REDscript files match their recorded byte counts and SHA-256 values. The first failing condition is `GRSP_Summary.json: health.droppedHotPaths = 24445`, which rejects this archived session before live-source admission. This establishes the first blocker for this input only; it does not prove that removing the gate would pass or that a fresh capture would hit the same condition.

The `droppedHotPaths` integrity policy remains unchanged; the native retention caps are removed at source as recorded above. `AnalyzeCollected` now preserves the Resolver's actual refusal detail for the UI. The contract test records the observed admission behavior. CP2.31 run #1207 failed before the resolver tests because an overloaded `Main` method was selected as an invalid executable entry point; the helper was renamed and run #1208 (52192571303) completed successfully. The separate owner-directed Start/Restore/real-exit reset behavior remains to be implemented.

## Owner-authorized combined profiler report — VALIDATED on CP2.31 #1206

Target was exclusively `dev/cp231-backport`. The current GCO report reads CET and GRSP from their direct reporter outputs and PresentMon from its sealed raw capture; no Resolver handoff is part of report generation or readiness. The complete same-session report shape is now `gco.profiler.report.v2`.

Implemented on this branch:
- `3ef1e88f3fb7c740d1f9753a34f4f3ace176098c`: current-schema structural readiness check, stale v1 regeneration, and staged/rollback-safe replacement of only the derived `Reports` folder. Raw sealed capture and canonical owner reports stay outside the replacement.
- `22e9d6fc7641f7af235c05e07d644ee01a986f4d`: CONTINUE uses that same readiness check, so a stale same-session report cannot enable it.
- `428b14e908605a5eaaefd313fd4956e6c7b6ef40`: real-capture regression seeds a legacy v1 report with the former Resolver field and verifies new output, raw chronology and no Resolver handoff.
- `757ba037120ffabef1e0364d5621bbf8927544c8`: removed an obsolete test assertion that still expected a Resolver link after requiring that the report omit it.
- `81d99859288501602abc362e149c424b0c57c018`: WPF functional fixture now verifies v1 same-session data remains ineligible and complete v2 data enables CONTINUE.

CP2.31 full-integration run [#1206](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/actions/runs/52009213817) completed GREEN on source `08f49c8ef079da19e1f317695cb623275647cf6a`. The packaged-Core real-capture test passed against the sealed CET, GRSP and PresentMon fixture: 14,573 genuine PresentMon frames, 568,724 CET windows, 14,572 GRSP frames; it retained both isolated timing anomalies, verified raw chronology accounting, and confirmed the report has no Resolver handoff. The WPF gate passed for missing, HTML-only, wrong-session, corrupt, legacy v1 and current v2 report cases. Integrated CET/GRSP/Resolver contracts, profiler install/restore smoke, 396 installation/CLI/package contracts, packaged WPF (including de-DE), final package integrity and both artifact uploads passed.

Production artifact: `Gs-Cyberpunk2077_v2.31_Optimizer-v1.2.8-run1206-a1`, artifact 17935608281, 86,651,288 bytes, SHA-256 `f4db36e950a87508bb40eaf32465051c0e50293f590515d04c43cd2c3cce3788`. Separate debug-symbol artifact 17935014333 contains the seven PDBs, SHA-256 `2d1e5dd3728eeb6240455546c4ac721f0aa0c2cfa22cab5d157573589e82b640`. No release publication, Nexus upload, game installation, Vortex or staging changes were made. The private live-source CET replay was skipped; the report itself was validated against the real sealed public fixture through the packaged Core.

## Owner-directed PresentMon malformed-frame recovery — IMPLEMENTED; CP2.31 #1192 GREEN; publication complete

Work remains isolated to `dev/cp231-backport`. The branch-local resolver now enforces the two-rejection maximum. The standalone CET owner correction is on its authorized development branch: [6f87fdd](https://github.com/giorgioherma/G-CET_Runtime_Profiler/commit/6f87fdd2a5288db3e4c3b646480c9906d6957058), validated by CET owner workflow [#2741](https://github.com/giorgioherma/G-CET_Runtime_Profiler/actions/runs/51882031838). GCO pins that exact source and its matching profiler/Resolver owner artifacts in `integrations/three-profiler-test/Cet-PackagePins.psd1`.

CP2.31 workflow [#1192 attempt 2](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/actions/runs/51884134473) completed GREEN from source `1ce3b9fddc2e9ca3f60b84e9d9fcf28db4a28019`. Its report path accounts for the malformed timing records while preserving the sealed capture; the exact package was archived and independently verified. Artifact 17887990987: `Gs-Cyberpunk2077_v2.31_Optimizer-v1.2.8-run1192-a2.zip`, SHA-256 `ccff7207cf87d984c4df5fbee8d9c2437807feff719743d3e7ea4b5745423825`, 92,932,967 bytes, 699 files.

Publication was subsequently owner-authorized and completed through release refresh #7. No installation or Nexus upload was performed.
# Current CP2.31 maintenance release assignment

## CP2.31 package minimization — PHASES 1–5 COMPLETE; #1195 GREEN

Target is exclusively `dev/cp231-backport`. The exact #1192 baseline archive contains 699 entries, 92,932,967 compressed bytes, 216,126,768 uncompressed bytes, SHA-256 `ccff7207cf87d984c4df5fbee8d9c2437807feff719743d3e7ea4b5745423825`. It includes 221 non-English .NET satellite DLLs (17,843,792 bytes) and 7 production PDBs (1,704,940 bytes). The 112-file root third-party-notices tree, .NET runtime license/notice files, component notices, user instructions and bundled runtime are retained.

The CP2.31 implementation is independent of CP2.5. In `integrations/three-profiler-test/Build-Test.ps1`, every managed publish sets `SatelliteResourceLanguages=en`; the copied official Windows Desktop runtime is checked for exactly 221 non-English satellites and those are removed; the 7 PDBs are staged under `publish/debug-symbols` and removed from the production package. `.github/workflows/build-windows.yml` uploads production and symbols as separate artifacts using its existing workflow. It preserves self-contained portable multi-file layout, WPF/WinForms, dependency manifests, notices, component ownership and native instrumentation. No trimming or native changes.

Run #1193 passed assembly, component/runtime/package checks and uploaded a valid production ZIP (artifact 17898563642), but the separate PDB upload failed because the symbol staging path was one directory too high. The path was corrected and the existing workflow rerun. Run [#1194](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/actions/runs/51914582529) completed GREEN; both production and debug artifacts were downloaded and verified.

The final run [#1195](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/actions/runs/51916091446), source `e4b1a5759517c96c99ab3c6f2cf17f2eb58dac4a`, completed GREEN. Package assembly, component/runtime/package admission, standalone runtime compilation, integrated CET/GRSP launch and install/restore smoke, English hosted Windows checks, the de-DE packaged WPF startup check, and both artifact uploads passed. The CET live-source replay was skipped because its private fixture was not requested for this package check.

The downloaded and independently ZIP-tested production artifact is [run1195 package](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/actions/runs/51916091446/artifacts/17899329353), `Gs-Cyberpunk2077_v2.31_Optimizer-v1.2.8-run1195-a1`: 471 entries, 196,577,672 uncompressed bytes, 86,092,036 compressed bytes, SHA-256 `6295bb28884aa4d584bb4ec7f7b66325b0d76c47d4c31d638c80cbd59987e1cb`. It has 0 PDBs, 0 satellite resource DLLs, the guide, runtime license/notices and all 112 notice files. Compared with #1192: 228 fewer entries (32.62%), 19,549,096 fewer uncompressed bytes (9.05%) and 6,840,931 fewer compressed bytes (7.36%). The extracted reduction is the 221 satellites and 7 PDBs, plus a 364-byte component-manifest change for the new build identity and removed PDB records.

The separate [run1195 debug-symbol artifact](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/actions/runs/51916091446/artifacts/17899808124), `CP231-debug-symbols-run1195-a1`, contains exactly the same seven PDB paths, 1,704,940 uncompressed bytes, 651,928 compressed bytes, SHA-256 `27837bae472e3e2e3d07c169d13f7984fbd4e01e202fac6d330498b3fc603224`. Both downloaded ZIPs passed integrity checks.

Phase 3: the remaining 248 framework/runtime files have no demonstrated safe exclusion. GCO explicitly uses WPF and Windows Forms, SharpVectors, System.Management, JSON reporting and XML-backed WPF/SVG paths. The framework manifest includes Windows Desktop design assemblies and WPF native assets. Keep the official runtime intact; no trimming or framework edits.
Phase 4: a byte-hash scan found only the two identical `G.CETProfiler.Core.dll` copies (SHA-256 `9c58ad2888ff041b779d366a3dfa725202ecf4d82f8f94cf8bd78e4bf0a021ca`). CET profiler and CET resolver each load it from their own executable/dependency directory; the resolver `.deps.json` resolves its local copy. Keep both. PresentMon remains in the payload manifest as a profiling dependency.

Bounded validation: hosted Windows English and de-DE WPF startup passed using the bundled runtime; multilevel runtime lookup is disabled during the packaged runtime checks. Direct/MO2 integration and package/component contracts passed. The workflow does not claim live game, live Vortex or user-installed MO2 validation. CP2.31 phases 1–5 are complete. No further runtime/component files are removed without dependency evidence.

The minimized package was published by release refresh [#9](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/actions/runs/51932041360): release asset `945722274`, `Gs-Cyberpunk2077_v2.31_Optimizer-v1.2.8-run1195-a1.zip`, 86,092,036 bytes, SHA-256 `6295bb28884aa4d584bb4ec7f7b66325b0d76c47d4c31d638c80cbd59987e1cb`. The prior #1192 asset was removed after the exact CI artifact was re-downloaded and hash-checked. The tag and version remain v1.2.8.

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

