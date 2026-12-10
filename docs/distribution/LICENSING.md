# Licensing and third-party notices

## Published distribution

[Exact v1.2.8 packages and provenance](BUILD-PROVENANCE.md) · [v1.2.7 release](RELEASE-v1.2.7.md). Both v1.2.8 package builds report successful staging and hash verification of 112 collected notice/index files, including 94 verified registry notices, under THIRD-PARTY-NOTICES. Existing component, font and official runtime notices are retained. The [staging source](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/blob/3e6b68b71a2acb387e48f0da104c269703735d90/scripts/ci/distribution_notices.py) uses the committed [dependency evidence archive](dependency-license-evidence.zip) (SHA-256 `7586796a362f368288834537f7946571ca35a7f361bf9a1b514224f743818cba`) and [notice copies](notices/README.md). [CP2.31 build](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/actions/runs/48431158018) · [CP2.50 build](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/actions/runs/48459593602).

The notices and previously collected inventory are evidence, not a blanket legal clearance. In particular, the CP2.50 target uses newer upstream SDK and Rust dependency pins; the prior registry evidence archive is not an independently regenerated complete CP2.50 dependency inventory.

## Component and dependency changes

| Component | Source / relevant terms and differences |
|---|---|
| Modified CET profiler | [CET MIT terms](notices/CET-LICENSE.txt) and [third-party notices](notices/CET-ThirdParty_LICENSES.txt). CP2.31 remains based on upstream CET 61bd6214… (1.37.1); [exact patch](https://github.com/giorgioherma/G-CET_Runtime_Profiler/blob/ee6355c452e6cc479cb034ac22301cf06ed5f4b3/native-profiler-build/v2.11.0/Patch-CET-v1.37.1.ps1). CP2.50 uses upstream 213151fa… (1.38.1); [exact patch](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/blob/03cb4e71c5c2ff0d6683bfd6fbccf13f806a9e2f/components/cet/native-profiler-build/v2.11.0/Patch-CET-v1.37.1.ps1). Applicable upstream and linked-library terms remain relevant. |
| G-Engine and new G-Controller | [RED4ext SDK MIT](notices/RED4ext-SDK-LICENSE.md), [SDK third-party notices](notices/RED4ext-SDK-THIRD_PARTY_LICENSES.md). CP2.31 controller [CMake](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/blob/3e6b68b71a2acb387e48f0da104c269703735d90/components/controller/CMakeLists.txt) pins f9ad533…; CP2.50 controller [CMake](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/blob/d56579af332b0c39cc2c872598720880b0f62741/components/controller/CMakeLists.txt) and G-Engine [CMake](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/blob/ff5cd2a37f551b52381bddf4a7d4c145aeccdf2a/components/cet/native-static-locations/CMakeLists.txt) pin 0f5eba42…. Controller links RED4ext SDK and Windows bcrypt/shell32. |
| GRSP native | [red4ext-rs MIT](notices/red4ext-rs-LICENSE.txt). [CP2.31 Cargo manifest](https://github.com/giorgioherma/GRSP-G-REDscript-Profiler/blob/4df3d5847795ab42b5e6d01b1fc3bbade2000976/Cargo.toml) retains c44146c, parking_lot and static_assertions. [CP2.50 native Cargo manifest](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/blob/b426611088b49ce00364c2a429d82f2e3fcc7f05/components/grsp/Cargo.toml) changes red4ext-rs to 1ea91e7… and includes sha2 0.10. Match actual CP2.50 Cargo graph and its transitive terms rather than assuming old inventory covers it. |
| Managed app and runtime | [SharpVectors BSD 3-Clause](notices/SharpVectors-LICENSE.txt); app uses [managed project dependencies](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/blob/3e6b68b71a2acb387e48f0da104c269703735d90/src/GTotalOptimizer.App/GTotalOptimizer.App.csproj); official Core/Desktop runtime 10.0.16 is bundled. Preserve runtime and applicable NuGet notices. |
| PresentMon and fonts | [PresentMon MIT](https://github.com/GameTechDev/PresentMon/blob/v2.6.0/LICENSE.txt); official 2.6.0 executable digest unchanged. [Rajdhani and Oxanium font source/OFL notices](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/tree/3e6b68b71a2acb387e48f0da104c269703735d90/assets/ui/fonts). |
| Original implementations and assets | The project author states original ownership of GCO, CET Resolver, GRSP, G-REDruntime additions and artwork and states that packaged fixed-init, Scheduler, Health and ActionRouter materials are original implementations, not redistributed upstream 0-Engine source. 0-Engine is still a separately installed dependency. This is the author's recorded declaration, not independent source-origin verification. |

[Additional notice evidence](dependency-notice-evidence/) includes upstream FreeType, OpenResty LuaJIT, TiltedCore and registry dependency information. TiltedCore's notice alone does not establish a redistribution grant; inherited rights and actual linked dependency scope remain open questions. Full updated target-specific transitive inventory and applicable terms are not independently certified by the package/hash audit.

## Distribution boundaries

GCO ships its own MO2 bridge, not the MO2 application or upstream game-support plugin. Installed game/framework dependencies and CI-only proprietary game/cache/compiler fixtures remain separate. Generated overlays are for the user's installed collection; third-party mod originals or generated sources must not be redistributed without applicable permission. Preserve original notices, credits, applicable licenses and source provenance. Do not publish private diagnostic inputs.

## Historical evidence

- [Original licensing inventory, owner authorship declaration, notice-only repack and consolidated registry evidence](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/blob/6384556e14e3a0c13400197671c14b7ecadaf4c2/docs/distribution/LICENSING.md).
- [Earlier build and dependency audit history](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/blob/6384556e14e3a0c13400197671c14b7ecadaf4c2/docs/distribution/BUILD-PROVENANCE.md).
- [Collected notice copies](notices/README.md) and [registry inventory evidence ZIP](dependency-license-evidence.zip).

The earlier #1165 and notice-only repack are separate immutable archives. Their findings do not establish that either v1.2.8 package has been independently audited for every inherited right.
