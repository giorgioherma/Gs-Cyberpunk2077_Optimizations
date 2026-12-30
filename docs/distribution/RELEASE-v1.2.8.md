# G's Cyberpunk 2077 Optimization v1.2.8

Two independently built packages for Cyberpunk 2077 2.31 and 2.5. Select the package for your game version; their native payloads are not interchangeable. The release tag remains v1.2.8.

| Game | Framework requirements | Verified build |
| --- | --- | --- |
| Cyberpunk 2077 2.31 | CET 1.37.1; RED4ext 1.30.0; redscript 0.5.31; compatible 0-Engine | [#1213 GREEN](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/actions/runs/52631391019) |
| Cyberpunk 2077 2.5 | CET 1.38.1; RED4ext 1.31.0 or 1.31.1; redscript 0.5.32; compatible 0-Engine | [#85 GREEN](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/actions/runs/52635698993) |

## Downloads

- **CP2.31:** [Gs-Cyberpunk2077_v2.31_Optimizer-v1.2.8-run1213-a1.zip](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/releases/download/v1.2.8/Gs-Cyberpunk2077_v2.31_Optimizer-v1.2.8-run1213-a1.zip) — SHA-256: bb00f7fd8580d48f1184d09af931ee3e3c0bc1a1fb0dd28b0bdb139eeb216abc; 86,667,950 bytes.
- **CP2.5:** [Gs-Cyberpunk2077_v2.5_Optimizer-v1.2.8-run85-a1.zip](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/releases/download/v1.2.8/Gs-Cyberpunk2077_v2.5_Optimizer-v1.2.8-run85-a1.zip) — SHA-256: 43c3ce7ceef35d45a3b1a9cc6c84bcc1a45587f4b877ec87717a952aa937924d; 86,739,207 bytes.

## December 29 optimization refresh

Both game targets include the approved Native Interactions Framework 1.1.5 and DigitalVixenCore 5.1.1 source optimizations. Native Interactions retains scene-ID cleanup, owner lookup and observer safety. DigitalVixenCore preserves pending input and layout editing while avoiding proven idle counter and unpinned figure work. The two game-target packages were built and validated independently.

## What GCO does

Profiles CET and REDscript during gameplay, optionally records PresentMon frame times, analyzes effective installed mod sources, and generates reversible collection-specific optimization overlays. Includes G-CET Runtime Profiler and Resolver, G-REDscript Runtime Profiler and Resolver, G-Engine native runtime, G-Controller, G-GC and G-REDruntime support, PresentMon 2.6.0 and one bundled .NET 10 runtime. Supports Direct/Vortex and MO2. Follow the included PDF guide; keep original mods separate and restore profilers through GCO.

## Validation and traceability

The linked CI runs passed full target-specific integration. CP2.31 and CP2.5 remain separate builds and native payloads. The release workflow verifies each exact CI artifact digest, audits the package archive and manifest, uploads each package, downloads it again and confirms the published ZIP hash matches the CI artifact.

Package provenance: [CP2.31 manifest](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/blob/dev/cp231-backport/docs/distribution/release-v1.2.8.json) and [CP2.5 manifest](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/blob/dev/cp231-backport/docs/distribution/release-v1.2.8-cp25.json).

These checks establish build and package integrity. They do not establish live gameplay compatibility, measured performance gains or independent security certification.
