# G's Cyberpunk 2077 Optimization v1.2.7

First public release. The portable ZIP is the exact successful [GCO full milestone build #1172](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/actions/runs/46629829608) from main, with no rebuild or repackaging.

## Included

- Combined CET and REDscript profiling, optional PresentMon frame-time data, analysis and generation of game-relative optimization overlays.
- Direct and MO2 installation workflows with profiler restoration and preservation of gameplay-created files.
- Source-aware generic and approved semantic optimizations, shared native runtime and G-REDruntime support.
- Original instructions PDF and bundled third-party notices.

## Verified build

- Source: [824a42eb62a5a963f8bec1f3bc040cf554b3d8ea](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/tree/824a42eb62a5a963f8bec1f3bc040cf554b3d8ea)
- CI artifact: [15481520080](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/actions/runs/46629829608/artifacts/15481520080)
- ZIP: `Gs-Cyberpunk2077_Optimizer-v1.2.7-run1172-a1.zip`
- SHA-256: `49226f8af074cb3b7daef8e151b119079364d8aa2d65ccc2eb21ae852fe2aafb`
- 524 REDscript source-state tests; SCC 0.5.31 compilation on the 2,319-file test stack; 388 installation/CLI/package contracts.
- CET live-source replay produced 399 game-relative entries, then passed partial-source completion and zero-change repeated generation. MO2 physical and virtual restoration tests passed.

## Technical review

- [Machine-readable exact release provenance](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/blob/main/docs/distribution/release-v1.2.7.json)
- [CET owner source](https://github.com/giorgioherma/G-CET_Runtime_Profiler/tree/b1fd08a55bedb9114ea9a8e11428ae1e95ec3fc3)
- [GRSP owner-native source](https://github.com/giorgioherma/GRSP-G-REDscript-Profiler/tree/4df3d5847795ab42b5e6d01b1fc3bbade2000976)
- [G-Engine native source](https://github.com/giorgioherma/G-CET_Runtime_Profiler/tree/8720c5234a4e347ac237a2684bffba7b7a093cbe)
- [G-REDruntime framework source](https://github.com/giorgioherma/G-REDruntime_Framework/tree/e6f91ebdfda6970e293706fef56daf12300442d8)

Follow the supplied guide. Keep optimization overlays separate from original mods and disable an overlay if compilation or gameplay fails. Compatibility and performance vary with the installed mod stack; CI and the available gameplay evidence do not establish universal compatibility or independent malware certification. External scanning and inherited third-party rights remain separate matters, as recorded in the distribution documentation.
