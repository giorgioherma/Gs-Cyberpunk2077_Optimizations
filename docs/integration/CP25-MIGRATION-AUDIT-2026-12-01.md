# Cyberpunk 2.5 migration — initial research checkpoint (2026-12-01)

> Dated CP2.50 engineering evidence. The [v1.2.8 change map](../distribution/CHANGES-v1.2.8.md) and [release record](../distribution/RELEASE-v1.2.8.md) describe the published state. Earlier pending work, branch policy and version references below describe the recorded checkpoint, not additional release requirements. [Original snapshot](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/blob/94f8c85a825aa9385e13ae4cb5a66279d5eb3ec8/docs/integration/CP25-MIGRATION-AUDIT-2026-12-01.md).

Historical initial audit (superseded for current status by [CURRENT-TASK](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/blob/94f8c85a825aa9385e13ae4cb5a66279d5eb3ec8/CURRENT-TASK.md) and [LATEST-WORK](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/blob/94f8c85a825aa9385e13ae4cb5a66279d5eb3ec8/docs/MILESTONE-RECAP.md)). This was a read-only audit, not a compatible GCO package. Branch dev/cp25-compatibility forked from main 471754d8c179f30ecc0a5b956be3831e386622ae. Production v1.2.7 and pins remain unchanged.

## Owner-supplied test fixture
Inspected locally, not redistributed or checked in. The archive has 252 entries, including nested downloads, extracted frameworks and seven CET test owners (105 mod Lua files; one gameplay REDscript file). No game executable, original game script bundle, or 0-Engine installation in the supplied archive. The owner reports a working 2.5 game. This is not a full legacy semantic migration corpus.

- CET 1.38.1 official ASI SHA-256: f0acdad154bd0033583e0f6e675ea18b4bdb60cda28133d792a4674e6d7f228a, matches the existing CP2.5 profiler packaging manifest pin exactly.
- redscript 0.5.32 nested archive scc.exe SHA-256: f7bf0a5a0986aec61d360ae79a3e957b8e21c0781309193a2a056c7bde0e90bc (already recognized by FrameworkPreflight for diagnostics); scc_lib.dll SHA-256: 114851d192ec815119bbfa2272da572bf026fea8e5c0a910a4c8ad84b877dc09; scripts.ini SHA-256: ea8281682d4130f872e1703b25aa989a823f136fa1d886077af24aedb08b0d4c.
- RED4ext 1.31.0 nested ZIP SHA-256: b9ae4351f547f90af58dfbf7445d45c55cd5ba24fbee27fb16fb5d91e9df621e (matches official release); extracted RED4ext.dll SHA-256: 58ddfe43766aa91249d11671b55a8323d5ec017f816d847affe4b6201dcd0709.
- ArchiveXL 1.28.0, TweakXL 1.12.0, Codeware 1.21.2 present. Presence is not independent load verification. RED4ext 1.31.1 also exists; preserve the supplied 1.31.0 fixture initially and consider later versions separately.

## Actual source blockers
- GCO [FrameworkPreflight](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/blob/471754d8c179f30ecc0a5b956be3831e386622ae/src/GTotalOptimizer.Core/FrameworkPreflight.cs) hard-gates game 2.31, CET 1.37.1, RED4ext 1.30.0, redscript 0.5.31. Compiler reporting knows 0.5.32, but acceptance verifies the 0.5.31 executable/library pair. Do not remove gates or authorize old payloads. Version-specific profile must bind framework identity, manager/restore contracts and exact payloads atomically. Preserve MO2 and direct handling.
- Existing [CP2.5 CET port workflow](https://github.com/giorgioherma/G-CET_Runtime_Profiler/blob/cyberpunk-2.5-cet-1.38.1/.github/workflows/cet-2.5-profiler-package.yml) pins native run 42437606920, source 8b7f743c3aa9874cc16c58b2efa4ce950f5b6a1f, DLL f06d00a684f57c93bcf90c9f8fbeb1c4ba56a9ada25904d98cee6a55621b370f. [Validation fixtures](https://github.com/giorgioherma/G-CET_Runtime_Profiler/tree/cyberpunk-2.5-cet-1.38.1/validation/CET-1.38.1) cover callbacks and Scheduler. Historical standalone port is not a drop-in replacement for the later GCO owner manager/Resolver; retain current orchestrator and schema contracts, compare instrumentation changes since fork.
- GRSP production pin [4df3d584](https://github.com/giorgioherma/GRSP-G-REDscript-Profiler/tree/4df3d5847795ab42b5e6d01b1fc3bbade2000976) is the migration donor, not standalone main. Preserve its GCO-specific explicit F11 completion and proxy attribution. It attaches bind-function (hash 777921665), InvokeStatic/InvokeVirtual opcode handlers, frame listener; dereferences FunctionInfo/SourceInfo/StackFrame/instruction layouts. Rust binding c44146c and manual bool frame ABI compatibility must be examined against updated SDK and actual 2.5 runtime. Address resolution alone does not prove ABI safety; do not load old DLL on 2.5. Preserve output schema and compare source attribution, counts, exclusive timing and frame boundaries with controlled fixture.
- [redscript 0.5.32 upstream change](https://github.com/jac3km4/redscript/pull/202): new script bundle table header; language/source migration likely smaller than native VM migration, not proof of full compatibility. Need actual 2.5 original script bundle and compiler integration test. [RED4ext 1.31.0](https://github.com/wopss/RED4ext/releases/tag/v1.31.0) changes minimum game version to 2.5; [SDK changes](https://github.com/wopss/RED4ext.SDK/commit/5246e65) affect layouts.
- G-Engine 2.31 descriptors, G-REDruntime plugin and native dependency pins must be explicitly ported/validated; never select 2.31 binaries for 2.5. Script-only fallback requires proven absence of mandatory native dependencies and complete source-level fallback; otherwise block generation.

## Local static callback experiment
All seven supplied CET owners have literal onUpdate and onDraw registrations (some refer to named functions). Counts are lexical candidates, not runtime measurement. No old CET primary identities directly match this seven-owner test sample; it is appropriate for profiler validation and new-mod discovery, not estimating preservation of the 111 CET semantic entries/72 identities.

| Owner | Lua files | Literal Observe/Before/After | Override |
|---|---:|---:|---:|
| arasaka_smart_knife | 1 | 3 | 3 |
| CyberAddItemMenu | 1 | 4 | 0 |
| emircbsk-CheatEngineTweak | 15 | 0 | 0 |
| Native Unleash Blackwall | 1 | 0 | 0 |
| NightCityUltimateToolkit | 1 | 2 | 0 |
| pinball_night_city | 75 | 2 | 1 |
| UltimateCyberpunkBattleSim-CET | 11 | 3 | 2 |

New candidate examples (not approved transformations): BattleSim init.lua dispatches battle/HUD/editor updates every frame; inspect actual demand and independent cleanup. Pinball init.lua executes multiple UI lanes before table-presence gate; preserve save/placement and world work. Toolkit init.lua acquires player each initialized update; investigate lifecycle and existing generic acquisition. CyberAddItemMenu already guards closed draw and delayed refresh; don't duplicate existing guards. No semantic modifications made; profile first.

## Ordered implementation
1. Compare production CET profiler source with port; build exact compatible owner payload on isolated branch only. Retain one capture, explicit F11, schema and transactional restore.
2. Port GRSP VM binding on isolated branch from production owner pin; confirm SDK types, layout, hashes, opcode handlers, listener and source attribution. Compile, then controlled actual game fixture (no 2.31 DLL).
3. Select complete version profiles in GCO, maintain preflight refusal on missing or incompatible payloads. Preserve existing UX and MO2 contracts. Keep source resolvers and 155 existing semantic rules intact.
4. Validate REDscript source output using supplied 0.5.32 pair and actual 2.5 game bundle; establish scheduler and native runtime compatibility separately. No production promotion.
5. Acquire updated/working legacy semantic targets and run validation-only report. Use this seven-owner fixture for new-source investigation, not overall compatibility extrapolation.
6. Batch one owner CI per meaningful native/REDscript change, one GCO integration CI once complete. No CI requested by this research checkpoint.

No runtime execution, compilation, new optimization pass, or gameplay compatibility claim. Local tooling lacked Windows/.NET/Rust game build environment; archive lacks live game executable/script bundle and legacy source corpus. No third-party mod files or game assets committed.
