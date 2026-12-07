# Changelog

## v1.2.8 — Cyberpunk 2077 v2.31 (2026-12-08)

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
- CP2.5 development is separate and is not included in this release.
- Performance and compatible transformations depend on the installed collection and gameplay. Source refusals remain scoped; preserve original mods and disable an overlay if compilation or gameplay fails.

## v1.2.7 — First public release

Combined CET/REDscript profiling, optional PresentMon, Direct/MO2 workflows, source-aware generic and approved semantic generation, shared native/REDscript runtime support and reversible game-relative overlays. See [v1.2.7 release record](docs/distribution/RELEASE-v1.2.7.md).
