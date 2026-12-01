# Runtime security evidence — GCO v1.2.7 / #1165

**Current release:** See [v1.2.7 release build and exact #1172 identity](RELEASE-v1.2.7.md) and [release provenance](release-v1.2.7.json). References to #1165 and older repacks below are historical evidence, not the current release archive. Independent security and rights limitations still apply.

[Exact archive and binary provenance](BUILD-PROVENANCE.md). This is a targeted source review and runtime evidence checklist, not an independent security audit or malware clearance.

## Source-visible behavior (pinned candidate)

| Review area | Source and expected behavior |
| --- | --- |
| Native launcher and elevation | [launcher.c](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/blob/4a087c5876244d58af2a7755920bc745405928cc/src/GTotalOptimizer.Launcher/launcher.c) uses CreateProcessW for the packaged app and local helper operations. [PresentMon controller](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/blob/4a087c5876244d58af2a7755920bc745405928cc/src/GTotalOptimizer.App/PresentMonCaptureController.cs) validates its session identity, output path and owned writer, uses an authorized elevated observer and a per-session stop event. These support local ETW capture and orderly shutdown, not an installer downloading runtime code. |
| Direct install and recovery | [UnifiedProfilerWorkflow](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/blob/4a087c5876244d58af2a7755920bc745405928cc/src/GTotalOptimizer.Core/UnifiedProfilerWorkflow.cs) coordinates owner CLI calls, session journals, verification, collection and restoration. CET native DLL bytes temporarily replace the game ASI; GRSP adds owned RED4ext instrumentation. Game must be closed for recovery. |
| MO2 | [Packaged Python bridge](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/blob/4a087c5876244d58af2a7755920bc745405928cc/integrations/mo2/gco_mo2_bridge.py) uses HMAC-authenticated local file exchange under LocalAppData, validates package/profile/epoch and uses MO2 startApplication, IPluginFileMapper and bounded subprocess calls. [Installer](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/blob/4a087c5876244d58af2a7755920bc745405928cc/src/GTotalOptimizer.Core/Mo2CompanionInstaller.cs) manages the explicitly installed companion. Temporary overlay and physical CET exception are distinct from optimization output. |
| Instrumentation | [CET native builder and patches](https://github.com/giorgioherma/G-CET_Runtime_Profiler/tree/ed79408c3e79335a379b2078416b4f244961a3a5/native-profiler-build/v2.11.0), [GRSP native source](https://github.com/giorgioherma/GRSP-G-REDscript-Profiler/tree/4df3d5847795ab42b5e6d01b1fc3bbade2000976), [G-Engine native source](https://github.com/giorgioherma/G-CET_Runtime_Profiler/tree/8720c5234a4e347ac237a2684bffba7b7a093cbe/native-static-locations). Hooks, runtime identity verification and native in-game dispatch control are intentional features in a single-player game. They require scrutiny even if a scan shows no detections. |
| Optimization generation | [Combined pass service](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/blob/4a087c5876244d58af2a7755920bc745405928cc/src/GTotalOptimizer.Core/CombinedOptimizationPassService.cs) stages and publishes local game-relative overlay ZIP(s) and separate ownership information. No automatic application of generated ZIPs. |

The archive integrity audit did not execute the product. Targeted review of these source paths is not a complete network API, persistence or dependency audit. Do not assert no network connections, no telemetry or no unexpected mutations without runtime evidence and broader source review.

## External sandbox evidence — pending owner upload

The owner intends to obtain a Zenbox result when uploading the file. No Zenbox scan has been run or received in this review. Record the actual scanned file name, SHA-256, report link/ID, date, scan result and any behavior/detection findings. Match the hash to the actual distribution archive; a repacked file has its own identity. Do not upload private captures, mod collections, game binaries or credentials to a public sandbox. A clean sandbox result does not prove that game-dependent profiling and native code were exercised.

## Complementary Windows runtime evidence

If the sandbox does not exercise the game-dependent paths, use a supported local Windows installation to record:

1. Exact portable ZIP/extracted launcher and relevant native DLL hashes, Windows/game/framework versions, Direct or MO2 mode.
2. Actual scanner status and definitions date; report detections verbatim and link any relevant vendor determination. No exclusion or bypass instructions.
3. Process creation and elevation, local file writes, module loads, network destinations (if observed), and any persistence or system-setting changes during launch, install, game capture, collection, restore and Analyze/Generate. Distinguish GCO-owned activity from the game, MO2, CET upstream, other mods and Windows background traffic.
4. Verify original profiler-managed files and source mods restored, generated ZIPs separate, no unapproved profile changes and no unexpected remaining processes. Test Direct and MO2 as available; report untested modes explicitly.
5. Review the logs for personal paths, local tokens, personal capture contents and third-party source before sharing. Publish only reviewer-appropriate evidence.

Record results, not expected outcomes, and keep the original private diagnostic files locally. Record remaining limitations alongside the evidence.
