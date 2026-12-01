# G's Cyberpunk 2077 Optimizer (GCO)

**[Build provenance and distribution](docs/distribution/BUILD-PROVENANCE.md)** — exact build, native provenance, workflows, file inventory, known limits and distribution checklist. [Validation overview](docs/VALIDATION.md).

**Verified build checkpoint: v1.2.7 — [verified Windows CI #1165](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/actions/runs/46494345632)** · [portable ZIP with notices](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/actions/runs/46541855288/artifacts/15437241448). 388 installation/CLI/package contracts passed. Exact candidate source `4a087c5876244d58af2a7755920bc745405928cc`. This records the verified build, not a declaration of a newer stable release. Review evidence is tied to this archive, not to every future build.

GCO is a portable Windows profiling and optimization tool for Cyberpunk 2077. One game root, two pages, combined CET/REDscript profiling and local source-aware optimization output. Direct and verified MO2 installs are supported; PresentMon is optional. Shared .NET 10 Core/Desktop runtime, no system .NET install required.

## Workflow

1. Extract the complete archive to a writable folder and run `Gs-Cyberpunk2077_Optimizer.exe`.
2. Select the game folder or verify MO2 instance/profile. INSTALL PROFILERS uses the owner lifecycle and backs up supported originals.
3. START CYBERPUNK; in-game F11 starts and stops capture. Close the game, COLLECT RESULTS, then CONTINUE verifies original state restoration.
4. ANALYZE current source and captured evidence; GENERATE creates game-relative overlay ZIP(s). Mixed physical/MO2 sources may require two outputs. Keep original mods and use reversible overlays; generated files are not installed silently.

The generated optimization ZIP does not contain profiler binaries or reports. It can contain the shared runtime and native optimization service when accepted rules require them. CI proves selected contracts, not universal gameplay compatibility or guaranteed performance.

## Architecture and validation

- [Review exact archive and component sources](docs/distribution/BUILD-PROVENANCE.md)
- [Architecture and ownership](docs/ARCHITECTURE.md) · [Component contracts](docs/technical/COMPONENT-CONTRACTS.md) · [Latest work](docs/LATEST-WORK.md)
- [GCO Windows integration workflow](.github/workflows/build-windows.yml) · [REDscript source/SCC checkpoints](.github/workflows/redscript-phase2-checkpoint.yml) · [Archive audit](.github/workflows/archive-audit.yml)
- [CET Profiler and Resolver](https://github.com/giorgioherma/G-CET_Runtime_Profiler/tree/dev/resolver-profiler-handoff) · [GRSP Profiler](https://github.com/giorgioherma/GRSP-G-REDscript-Profiler/tree/dev/resolver-profiler-handoff) · [G-REDruntime Framework](https://github.com/giorgioherma/G-REDruntime_Framework)
- [Historical README at v1.2.1 / earlier milestones](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/blob/4a087c5876244d58af2a7755920bc745405928cc/README.md) (not current product behavior).

Full builds run on deliberate checkpoint or manual dispatch, not every commit. Earlier CI runs and failures remain accessible. Do not confuse owner-native builds, integrated portable packages and generated game overlays. No repository is promoted to stable or version-bumped by the audit.
