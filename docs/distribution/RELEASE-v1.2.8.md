# G's Cyberpunk 2077 Optimization v1.2.8

Two independently built packages for Cyberpunk 2077 2.31 and 2.5. Select the package for your game version; their native payloads are not interchangeable. The release tag remains v1.2.8.

| Game | Framework requirements | Verified build |
| --- | --- | --- |
| Cyberpunk 2077 2.31 | CET 1.37.1; RED4ext 1.30.0; redscript 0.5.31; compatible 0-Engine | [#1215 GREEN](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/actions/runs/53004712323) |
| Cyberpunk 2077 2.5 | CET 1.38.1; RED4ext 1.31.0 or 1.31.1; redscript 0.5.32; compatible 0-Engine | [#99 GREEN](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/actions/runs/52953979053) |

## Downloads

- **CP2.31:** [Gs-Cyberpunk2077_v2.31_Optimizer-v1.2.8-run1215-a1.zip](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/releases/download/v1.2.8/Gs-Cyberpunk2077_v2.31_Optimizer-v1.2.8-run1215-a1.zip) — SHA-256: 3b08963283e3ab518b893b060f83add8a6d06c6dcda8a47ff9ca602987f3dc70; 86,677,991 bytes.
- **CP2.5:** [Gs-Cyberpunk2077_v2.5_Optimizer-v1.2.8-run99-a1.zip](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/releases/download/v1.2.8/Gs-Cyberpunk2077_v2.5_Optimizer-v1.2.8-run99-a1.zip) — SHA-256: 6417b7395959a0f8c45cf949c6e5d92a6f005a4a69c41a9af07966fd6f58ec41; 86,744,592 bytes.

## December 29 optimization refresh

Both game targets include the approved Native Interactions Framework 1.1.5 and DigitalVixenCore 5.1.1 source optimizations. Native Interactions retains scene-ID cleanup, owner lookup and observer safety. DigitalVixenCore preserves pending input and layout editing while avoiding proven idle counter and unpinned figure work. The two game-target packages were built and validated independently.

## December 31 integration refresh

Updated UI and capture lifecycle qualification, independent restoration and live framework dependency checks. Both target-specific integration workflows passed. Gameplay validation remains outstanding.

## What GCO does

Profiles CET and REDscript during gameplay, optionally records PresentMon frame times, analyzes effective installed mod sources, and generates reversible collection-specific optimization overlays. Includes G-CET Runtime Profiler and Resolver, G-REDscript Runtime Profiler and Resolver, G-Engine native runtime, G-Controller, G-GC and G-REDruntime support, PresentMon 2.6.0 and one bundled .NET 10 runtime. Supports Direct/Vortex and MO2. Follow the included PDF guide; keep original mods separate and restore profilers through GCO.

## Validation and traceability

The linked CI runs passed full target-specific integration. CP2.31 and CP2.5 remain separate builds and native payloads. The release workflow verifies each exact CI artifact digest, audits the package archive and manifest, uploads each package, downloads it again and confirms the published ZIP hash matches the CI artifact.

Package provenance: [CP2.31 manifest](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/blob/dev/cp231-backport/docs/distribution/release-v1.2.8.json) and [CP2.5 manifest](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/blob/dev/cp231-backport/docs/distribution/release-v1.2.8-cp25.json).

These checks establish build and package integrity. They do not establish live gameplay compatibility, measured performance gains or independent security certification.
