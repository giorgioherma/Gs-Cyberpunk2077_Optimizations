# G's Cyberpunk 2077 Optimizer v1.2.8 — Cyberpunk 2077 v2.31

Final CP2.31 feature release. The portable ZIP is the exact successful [full integration build #1182](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/actions/runs/47934358196), without rebuilding or repackaging. CP2.31 development is frozen on main; CP2.5 optimization research continues independently.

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

## Verification and download identity

- Source: [06de536e0db694a2507cc37c91c7ada1cecc73c5](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/tree/06de536e0db694a2507cc37c91c7ada1cecc73c5)
- CI: #1182 GREEN 1/1; 394 installation/CLI/package contracts, actual packaged functional WPF checks, controller support-only admission/refusal, Direct/MO2 restore and real combined report checks passed.
- CET owner #2740 GREEN 6/6; G-Engine #133 GREEN 2/2; corrected CET native profiler #114.
- ZIP: `Gs-Cyberpunk2077_v2.31_Optimizer-v1.2.8-run1182-a1.zip` ([exact CI artifact](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/actions/runs/47934358196/artifacts/16111222299))
- SHA-256: `4f73ba400a8db14936bfd8135bee1b5eb66d78934b1d4647854a8734e0e0db03` — 92,901,719 bytes; independently checked 699 unique archive files, CRC and 26 distinct manifest path hashes.
- [Exact release provenance](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/blob/main/docs/distribution/release-v1.2.8.json) · [Changelog](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/blob/main/CHANGELOG.md)

## Observed performance (development capture)

In the owner's preceding integrated #1177 two-capture gameplay comparison, the optimized capture measured 47.9% less CET exclusive work per second, 33.1% less REDscript exclusive work per second and 62.1% lower positive Lua allocation rate. OnAction combined callback CPU cost per incoming event fell 69.8%; 47 of 78 sampled calls took the new no-fanout path. The workloads and controller usage differed, so these are observed differences, not guaranteed improvements, isolated patch effects or total CPU savings. The final #1182 fixes are CI-verified; a complete live repeat of this exact rebuilt controller binary and final no-op UI has not been supplied. Controller source behavior was exercised in prior live captures; the final manifest retains runtimeValidated=false.

Follow the included guide and keep original mods separate. This is owner-authorized distribution, not independent malware, licensing or universal gameplay certification.
