# G's Cyberpunk 2077 Optimizer (GCO)

Portable Windows profiling and optimization for Cyberpunk 2077. GCO analyzes actual gameplay captures and effective installed mod sources to generate reversible, collection-specific CET and REDscript optimizations.

## Download v1.2.8

| Game version | Required frameworks | Download |
|---|---|---|
| Cyberpunk 2077 **2.31** | CET 1.37.1 · RED4ext 1.30.0 · redscript 0.5.31 | [CP2.31 ZIP](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/releases/download/v1.2.8/Gs-Cyberpunk2077_v2.31_Optimizer-v1.2.8-run1184-a1.zip) |
| Cyberpunk 2077 **2.50** | CET 1.38.1 · RED4ext 1.31.0 or 1.31.1 · redscript 0.5.32 | [CP2.50 ZIP](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/releases/download/v1.2.8/Gs-Cyberpunk2077_v2.5_Optimizer-v1.2.8-run47-a1.zip) |

Both require a compatible separately installed 0-Engine. CP2.51 is not included. Do not mix the target-specific packages.

[Release notes](docs/distribution/RELEASE-v1.2.8.md) · [Changelog](CHANGELOG.md) · **[Source changes since v1.2.7](docs/distribution/CHANGES-v1.2.8.md)** · [All releases](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/releases)

## Features

- Combined CET and REDscript profiling, with optional PresentMon frame timing.
- Automatic source-aware optimization, shared runtime integration and dormancy/activation rules.
- G-Controller automatic neutral-stick input dormancy, G-Engine native demand integration and fixed G-GC support.
- Direct installations (including Vortex) and Mod Organizer 2 support.
- Reversible game-relative optimization overlays, original mods preserved, one bundled .NET 10 runtime.

## Usage

1. Extract the complete archive to a writable folder and run the target-labelled Gs-Cyberpunk2077_Optimizer_v2.31.exe or Gs-Cyberpunk2077_Optimizer_v2.5.exe.
2. Select the game folder or verify the MO2 instance/profile. INSTALL PROFILERS uses the owner lifecycle and backs up supported originals.
3. START CYBERPUNK; in-game F11 starts and stops capture. Close the game, COLLECT RESULTS, then CONTINUE verifies original state restoration.
4. ANALYZE current source and captured evidence; GENERATE creates game-relative overlay ZIP(s). Mixed physical/MO2 sources may require two outputs. Keep original mods and use reversible overlays; generated files are not installed silently.

Read the included [instructions PDF](docs/GCO-INSTRUCTIONS.pdf). Optimization ZIPs do not contain profiling binaries or reports. Shared native/REDscript support accompanies applicable generated work; no genuine new work means no new optimization ZIP.

## Documentation

- [Documentation index](docs/README.md) — both game targets, all component and technical references.
- [Architecture](docs/ARCHITECTURE.md) · [component contracts](docs/technical/COMPONENT-CONTRACTS.md) · [validation](docs/VALIDATION.md)
- [Build provenance and exact artifact hashes](docs/distribution/BUILD-PROVENANCE.md) · [licensing](docs/distribution/LICENSING.md) · [runtime behavior](docs/distribution/RUNTIME-SECURITY.md)
- [CP2.50 migration and central source ownership](docs/integration/CP25-CENTRAL-DEVELOPMENT.md) · [milestones](docs/MILESTONE-RECAP.md)

## Source ownership and builds

Main is the shared project documentation hub. Release source and implementation remain separate by target.

| Edition | Exact source | Verified CI |
|---|---|---|
| v1.2.7 / CP2.31 | [824a42e](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/tree/824a42eb62a5a963f8bec1f3bc040cf554b3d8ea) | [#1172](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/actions/runs/46629829608) |
| v1.2.8 / CP2.31 | [3e6b68b](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/tree/3e6b68b71a2acb387e48f0da104c269703735d90) | [#1184 GREEN](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/actions/runs/48431158018) |
| v1.2.8 / CP2.50 | [f7b15c0](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/tree/f7b15c05e952ad77b405bb87b9ab3536d9908a04) | [#47 GREEN](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/actions/runs/48459593602) |

CP2.31 uses pinned [CET](https://github.com/giorgioherma/G-CET_Runtime_Profiler), [GRSP](https://github.com/giorgioherma/GRSP-G-REDscript-Profiler) and [G-REDruntime](https://github.com/giorgioherma/G-REDruntime_Framework) owner sources; CP2.50 centralizes these owners under components on its development branch. [Full per-component revisions and artifact identities](docs/distribution/BUILD-PROVENANCE.md). The v1.2.8 release tag identifies the CP2.31 build; CP2.50 is separately pinned. Both published assets passed [release verification #4](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/actions/runs/48465875105) without rebuild.

Compilation, integration and package verification do not guarantee compatibility or performance on every mod collection.
