# Licensing and redistribution review — GCO v1.2.7 / #1165

**Current release:** See [v1.2.7 release build and exact #1172 identity](RELEASE-v1.2.7.md) and [release provenance](release-v1.2.7.json). References to #1165 and older repacks below are historical evidence, not the current release archive. Independent security and rights limitations still apply.

Scope: [exact reviewed archive and build chain](BUILD-PROVENANCE.md), SHA-256 `7ad01e0b12acfc6b8626cc74e922e3446c36f506273714ba20a4495de3c1f9de`. This is a technical license inventory, not legal clearance. Existing archive bytes have not changed. The read-only audit found six identifiable notice files; it did not inspect every embedded resource, transitive dependency license or private permission.

## Verified upstream license evidence

| Component | Evidence and obligations | Archive status |
| --- | --- | --- |
| Modified CET profiler (CET 1.37.1 base) | [Exact upstream MIT license](notices/CET-LICENSE.txt), [upstream third-party notices](notices/CET-ThirdParty_LICENSES.txt). [Owner builder](https://github.com/giorgioherma/G-CET_Runtime_Profiler/blob/ed79408c3e79335a379b2078416b4f244961a3a5/native-profiler-build/v2.11.0/Build-Profiler.ps1) clones official CET at 61bd6214f0f5f8748589c9e476538614a13908c0 and modifies CET and OpenResty LuaJIT before compilation. MIT permits modifications and redistribution with required copyright and permission notice. | Dedicated notices not identifiable in #1165 inventory; supply applicable full notices with distribution, verify embedded resources and linked dependencies. |
| G-Engine native runtime | [Exact CMake build](https://github.com/giorgioherma/G-CET_Runtime_Profiler/blob/8720c5234a4e347ac237a2684bffba7b7a093cbe/native-static-locations/CMakeLists.txt) fetches RED4ext.SDK at f9ad5334362a8a0815baf58f47615697485feb52 and links SDK. [MIT license](notices/RED4ext-SDK-LICENSE.md), [SDK third-party notices](notices/RED4ext-SDK-THIRD_PARTY_LICENSES.md). | Applicable SDK notices need distribution coverage; not a claim that every optional SDK dependency is linked. |
| GRSP native | [Exact Cargo manifest](https://github.com/giorgioherma/GRSP-G-REDscript-Profiler/blob/4df3d5847795ab42b5e6d01b1fc3bbade2000976/Cargo.toml) uses red4ext-rs c44146c, parking_lot 0.12 and static_assertions 1. [red4ext-rs MIT](notices/red4ext-rs-LICENSE.txt). [Owner attribution](https://github.com/giorgioherma/GRSP-G-REDscript-Profiler/blob/4df3d5847795ab42b5e6d01b1fc3bbade2000976/THIRD_PARTY_NOTICE.txt) also credits redscript-dap. | Owner attribution is present but is not a full copy of MIT terms. Resolve actual Cargo.lock from #26 and verify all relevant transitive licenses and any adapted redscript-dap code. |
| SharpVectors.Wpf 1.8.6 | [Exact app project](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/blob/4a087c5876244d58af2a7755920bc745405928cc/src/GTotalOptimizer.App/GTotalOptimizer.App.csproj), [BSD 3-Clause upstream tag](notices/SharpVectors-LICENSE.txt). Binary redistribution requires copyright, conditions and disclaimer in accompanying material. | Dedicated notice not identifiable in audit. Include complete applicable notice. |
| PresentMon 2.6.0 | [Upstream MIT license](https://github.com/GameTechDev/PresentMon/blob/v2.6.0/LICENSE.txt). | Dedicated license present by inventory; official executable pinned and verified. |
| Microsoft runtime and NuGet dependencies | [Assembly script](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/blob/4a087c5876244d58af2a7755920bc745405928cc/integrations/three-profiler-test/Build-Test.ps1) copies .NET notices. App declares System.Management 10.0.0 and SharpVectors.Wpf 1.8.6. | Runtime LICENSE/ThirdPartyNotices present by inventory. Verify exact restored NuGet graph and independent notice obligations; do not assume runtime notice covers every package. |
| Rajdhani and Oxanium | [Packaged font source and OFL notices](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/tree/4a087c5876244d58af2a7755920bc745405928cc/assets/ui/fonts). | Both OFL notices present by inventory. |

[Full supplemental upstream notice copies and source identity](notices/README.md). These are review-side evidence and can accompany a distribution; the existing ZIP has not retroactively acquired these files. If the owner repackages the ZIP, audit and record the actual new archive digest before associating the old build evidence with it.

## Special source and dependency checks

- **CET transitive dependencies:** the pinned [xmake manifest](https://github.com/maximegmd/CyberEngineTweaks/blob/61bd6214f0f5f8748589c9e476538614a13908c0/xmake.lua) declares spdlog, nlohmann_json, hopscotch-map, MinHook, mem, tiltedcore, SQLite, Xbyak, stb, sol2, OpenResty LuaJIT and ImGui (FreeType enabled). Upstream notice collection is the starting point, not conclusive coverage for the historical xmake package graph and patched LuaJIT. Retrieve exact dependency metadata and confirm applicable licenses for the actual linked and bundled subset.
- **0-Engine:** Owner clarification (2026-12-01): 0-Engine remains a separately installed mandatory dependency; the packaged fixed-init, Scheduler, Health and ActionRouter materials and GCO additions are original author implementations, not redistributed 0-Engine upstream source, according to the owner. The owner also confirms ownership of the other original project code and assets. This records the author's declaration, not independent source-origin verification; existing third-party library licensing obligations remain applicable.
- **Original GCO, CET Resolver, GRSP and G-REDruntime code/art:** owner confirms original authorship; preserve applicable upstream and font notices.
- **User mod sources and generated overlays:** generated changes are for the user's installed collection. Do not publish other authors' source or complete generated passes for redistribution without permission. Audit any historical public source fixtures separately.
- **MO2 and game files:** GCO ships its own bridge, not the MO2 application or upstream game-support plugin. Installed game/framework dependencies and CI-only SCC/game fixtures have separate rights. Do not distribute proprietary vanilla data.

## Outstanding owner actions

- [ ] Verify actual distribution ZIP identity (or separately audit a repack) and distribute the required complete notices, including supplemental notices above where applicable.
- [ ] Complete actual transitive dependency inventory (CET/xmake, RED4ext SDK, GRSP Cargo.lock, NuGet) and verify applicable terms.
- [x] Record owner confirmation of original implementation and asset ownership (including packaged 0-Engine integration materials).
- [ ] Resolve remaining inherited third-party licensing and any separate source/fixture rights.
- [ ] Approve final credits and distribution terms.

No item above implies that a license breach has already been established. Do not mark the overall licensing gate complete until these checks are resolved.

## Owner-requested notice packaging

The notice-only repack workflow stages the existing exact #1165 archive and adds seven files (six upstream notices plus index) under `THIRD-PARTY-NOTICES/` inside the portable app folder. It compares all original file hashes and the actual downloaded repack artifact before accepting it. Existing notices remain at their original locations. Future portable packaging copies and hash-verifies the same files at build time; generated game overlays remain unchanged. The new archive has a separate digest; check the successful workflow before distribution. This does not resolve other pending rights or transitive license checks.


### Verified notice-only repack — GREEN

Historical workflow run 46541855288 completed successfully, repack source `5d4da2437f7a365c13fc8c89c7c27603e17b2b50`. historical notice-only artifact, artifact 15437241448, 91,138,263 bytes, SHA-256 `dbc8cc974b86b978ea2182dd001ef4b27607786912f77b67d57e90b85adc979c`. historical comparison evidence, artifact 15436038844, SHA-256 `5a7f909d76c18d728a34489624001e01ce1f3f4276af8128a3a118e8f62c9b7e`. The actual downloaded repack passed exact digest and complete file-hash comparison: 585 original files unchanged, 7 notice/index additions, 592 files total. The original #1165 build identity and original read-only audit remain valid for the original archive; the repack is separately identified here. Match Scanner evidence to the exact archive actually submitted. No binaries rebuilt. Future Windows packaging notice-copy change awaits its normal next full build. Remaining dependency rights and runtime evidence are not resolved by this repack.


## Consolidated license evidence and distribution packaging

The successful dependency inventory output (SHA-256 `7586796a362f368288834537f7946571ca35a7f361bf9a1b514224f743818cba`) is preserved as [dependency-license-evidence.zip](dependency-license-evidence.zip) in Git. It contains the exact Cargo.lock, managed dependency metadata, signed NuGet content hash checks, 47 checksum-verified registry crates and 94 collected registry notice files. The shared staging script checks the archive digest and every notice against the original report; both future full builds and the replacement distribution include the same collected notices. Existing runtime/font/component notices are retained. The historical notice-only artifact and inventory runs are no longer packaging inputs. TiltedCore's notice does not itself establish a redistribution grant; the remaining inherited rights question is open. FreeType attribution and actual linked dependency scope remain applicable. This is not a legal clearance.
