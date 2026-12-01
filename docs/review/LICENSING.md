# Licensing and redistribution review — GCO v1.2.7 / #1165

Scope: [exact reviewed archive and build chain](NEXUS-REVIEW.md), SHA-256 `7ad01e0b12acfc6b8626cc74e922e3446c36f506273714ba20a4495de3c1f9de`. This is a technical license inventory, not legal clearance. Existing archive bytes have not changed. The read-only audit found six identifiable notice files; it did not inspect every embedded resource, transitive dependency license or private permission.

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
- **0-Engine:** [exact Resolver runtime manifest](https://github.com/giorgioherma/G-CET_Runtime_Profiler/blob/6b4dfca4187d458b7d2dcdf3a3a4d5149395ad5c/resolver-runtime/0-Engine/manifest.json) identifies the 0.18.6 base and bundled fixed baseline; [runtime directory](https://github.com/giorgioherma/G-CET_Runtime_Profiler/tree/6b4dfca4187d458b7d2dcdf3a3a4d5149395ad5c/resolver-runtime/0-Engine) includes compressed/base64 source material and additive modules. It is not sufficient to say the tool only reads installed source. Confirm authorship/permission to bundle and modify this framework baseline and its modules, and retain attribution. Encoding does not change the license obligation.
- **Original GCO, CET Resolver, GRSP and G-REDruntime code/art:** confirm author ownership and distribution terms; public repository visibility alone does not grant third-party redistribution rights. Verify embedded art, logos and fonts separately.
- **User mod sources and generated overlays:** generated changes are for the user's installed collection. Do not publish other authors' source or complete generated passes for redistribution without permission. Audit any historical public source fixtures separately.
- **MO2 and game files:** GCO ships its own bridge, not the MO2 application or upstream game-support plugin. Installed game/framework dependencies and CI-only SCC/game fixtures have separate rights. Do not distribute proprietary vanilla data.

## Outstanding owner actions

- [ ] Verify actual Nexus ZIP identity (or separately audit a repack) and distribute the required complete notices, including supplemental notices above where applicable.
- [ ] Complete actual transitive dependency inventory (CET/xmake, RED4ext SDK, GRSP Cargo.lock, NuGet) and verify applicable terms.
- [ ] Confirm 0-Engine source rights, original asset ownership, third-party source/fixture rights and any separate author permissions.
- [ ] Approve final credits and distribution terms.

No item above implies that a license breach or moderator rejection has already been established. Do not mark the overall licensing gate complete until these checks are resolved.

## Owner-requested notice packaging

The notice-only repack workflow stages the existing exact #1165 archive and adds seven files (six upstream notices plus index) under `THIRD-PARTY-NOTICES/` inside the portable app folder. It compares all original file hashes and the actual downloaded repack artifact before accepting it. Existing notices remain at their original locations. Future portable packaging copies and hash-verifies the same files at build time; generated game overlays remain unchanged. The new archive has a separate digest; check the successful workflow before distribution. This does not resolve other pending rights or transitive license checks.
