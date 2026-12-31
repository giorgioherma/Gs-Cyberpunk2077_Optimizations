# G's Cyberpunk 2077 Optimizer (GCO)

GCO is a portable Windows profiling and optimization tool for Cyberpunk 2077 v2.50. It analyzes actual gameplay captures and installed mod sources to generate reversible CET and REDscript optimizations tailored to the user's mod collection.

## Features

- Combined CET and REDscript profiling, with optional PresentMon frame timing.
- Automatic source-aware optimization, shared runtime integration and dormancy/activation rules.
- Direct installations and Mod Organizer 2 support.
- Reversible game-relative optimization overlays, with original mods preserved.
- Portable application using one bundled .NET 10 runtime; no separate .NET installation required.

## Requirements

- Cyberpunk 2077 v2.50 (not v2.51)
- Cyber Engine Tweaks v1.38.1
- RED4ext v1.31.0 or v1.31.1
- redscript v0.5.32
- 0-Engine (compatible installed CET version)

## Usage

1. Extract the complete archive to a writable folder and run `Gs-Cyberpunk2077_Optimizer_v2.5.exe`.
2. Select the game folder or verify MO2 instance/profile. INSTALL PROFILERS uses the owner lifecycle and backs up supported originals.
3. START CYBERPUNK; in-game F11 starts and stops capture. Close the game, COLLECT RESULTS, then CONTINUE verifies original state restoration.
4. ANALYZE current source and captured evidence; GENERATE creates game-relative overlay ZIP(s). Mixed physical/MO2 sources may require two outputs. Keep original mods and use reversible overlays; generated files are not installed silently.

The generated optimization ZIP does not contain profiler binaries or reports. It can contain the shared runtime and native optimization service when accepted rules require them. CI proves selected contracts, not universal gameplay compatibility or guaranteed performance.

## Components

| Component | Responsibility |
| --- | --- |
| [G-CET Runtime Profiler and Resolver](https://github.com/giorgioherma/G-CET_Runtime_Profiler/tree/dev/resolver-profiler-handoff) | CET profiling, Lua optimization and native runtime integration |
| [G-REDscript Profiler](https://github.com/giorgioherma/GRSP-G-REDscript-Profiler/tree/dev/resolver-profiler-handoff) | REDscript runtime instrumentation |
| [G-REDruntime Framework](https://github.com/giorgioherma/G-REDruntime_Framework) | Shared REDscript runtime services |
| GCO | Application, capture orchestration, analysis, REDscript optimization and combined overlay generation |

## Documentation

- [Architecture](docs/ARCHITECTURE.md) and [component contracts](docs/technical/COMPONENT-CONTRACTS.md)
- [Validation](docs/VALIDATION.md) and [historical task records](CURRENT-TASK.md)
- [Build provenance and distribution](docs/distribution/BUILD-PROVENANCE.md)
- [Licensing and third-party notices](docs/distribution/LICENSING.md)
- [Runtime security](docs/distribution/RUNTIME-SECURITY.md)
- [Documentation index](docs/README.md)

## Builds and validation

**CP2.50 v1.2.8 released.** [Download the CP2.50 edition](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/releases/tag/v1.2.8) · [#47 GREEN](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/actions/runs/48459593602) · [Changelog](CHANGELOG.md) · [Release description](docs/distribution/RELEASE-v1.2.8.md). Choose the correct game-specific ZIP. CP2.51 not supported; existing native-runtime evidence limitations retained.

- [Windows integration builds](.github/workflows/build-windows.yml)
- [REDscript compilation checkpoints](.github/workflows/redscript-phase2-checkpoint.yml)
- [Archive audit](.github/workflows/archive-audit.yml)

Development uses local builds and tests. Remote CI runs only with explicit owner authorization. Record assignment completion once in CURRENT-TASK.md; all other documentation is maintained separately on owner request. Compilation and integration results do not guarantee gameplay compatibility or performance gains on every mod collection.
