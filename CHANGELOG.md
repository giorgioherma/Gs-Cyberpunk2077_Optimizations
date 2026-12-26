# Changelog

## v1.2.8 — Cyberpunk 2077 v2.31 and v2.50 (2026-12-10; artifacts refreshed 2026-12-26)

[Published v1.2.8](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/releases/tag/v1.2.8) includes the refreshed CP2.31 #1192 attempt 2 and CP2.5 #59 attempt 1 green artifacts. Select the package matching the exact supported game version. The v1.2.8 tag and version remain unchanged.

### December 26 capture and artifact refresh — both targets
- Corrected capture handling for malformed PresentMon rows: preserve the sealed CSV hash and source-row count while recording rejected rows and reasons in derived chronology. CP2.31 full workflow #1192 attempt 2 and CP2.5 integration workflow #59 attempt 1 passed their existing checks.
- Replaced both v1.2.8 release ZIP assets after independent archive inventory and owner-manifest checks. Release refresh workflow #7 re-downloaded both public assets and verified their SHA-256 digests. This is build/package evidence, not a new broad runtime certification.

### December 10 maintenance refresh — both targets
- Improved Direct and MO2 capture recovery: preserve complete F11 captures before starting another run; reset settled incomplete captures and stale frame/native dispatch state without losing original files or completed RESULTS. Clear stale UI capture state and provide actionable no-capture guidance.
- Corrected MO2 bridge upgrade ownership, including the original public v1.2.7 bridge and CP2.31/CP2.5 switching. Discover standard portable and global instances and relocated common data bases while retaining effective-source and profile isolation.
- Decoupled independent collect/report/restore operations from new-run eligibility where applicable; retain actionable recovery and narrow source refusal rather than blocking unrelated optimization work.
- Extended source-aware CET rule recognition for CyberTrials, Appearance Menu Mod, Blackjack and Game Entity Examiner Tool. Keep applicable legacy layouts and author behavior.
- Improved Lua local-budget recovery and shared native-read provider composition. Keep independently safe transforms when the 200-local limit prevents a helper, reserve space for the existing external read worker where possible, and recognize exact overlapping callback coverage without duplicate work.
- G-GC is fixed support: remove capture-dependent threshold/calibration admission, retain default 0 KiB / 10 s and saved user settings; deliver with genuine optimization work, not as a standalone reason to generate.
- Improved Dark Future REDscript owner recognition and explanatory skip diagnostics for author-implemented Flushing Etiquette and Negotiable Affection layouts; preserve existing author behavior.
- Retained separate game-specific native/compiler/framework identities, single bundled .NET 10 runtime, verified owner payloads and reversible Direct/MO2 output.

### Runtime and optimization
- Added G-Controller, an automatic native controller-input gate. Suppresses redundant neutral-stick events after eight seconds of inactivity and resumes normal input on meaningful input. Supports keyboard/mouse-only use and later controller connection; no extra polling or manual toggle. The bundled INI provides an emergency bypass.
- Updated G-Engine native runtime with corrected CET profiler compatibility, native observer-demand routing and safer trampoline identity admission.
- Improved 0-Engine OnAction routing: source-proven raw wildcard delivery, phase-local name/type demand, active-bucket fast returns and native Before/After demand integration. Unmatched or sleeping subscribers no longer require unnecessary fan-out.
- Removed the G-GC small-heap admission threshold and strengthened shared-provider structural and lifecycle checks.
- Corrected nested CET profiler timing accounting; retained the existing REDscript optimization library and generic-first generation.

### Application and output
- Fixed duplicate Analyze admission: first click locks immediately; initial capture verification runs off the UI thread.
- Fixed V portrait flashing so the background remains static.
- Fixed no-op generation: an already optimized stack reports no new work; missing/outdated G-Controller or framework support alone cannot create a pass. Real passes still include the verified controller DLL/INI; proven G-Engine replacements and explicitly admitted user opt-ins remain supported.
- Removed duplicated CET/GRSP report folders. Combined reports link to original owner reports and retain one shared frame chronology.
- Added readable per-archive optimization summaries beside the ZIP and explicit Cyberpunk v2.31 package/folder/launcher naming.
- Preserved reversible Direct/MO2 output, original-source protection, and one shared bundled .NET 10 runtime.

### Compatibility
- This release targets Cyberpunk 2077 **2.31**, CET **1.37.1**, RED4ext **1.30.0**, redscript **0.5.31** and a compatible installed 0-Engine.
- The separate CP2.50 package targets CET **1.38.1**, RED4ext **1.31.0 or 1.31.1**, redscript **0.5.32** and a compatible installed 0-Engine. CP2.51 is not included. Do not mix the two packages.
- Performance and compatible transformations depend on the installed collection and gameplay. Source refusals remain scoped; preserve original mods and disable an overlay if compilation or gameplay fails.

## v1.2.7 — First public release

Combined CET/REDscript profiling, optional PresentMon, Direct/MO2 workflows, source-aware generic and approved semantic generation, shared native/REDscript runtime support and reversible game-relative overlays. See [v1.2.7 release record](docs/distribution/RELEASE-v1.2.7.md).
