# G's Cyberpunk 2077 Optimization v1.2.8

Two independent packages, one GCO version. Choose the exact game target; never interchange native payloads.

| Game | Framework requirements | Build |
| --- | --- | --- |
| Cyberpunk 2077 2.31 | CET 1.37.1; RED4ext 1.30.0; redscript 0.5.31; compatible 0-Engine | [#1184 GREEN](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/actions/runs/48431158018) — owner-approved exact artifact |
| Cyberpunk 2077 2.50 | CET 1.38.1; RED4ext 1.31.0 or 1.31.1; redscript 0.5.32; compatible 0-Engine | [#47](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/actions/runs/48459593602) — release candidate, pending green CI and publication |

## What GCO does

Profiles CET and REDscript during actual gameplay, optionally records PresentMon frame times, analyzes the effective installed mod sources, and generates reversible, collection-specific optimization overlays. Includes G-CET Runtime Profiler and Resolver, G-REDscript Runtime Profiler and Resolver, G-Engine native runtime, G-Controller, G-GC and G-REDruntime support, PresentMon 2.6.0 and one bundled .NET 10 runtime. Supports Direct/Vortex and MO2. Follow the included PDF guide; keep original mods separate and restore profilers through GCO.

## Changes in v1.2.8

- Automatic controller dormancy and wake on meaningful input; improved 0-Engine OnAction demand routing and native observer integration.
- Corrected nested CET timing, stronger structural shared-provider/lifecycle protection, and fixed G-GC support delivery.
- Expanded current-layout semantic recognition and Lua local-budget recovery; author-optimized implementations are left intact when no applicable rewrite is proven.
- More reliable capture preservation, reset and restoration; actionable incomplete/no-capture guidance, improved MO2 bridge ownership and standard instance/profile discovery.
- First-click Analyze locking, no-op generation refusal, streamlined reports and per-archive output summaries. Support-only payloads do not independently authorize generation.

## December 10 maintenance refresh
- Improved Direct and MO2 capture recovery: preserve complete F11 captures before starting another run; reset settled incomplete captures and stale frame/native dispatch state without losing original files or completed RESULTS. Clear stale UI capture state and provide actionable no-capture guidance.
- Corrected MO2 bridge upgrade ownership, including the original public v1.2.7 bridge and CP2.31/CP2.5 switching. Discover standard portable and global instances and relocated common data bases while retaining effective-source and profile isolation.
- Decoupled independent collect/report/restore operations from new-run eligibility where applicable; retain actionable recovery and narrow source refusal rather than blocking unrelated optimization work.
- Extended source-aware CET rule recognition for CyberTrials, Appearance Menu Mod, Blackjack and Game Entity Examiner Tool. Keep applicable legacy layouts and author behavior.
- Improved Lua local-budget recovery and shared native-read provider composition. Keep independently safe transforms when the 200-local limit prevents a helper, reserve space for the existing external read worker where possible, and recognize exact overlapping callback coverage without duplicate work.
- G-GC is fixed support: remove capture-dependent threshold/calibration admission, retain default 0 KiB / 10 s and saved user settings; deliver with genuine optimization work, not as a standalone reason to generate.
- Improved Dark Future REDscript owner recognition and explanatory skip diagnostics for author-implemented Flushing Etiquette and Negotiable Affection layouts; preserve existing author behavior.
- Retained separate game-specific native/compiler/framework identities, single bundled .NET 10 runtime, verified owner payloads and reversible Direct/MO2 output.


## CP2.31 verified build identity

[Expected artifact and producer provenance](release-v1.2.8.json). Independent download/archive audit and release publication remain pending.

- Source: [3e6b68b71a2acb387e48f0da104c269703735d90](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/tree/3e6b68b71a2acb387e48f0da104c269703735d90)
- CI: [#1184 GREEN 1/1](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/actions/runs/48431158018); 394 installation/CLI/package contracts, focused CET G-GC/native-read/CyberTrials and REDscript source contracts, MO2 ownership/lifecycle, packaged WPF and report checks; packaged G-REDruntime compiled against the vanilla cache. Full private collection CI replay was not requested.
- Exact ZIP: [Gs-Cyberpunk2077_v2.31_Optimizer-v1.2.8-run1184-a1.zip](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/actions/runs/48431158018/artifacts/16349085345)
- Artifact ID 16349085345; archive SHA-256 `9e16cf4526f0a78592612fa680b7cd7b2284535bfc9512ef05fdecc8140a9ff0`; 92,926,553 bytes (Actions metadata and upload log).
- Owner approved this exact already-built artifact on December 10; no rebuild/repack requested.

## Compatibility and evidence

The owner reported a controlled same-save idle comparison on CP2.31 with both profilers synchronized and approximately 38% higher average FPS, and accepted the build for release. This is installation-specific evidence, not a general performance guarantee. Two startup failures were reported: an access violation of unconfirmed cause and a 120-second watchdog timeout during concurrent CPU-intensive compilation. A subsequent launch and capture succeeded. The owner accepted the remaining uncertainty; no independent root-cause or broad gameplay stability certification is claimed.

CP2.50 release candidate is built through the existing full integration snapshot lane, retaining conservative development/native-runtime evidence flags. Successful CI is required before promotion; exact native identities and fallback safeguards are unchanged. CP2.51, universal mod compatibility and the full local issue-set replay are not claimed. Keep original mods and disable an overlay if compilation or gameplay fails. Publication is owner-authorized distribution, not independent malware, licensing or runtime certification.

**Publication state:** CP2.31 source/build approved; GitHub publication pending write access. The earlier #1182 promotion failed with HTTP 403 after successful archive verification. CP2.50 #47 is not yet a verified release artifact. Do not advertise either package as already published until the release assets are confirmed.
