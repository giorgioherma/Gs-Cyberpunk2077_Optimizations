# Build provenance and distribution

[Download GCO v1.2.8](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/releases/tag/v1.2.8) · [What changed since v1.2.7](CHANGES-v1.2.8.md) · [Validation](../VALIDATION.md)

## Published packages

Both v1.2.8 ZIPs are the original CI artifacts; no repack or rebuild. GitHub release v1.2.8 points to the exact CP2.31 source. CP2.50 has its own source commit and independently verified artifact. The documentation on main is not the binary-build source.

| Version / target | Source and CI | Archive identity |
|---|---|---|
| v1.2.7 / CP2.31 | [824a42e](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/tree/824a42eb62a5a963f8bec1f3bc040cf554b3d8ea), [#1172](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/actions/runs/46629829608) | [Release record](RELEASE-v1.2.7.md) · [JSON](release-v1.2.7.json) · asset 817140105; SHA-256 `49226f8af074cb3b7daef8e151b119079364d8aa2d65ccc2eb21ae852fe2aafb` |
| v1.2.8 / CP2.31 | [1ce3b9f](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/tree/1ce3b9fddc2e9ca3f60b84e9d9fcf28db4a28019), [#1192 attempt 2](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/actions/runs/51884134473) | [ZIP](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/releases/download/v1.2.8/Gs-Cyberpunk2077_v2.31_Optimizer-v1.2.8-run1192-a2.zip) · [JSON](release-v1.2.8.json) · asset 944226990; SHA-256 `ccff7207cf87d984c4df5fbee8d9c2437807feff719743d3e7ea4b5745423825` · 92,932,967 bytes · 699 files |
| v1.2.8 / CP2.5 | [1140d28](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/tree/1140d289363e92f1290c64753c6783e167939925), [#59](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/actions/runs/51885436433) | [ZIP](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/releases/download/v1.2.8/Gs-Cyberpunk2077_v2.5_Optimizer-v1.2.8-run59-a1.zip) · [JSON](release-v1.2.8-cp25.json) · asset 944227492; SHA-256 `617651f70de1598a58c6fa485a5ef3c2a89eb0d9a74f58bbd714482f9c58e969` · 93,014,619 bytes · 681 files |

The exact source-to-artifact mapping, producer pins, native DLL digests and release asset metadata are recorded in the JSON files above. The PDF guide has the same SHA-256 in all three records: `63775ef117ff58a251a208844caf94374c2da01906ca7c7fe73ddfd2c65409f7`.

## Source-to-binary chain — v1.2.8

| Component | CP2.31 | CP2.50 |
|---|---|---|
| App, native launcher, managed REDscript Resolver, MO2 bridge | [3e6b68b](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/tree/3e6b68b71a2acb387e48f0da104c269703735d90) · [build](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/blob/3e6b68b71a2acb387e48f0da104c269703735d90/.github/workflows/build-windows.yml) | [f7b15c0](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/tree/f7b15c05e952ad77b405bb87b9ab3536d9908a04) · [build](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/blob/f7b15c05e952ad77b405bb87b9ab3536d9908a04/.github/workflows/cp25-integration.yml) |
| CET manager, Resolver and Lua runtime | [007e071](https://github.com/giorgioherma/G-CET_Runtime_Profiler/tree/007e07109af416a43f5aa88a8ad8bb1be6734eb9) · [#2740](https://github.com/giorgioherma/G-CET_Runtime_Profiler/actions/runs/47906820051); exact [GCO managed adaptation](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/blob/3e6b68b71a2acb387e48f0da104c269703735d90/integrations/three-profiler-test/Cet-CP231-Maintenance.patch) compiled from donor | [central CET source](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/tree/f7b15c05e952ad77b405bb87b9ab3536d9908a04/components/cet), managed build #47 |
| CET native profiler | [ee6355c](https://github.com/giorgioherma/G-CET_Runtime_Profiler/tree/ee6355c452e6cc479cb034ac22301cf06ed5f4b3) · [#114](https://github.com/giorgioherma/G-CET_Runtime_Profiler/actions/runs/47712460766), CET 1.37.1 | [03cb4e7](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/tree/03cb4e71c5c2ff0d6683bfd6fbccf13f806a9e2f/components/cet/native-profiler-build/v2.11.0) · [native CI](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/actions/runs/47342589062), CET 1.38.1 |
| G-Engine | [12b482d](https://github.com/giorgioherma/G-CET_Runtime_Profiler/tree/12b482d24d3ef1b3797837fbaebf0cd74c0ff7f2) · [#133](https://github.com/giorgioherma/G-CET_Runtime_Profiler/actions/runs/47895526802) | [ff5cd2a](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/tree/ff5cd2a37f551b52381bddf4a7d4c145aeccdf2a/components/cet/native-static-locations) · [SDK CI](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/actions/runs/47678831980) |
| GRSP manager and native instrumentation | [manager release v1.0.0](https://github.com/giorgioherma/GRSP-G-REDscript-Profiler/tree/c6871e21d3d3ece8e36d3ea47d45e18d0d7acead); [native 4df3d58](https://github.com/giorgioherma/GRSP-G-REDscript-Profiler/tree/4df3d5847795ab42b5e6d01b1fc3bbade2000976) · [#26](https://github.com/giorgioherma/GRSP-G-REDscript-Profiler/actions/runs/43870345597) | [central manager](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/tree/f7b15c05e952ad77b405bb87b9ab3536d9908a04/components/grsp/manager) · [native b426611](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/tree/b426611088b49ce00364c2a429d82f2e3fcc7f05/components/grsp) · [native CI](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/actions/runs/47273132382) |
| G-Controller | [3e6b68b](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/tree/3e6b68b71a2acb387e48f0da104c269703735d90/components/controller), compiled in #1192 attempt 2; SDK f9ad533… | [d56579a](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/tree/d56579af332b0c39cc2c872598720880b0f62741/components/controller) · [CI](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/actions/runs/47473764459); SDK 0f5eba42… |
| G-REDruntime | [e6f91eb](https://github.com/giorgioherma/G-REDruntime_Framework/tree/e6f91ebdfda6970e293706fef56daf12300442d8) · [#17](https://github.com/giorgioherma/G-REDruntime_Framework/actions/runs/45539094611) | [central framework](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/tree/f7b15c05e952ad77b405bb87b9ab3536d9908a04/components/redruntime); [scoped compilation proof](../integration/CP25-SCC-PROOF.md) |
| PresentMon | [Official v2.6.0](https://github.com/GameTechDev/PresentMon/releases/tag/v2.6.0), same SHA-256 in all release records | Same exact executable digest |
| .NET runtime | Official Core/Desktop 10.0.16, one private runtime | Official Core/Desktop 10.0.16, one private runtime |

[CP2.31 packaging](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/blob/3e6b68b71a2acb387e48f0da104c269703735d90/integrations/three-profiler-test/Build-Test.ps1) · [CP2.31 pins](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/blob/3e6b68b71a2acb387e48f0da104c269703735d90/integrations/three-profiler-test/Cet-PackagePins.psd1) · [CP2.50 packaging](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/blob/f7b15c05e952ad77b405bb87b9ab3536d9908a04/integrations/three-profiler-test/Cp25-Package.ps1) · [CP2.50 pins](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/blob/f7b15c05e952ad77b405bb87b9ab3536d9908a04/integrations/three-profiler-test/Cet-PackagePins.psd1). CP2.50 donor revisions and per-file import provenance are recorded in [central development](../integration/CP25-CENTRAL-DEVELOPMENT.md). No fallback to a different game's DLL.

## Artifact verification

[Release refresh #7 GREEN](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/actions/runs/51890616315) used [exact release workflow source](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/blob/0d57af6b48c583d1336706c4112618bb4004e202/.github/workflows/release-verified-artifact.yml) and [read-only archive verifier](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/blob/0d57af6b48c583d1336706c4112618bb4004e202/scripts/ci/verify-distribution-archive.py). It verified build status/branch/SHA/attempt, artifact identity and SHA-256, safe nonduplicate ZIP paths, guide, payload and component manifests, target-specific producer provenance, one bundled CLR, and actual launcher paths. CP2.50 used its central manifest schema and checked that game/compiler/private fixture files were absent. The refreshed assets (944226990 and 944227492) were re-downloaded and matched their original CI ZIPs by SHA-256. The v1.2.8 tag target remains `3e6b68b71a2acb387e48f0da104c269703735d90`; the refreshed CP2.31 and CP2.5 assets were built from their target branch sources `1ce3b9fddc2e9ca3f60b84e9d9fcf28db4a28019` and `1140d289363e92f1290c64753c6783e167939925`, respectively.

| Archive | Files | PE-format files | Result |
|---|---:|---:|---|
| CP2.31 | 699 | 500 | PASS |
| CP2.50 | 681 | 500 | PASS |

PE-format files include ordinary managed DLLs and the bundled Microsoft runtime; this is not a count of custom native executables. The archive inspection did not execute the product. The packaged BUILD-INFO.json, components/manifest.json and components/COMPONENT-PROVENANCE.json establish the exact source and payload identities. CP2.50 keeps its conservative native validation fields. See [runtime behavior and evidence limits](RUNTIME-SECURITY.md).

On Windows, compare the actual downloaded file with the exact digest above:

```powershell
Get-FileHash -Algorithm SHA256 -LiteralPath 'Gs-Cyberpunk2077_v2.31_Optimizer-v1.2.8-run1192-a2.zip'
Get-FileHash -Algorithm SHA256 -LiteralPath 'Gs-Cyberpunk2077_v2.5_Optimizer-v1.2.8-run59-a1.zip'
```

## Earlier build history

- [Published v1.2.7](RELEASE-v1.2.7.md) and [exact v1.2.7 provenance](release-v1.2.7.json).
- [Original detailed build provenance, archive audit #1, source and binary inventory, notice-only repack and dependency history](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/blob/6384556e14e3a0c13400197671c14b7ecadaf4c2/docs/distribution/BUILD-PROVENANCE.md). These immutable earlier records remain available; their #1165 / #1172 / #1182 references do not identify either current archive.
- [Collected third-party notices and licensing](LICENSING.md) · [runtime security](RUNTIME-SECURITY.md). Source/CI/archive verification is not independent malware, runtime safety or redistribution certification.
