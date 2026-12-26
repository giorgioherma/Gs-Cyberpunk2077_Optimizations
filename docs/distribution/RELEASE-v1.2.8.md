# G's Cyberpunk 2077 Optimization v1.2.8

[Download v1.2.8](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/releases/tag/v1.2.8) · [Source changes since v1.2.7](CHANGES-v1.2.8.md) · [Build provenance](BUILD-PROVENANCE.md)

Two independent packages, one GCO version. Choose the exact game target; never interchange native payloads.

| Game | Framework requirements | Build |
| --- | --- | --- |
| Cyberpunk 2077 2.31 | CET 1.37.1; RED4ext 1.30.0; redscript 0.5.31; compatible 0-Engine | [#1192 attempt 2 GREEN](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/actions/runs/51884134473) — published artifact |
| Cyberpunk 2077 2.5 | CET 1.38.1; RED4ext 1.31.0 or 1.31.1; redscript 0.5.32; compatible 0-Engine | [#59 GREEN](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/actions/runs/51885436433) — published artifact |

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

[Exact CP2.31 artifact and producer provenance](release-v1.2.8.json).

- Source: [1ce3b9fddc2e9ca3f60b84e9d9fcf28db4a28019](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/tree/1ce3b9fddc2e9ca3f60b84e9d9fcf28db4a28019)
- CI: [#1192 attempt 2 GREEN](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/actions/runs/51884134473); the full CP2.31 workflow completed with exact package and capture-verifier changes.
- Exact ZIP: [Gs-Cyberpunk2077_v2.31_Optimizer-v1.2.8-run1192-a2.zip](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/releases/download/v1.2.8/Gs-Cyberpunk2077_v2.31_Optimizer-v1.2.8-run1192-a2.zip)
- Artifact ID 17887990987; archive SHA-256 `ccff7207cf87d984c4df5fbee8d9c2437807feff719743d3e7ea4b5745423825`; 92,932,967 bytes; 699 files.
- Published the exact already-built artifact on December 10; no rebuild or repack.

## CP2.50 verified CI build identity

- Source: [1140d289363e92f1290c64753c6783e167939925](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/tree/1140d289363e92f1290c64753c6783e167939925)
- CI: [#59 GREEN](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/actions/runs/51885436433); the existing CP2.5 integration workflow completed its package and integration checks.
- Exact ZIP: [Gs-Cyberpunk2077_v2.5_Optimizer-v1.2.8-run59-a1.zip](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/releases/download/v1.2.8/Gs-Cyberpunk2077_v2.5_Optimizer-v1.2.8-run59-a1.zip)
- Artifact ID 17887409148; SHA-256 `617651f70de1598a58c6fa485a5ef3c2a89eb0d9a74f58bbd714482f9c58e969`; 93,014,619 bytes; 681 files.
- [Exact CP2.5 artifact and producer provenance](release-v1.2.8-cp25.json).

## Compatibility and evidence

The owner reported a controlled same-save idle comparison on CP2.31 with both profilers synchronized and approximately 38% higher average FPS, and accepted the build for release. This is installation-specific evidence, not a general performance guarantee. Two startup failures were reported: an access violation of unconfirmed cause and a 120-second watchdog timeout during concurrent CPU-intensive compilation. A subsequent launch and capture succeeded. The owner accepted the remaining uncertainty; no independent root-cause or broad gameplay stability certification is claimed.

CP2.5 #59 passed its existing integration snapshot lane, retaining conservative development/native-runtime evidence flags. Exact native identities and fallback safeguards are unchanged. CP2.51, universal mod compatibility and the full local issue-set replay are not claimed. Keep original mods and disable an overlay if compilation or gameplay fails. Publication is owner-authorized distribution, not independent malware, licensing or runtime certification.

## Publication verification

Refreshed the two [v1.2.8](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/releases/tag/v1.2.8) assets through [release refresh #7 GREEN](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/actions/runs/51890616315). Both exact archives passed independent manifest/path/hash review (CP2.31 699 files, CP2.5 681 files), and re-downloaded public asset SHA-256 values matched the approved CI artifacts. Current release assets: 944226990 (CP2.31), 944227492 (CP2.5). The v1.2.8 tag and title remain unchanged; its tag target remains `3e6b68b71a2acb387e48f0da104c269703735d90`, while each asset's build source is recorded separately above. The v1.2.7 release remains available. No runtime certification is inferred from this package refresh.
