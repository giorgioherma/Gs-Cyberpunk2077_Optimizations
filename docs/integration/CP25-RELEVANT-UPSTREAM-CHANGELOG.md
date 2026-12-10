# CP2.5 — upstream technical changelog for GCO

> Dated CP2.50 engineering evidence. The [v1.2.8 change map](../distribution/CHANGES-v1.2.8.md) and [release record](../distribution/RELEASE-v1.2.8.md) describe the published state. Earlier pending work, branch policy and version references below describe the recorded checkpoint, not additional release requirements. [Original snapshot](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/blob/94f8c85a825aa9385e13ae4cb5a66279d5eb3ec8/docs/integration/CP25-RELEVANT-UPSTREAM-CHANGELOG.md).

**Reviewed:** 2026-12-02. **Scope:** changes from the CP2.31 generation to the current CP2.5 framework generation that affect profiling, optimization, native ABI, compilation, source discovery, callbacks, lifecycle, input/UI, allocation or performance comparison. This is a filtered, paraphrased changelog and engineering reference, not a new task plan, a release announcement or a package admission policy. Links lead to the upstream notes/source comparisons. Cosmetic changes, quests, translations and unrelated platform fixes are omitted.

## 1. Critical changes

| Priority | Upstream change | GCO consequence |
|---|---|---|
| P0 | Game 2.5 changes native function, RTTI, stack-frame and engine layouts. | Revalidate exact native identity, calling conventions and offsets; no 2.31 binary or dispatch descriptor reuse. |
| P0 | CET 1.38 introduces deferred hook registration to avoid a Lua/worker lock inversion. | G-Engine attachment cannot assume registration is synchronous. Preserve pending registrations, ordering, lock order, wake state, clear/reload and fallback. |
| P0 | In-game mod.io script reload is now possible; RED4ext redirects base-blob reloads to compiled community scripts. | Script environment changes within one process are a real lifecycle boundary. Verify capture attribution, RTTI/handle caches, hook attachment and output ownership across reloads. |
| P0 | redscript 0.5.32 handles the extra CP2.5 definition-record table. | Use the official compiler pair for the selected target; preserve vanilla cache, do not infer game identity from a compiled blob's flags. |
| P1 | RED4ext 1.31.1 corrects compiler command-line handling and non-ANSI paths. | Existing 1.31.0 target pin warrants a separate compatibility test of 1.31.1, not a silent version change. |
| P1 | Codeware, ArchiveXL and TweakXL already received upstream performance/stability fixes. | Remeasure hot paths on current framework releases rather than treating historical measurements as current. |
| P1 | Mod Settings now spreads row creation across frames, limits search results and cleans up dead listeners. | Do not duplicate its own new performance work; preserve settings callbacks and new input/value types. |
| P1 | RedFunctions supports version-specific script/resource providers. | Effective source discovery and SCC dependency closure must match the selected game version, including external script roots. |

## 2. Cyberpunk 2077 — 2.31 → 2.5

**2.5 PC release:** 22 October 2026. [Official patch notes, 21 Oct](https://www.cyberpunk.net/en/news/52120/check-out-whats-coming-to-night-city-in-the-edgerunners-2-update-for-cyberpunk-2077) · [Release announcement, 22 Oct](https://www.cyberpunk.net/en/news/52125/cyberpunk-2077s-edgerunners-2-update-2-5-is-out-now).

Relevant published changes:

- Integrated mod.io browser and installation mechanism. It introduces another possible source/deployment lifecycle alongside existing loose files and REDmod.
- Dual-wielding introduces new weapon/perk states; check existing combat, weapon, action and equipment assumptions rather than extending old predicates mechanically.
- Hand cyberware appearance customization introduces additional equipment/appearance paths. Relevant to appearance, attachment and cyberware-dependent rules, not a reason to rewrite them without evidence.
- Save menu groups playthroughs and identifies modded saves; stash inventory filtering changed. Existing menu, inventory, load and session hooks merit source review.
- Scanning/tagging input and third-person camera settings fixes may alter existing observer workloads and input behavior.
- PC render comparison changed: FSR 3 upscaling removed; FSR 2.1, FSR 4 and FSR 3.1 frame generation retained. DLSS 4.5 adds dynamic/up-to-6x frame generation; FSR Anti-Lag 2 setting added. General performance improvements include ray tracing.
- Compare generated/displayed frames separately from game-rendered frames; record frame-generation, upscaling, RT and driver settings. No cross-version FPS or allocation gain is attributable solely to GCO.

**Source-level evidence, separate from publisher notes:** the exact game file-version mapping used by the project is 3.0.88.46235; the existing CP2.5 staging pin and verified private bundle are authoritative for our target. CDPR's consumer notes do not enumerate internal ABI changes. The CET/RED4ext/redscript comparisons below establish specific internal changes. Do not infer changed method semantics, VM cost, GC cost or native offsets from consumer-facing notes alone.

## 3. Cyber Engine Tweaks (CET)

Baseline **1.37.1**, target **1.38.1**.

| Release | Date | Relevant changes |
|---|---|---|
| [1.38.0](https://github.com/maximegmd/CyberEngineTweaks/releases/tag/v1.38.0) | 2026-10-22 | CP2.5 support replaces earlier-game support; updated SDK and engine layouts; runtime hook-registration deadlock fixed; abstract class construction returns nil instead of crashing; ImGui docking and overlay-scoped input; TiltedCore 0.2.9, mimalloc 2.2.4, xmake 3.1. |
| [1.38.1](https://github.com/maximegmd/CyberEngineTweaks/releases/tag/v1.38.1) | 2026-10-26 | SDK and RTTIHelper corrections ([PR 1074](https://github.com/maximegmd/CyberEngineTweaks/pull/1074)). |

[Actual full source delta 1.37.1 → 1.38.1](https://github.com/maximegmd/CyberEngineTweaks/compare/v1.37.1...v1.38.1) — technical details independently inspected:

- `FunctionOverride::Override` attempts the function lock without blocking. When busy (or earlier work is pending), it queues a registration under a separate pending lock. `ApplyPendingOverrides` drains it when the lock becomes available, before dispatching ordinary onUpdate callbacks. Clear removes queued work. Native demand attachment must handle registration that is not yet materialized, including cancellation/reload.
- New SDK accessors replace direct array-storage members in function argument and RTTI lookup paths. RTTI interfaces use `rtti::IType`/new enum namespace. The SDK submodule changes from `a0776d41359fe1ba01705fd97835018c56aee69b` to `5246e659d783e5834cc08a90e56c8932c9ed3449`. Do not port old struct offsets by arithmetic.
- TweakDB load hook changes from a two-argument to a three-argument signature (additional bool). Preserve original argument forwarding. Lua conversion now checks a null result before dereferencing a strong handle.
- The allocator/build dependency update is a potential baseline confounder, not proven reduction of LuaJIT GC. Retain the actual OpenResty parser dialect validated by checkpoint #11; no new native per-mod optimization library.

**GCO impact:** revalidate profiler frame boundary and before/after dispatch identity against both official 1.38.1 and matched profiler binary; retain stock argument marshalling and fallback. Test deferred registration, exact attachment, mixed chains, sleep/wake, clear/reload, lifetime and shutdown. Existing owner artifacts are not proof of G-Engine ABI parity.

**Reported issues (not confirmed on our stack, not release notes):** [CET #1076](https://github.com/maximegmd/CyberEngineTweaks/issues/1076) describes a second TranslateBytecode invocation and Lua global loss after a script reload; [#1077](https://github.com/maximegmd/CyberEngineTweaks/issues/1077) describes in-game mod enable/install hangs; [#1085](https://github.com/maximegmd/CyberEngineTweaks/issues/1085) describes shutdown failure. Use these only as targeted regression scenarios, not as established universal defects or an excuse to suppress callbacks.

## 4. RED4ext and SDK

Baseline **1.30.0**, project target **1.31.0**; **1.31.1** is a published follow-up, not yet admitted by GCO.

| Release | Date | Relevant changes |
|---|---|---|
| [1.31.0](https://github.com/wopss/RED4ext/releases/tag/v1.31.0) | 2026-10-24 | CP2.5 minimum; support for coexistence of official in-game mods with redscript. |
| [1.31.1](https://github.com/wopss/RED4ext/releases/tag/v1.31.1) | 2026-11-11 | Corrected script compiler CLI arguments; UTF-8 path conversion avoids potential crashes on paths not representable in the ANSI code page. |

[1.30.0 → 1.31.0 source comparison](https://github.com/wopss/RED4ext/compare/v1.30.0...v1.31.0) · [Patch compatibility PR 154](https://github.com/wopss/RED4ext/pull/154).

- New `LoadScriptBlob` hook redirects a request for the original base script blob to the compiled modded blob when present. mod.io's filename matching still receives the original path; other script blobs continue normally. Without this behavior a reload could discard SCC-generated community code.
- SDK changes include DynArray handling; RED4ext 1.31.0 pins SDK commit `0f5eba42a4cf3a1161ad3de0b4ed6f1901ec169e` instead of SDK tag 1.0.0. CET has its own exact SDK pin. Do not conflate the two.
- The loader version and matching SDK source revision are distinct from game executable identity. Check every ABI used by GRSP and G-Engine.

**GCO impact:** owner restore/recovery must retain the real framework baseline; startup success does not prove script reload safety. Test non-ASCII Direct/MO2 paths and loader 1.31.1 separately before any supported-profile change. Use existing recovery and capture ownership mechanisms.

## 5. redscript / SCC

Baseline **0.5.31** → [**0.5.32**](https://github.com/jac3km4/redscript/releases/tag/v0.5.32), 2026-10-22.

[Actual bundle change PR 202](https://github.com/jac3km4/redscript/pull/202) · [Full comparison](https://github.com/jac3km4/redscript/compare/v0.5.31...v0.5.32).

- Same bundle version 14; flag 0x2 advertises a seventh table descriptor after the regular 104-byte header. The additional descriptor is 12 bytes and points to one 12-byte record per definition.
- 0.5.32 decodes/skips the extra descriptor and uses the existing definition offsets; it does not emit the extra table when writing the compiled result, and clears the corresponding flag. Upstream adds a round-trip regression fixture for the new layout.
- This is a format compatibility change, not a documented runtime optimization or guarantee that historical mod source still compiles.

**Already proved:** official SCC 0.5.32 compiled the private CP2.5 vanilla fixture and standalone REDruntime in [46835748357](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/actions/runs/46835748357). [Semantic checkpoint #12](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/actions/runs/46937490233) compiled seven pristine/composed owner groups; six other owner groups and the combined stack lack a passing stock dependency baseline. Preserve this distinction. Neither compiler-header tests nor green diagnostic jobs prove full-stack compilation.

## 6. Core script/resource frameworks

These are the public author release lines from the last pre-2.5 release through the current project research pins. The pins are for source-compiler research, not a declaration of complete native/runtime compatibility.

### Codeware — 1.20.6 → 1.21.6

[Release history](https://github.com/psiberx/cp2077-codeware/releases) · [1.20.6 → 1.21.6 comparison](https://github.com/psiberx/cp2077-codeware/compare/v1.20.6...v1.21.6).

| Version / date | Selected changes |
|---|---|
| [1.21.0](https://github.com/psiberx/cp2077-codeware/releases/tag/v1.21.0), Oct 25 | CP2.5 compatibility. |
| [1.21.1](https://github.com/psiberx/cp2077-codeware/releases/tag/v1.21.1), Oct 25 | Streaming-sector version handling and scripted ink-widget event propagation corrected. |
| [1.21.2](https://github.com/psiberx/cp2077-codeware/releases/tag/v1.21.2), Oct 28 | Cooked world node handling and native inkWidgetLibraryResource correction. |
| [1.21.3](https://github.com/psiberx/cp2077-codeware/releases/tag/v1.21.3), Nov 12 | General stability/performance improvements; no quantified gains specified. |
| [1.21.4](https://github.com/psiberx/cp2077-codeware/releases/tag/v1.21.4), Nov 13 | Community/population spawner resolution corrected. |
| [1.21.5](https://github.com/psiberx/cp2077-codeware/releases/tag/v1.21.5) / [1.21.6](https://github.com/psiberx/cp2077-codeware/releases/tag/v1.21.6), Nov 26–27 | Entity/Extract crash fixes. |

**GCO impact:** shared player/entity lifecycle, session callback consumers, streaming population queries, UI events and widget caches. Do not skip entity extraction or assume old spawner behavior.

### ArchiveXL — 1.27.5 → 1.28.13

[Release history](https://github.com/psiberx/cp2077-archive-xl/releases) · [Full comparison](https://github.com/psiberx/cp2077-archive-xl/compare/v1.27.5...v1.28.13).

| Version / date | Selected changes |
|---|---|
| [1.28.0](https://github.com/psiberx/cp2077-archive-xl/releases/tag/v1.28.0), Oct 25 | CP2.5 support; entity-resource patching crash fix. |
| [1.28.1](https://github.com/psiberx/cp2077-archive-xl/releases/tag/v1.28.1)–[1.28.5](https://github.com/psiberx/cp2077-archive-xl/releases/tag/v1.28.5), Oct 27–29 | Cooked world-node support, instanced-node mutations, character appearance state, mesh/material handling fixes. |
| [1.28.7](https://github.com/psiberx/cp2077-archive-xl/releases/tag/v1.28.7), Nov 12 | General stability/performance improvements; dynamic arm appearance corrected. |
| [1.28.8](https://github.com/psiberx/cp2077-archive-xl/releases/tag/v1.28.8), Nov 13 | Cooked mappin generation corrected. |
| [1.28.9](https://github.com/psiberx/cp2077-archive-xl/releases/tag/v1.28.9), Nov 22 | Potential customization-menu deadlock corrected. |
| [1.28.10](https://github.com/psiberx/cp2077-archive-xl/releases/tag/v1.28.10)–[1.28.13](https://github.com/psiberx/cp2077-archive-xl/releases/tag/v1.28.13), Nov 23–25 | Item despawn, garment mesh load and garment appearance preparation crash fixes. |

**GCO impact:** resource lifetimes, mappin caches, streaming, appearance ownership and load/despawn behavior; compare current resource-driven spikes before reusing earlier optimization priorities.

### TweakXL — 1.11.5 → 1.12.2

[Full comparison](https://github.com/psiberx/cp2077-tweak-xl/compare/v1.11.5...v1.12.2).

- [1.12.0](https://github.com/psiberx/cp2077-tweak-xl/releases/tag/v1.12.0), Oct 25: CP2.5 compatibility.
- [1.12.1](https://github.com/psiberx/cp2077-tweak-xl/releases/tag/v1.12.1), Nov 12: stability/performance improvement without quantitative details.
- [1.12.2](https://github.com/psiberx/cp2077-tweak-xl/releases/tag/v1.12.2), Nov 13: corrected game-version detection.

**GCO impact:** version-specific tweak/resource admission, TweakDB cache assumptions and startup/reload behavior. No documented performance number to claim.

## 7. Settings, input and optional script providers

### Mod Settings — 0.2.21 → 0.2.38

[Author release history](https://github.com/jackhumbert/mod_settings/releases) · [Full comparison](https://github.com/jackhumbert/mod_settings/compare/v0.2.21...v0.2.38). Selected relevant changes:

- [0.2.22](https://github.com/jackhumbert/mod_settings/releases/tag/v0.2.22), Oct 25: 2.5 menus/resources and registration updated; separate 2.31 build; settings reset and preservation of user.ini improved.
- [0.2.23](https://github.com/jackhumbert/mod_settings/releases/tag/v0.2.23)–[0.2.28](https://github.com/jackhumbert/mod_settings/releases/tag/v0.2.28), Oct 25–28: key-binding overrides, registration/notification deadlocks, preservation of settings when a later script environment contains no mods, menu lifecycle, saved settings delivery to ScriptableServices.
- [0.2.29](https://github.com/jackhumbert/mod_settings/releases/tag/v0.2.29)–[0.2.35](https://github.com/jackhumbert/mod_settings/releases/tag/v0.2.35), Nov 9–25: dependency handling, key warning logged once, C++ enum settings, no notification on unchanged Back, menu entry registration during load, cross-mod search and module-qualified dependency classes.
- [0.2.36](https://github.com/jackhumbert/mod_settings/releases/tag/v0.2.36), Nov 27: row creation distributed across frames, bounded search results, dead listener pruning. **Direct optimization relevance.**
- [0.2.38](https://github.com/jackhumbert/mod_settings/releases/tag/v0.2.38), Nov 29: String settings and input handling; Uint32 slider support; undo resets dirty-state controls correctly.
- Current author requirements: RED4ext 1.31.0+, ArchiveXL 1.28.0+, redscript 0.5.32+.

**GCO impact:** keep event registration, listener cleanup, saved settings, type-dependent input and menu visibility behavior intact. Existing menu dormancy and settings-cache operations must recognize already optimized author paths.

### Input Loader — 0.2.3 → 0.2.6

[Source/release history](https://github.com/jackhumbert/cyberpunk2077-input-loader/releases).

- [0.2.4](https://github.com/jackhumbert/cyberpunk2077-input-loader/releases/tag/v0.2.4), Oct 25: recognizes 2.5 vanilla input XML; no bundled vanilla copies; first-launch plugin-time merging; stale cache guard; action-specific hold/multitap/repeat/toggle/acceptedEvents merge handling.
- [0.2.5](https://github.com/jackhumbert/cyberpunk2077-input-loader/releases/tag/v0.2.5), Oct 25: Vortex-compatible packaging layout.
- [0.2.6](https://github.com/jackhumbert/cyberpunk2077-input-loader/releases/tag/v0.2.6), Oct 26: merge failure no longer prevents startup. Requires RED4ext 1.31.0+.

**GCO impact:** preserve actual effective input files and action semantics; don't infer unchanged action IDs, startup order or input state from historical input definitions.

### PhotoMode-EX / In-World Navigation

- [PhotoMode-EX 1.5.0](https://github.com/psiberx/cp2077-photomode-ex/releases/tag/v1.5.0), Oct 30: author CP2.5 compatibility update. No more granular performance or API claims in that release note.
- [In-World Navigation 0.2.4](https://github.com/jackhumbert/in_world_navigation/releases/tag/v0.2.4), Nov 29: same framework minimums as Mod Settings; old localization packages replacing its script may reintroduce obsolete source. Most changes are cosmetic/localization, omitted here. Relevant to effective-source ownership and conditional provider compilation.
- Both are already pinned as optional source inputs in the project's provider manifest. Do not treat either as a mandatory dependency on every installation.

### Redscript Configuration Framework / RedFunctions / AudioXL

These are relevant to the six currently blocked SCC owner groups. **Evidence limited to public indexed author Nexus notes**; direct changelog page retrieval was unavailable in this review. Exact original 2.5 script packages still missing. Do not mark the dependency closure verified.

| Framework | Relevant upstream evidence |
|---|---|
| [Redscript Configuration Framework 3.2.4](https://www.nexusmods.com/cyberpunk2077/mods/30726) | Advertises both game versions. The current line replaces RedData/RedFileSystem with RedFunctions and renames its input plugin from DVRCFInput to RedRCFInput; saved settings retained. Prior project evidence records 0.14.2+ requirement for 3.2.4. Old historical provider files cannot be assumed interchangeable. |
| [RedFunctions 0.19.1](https://www.nexusmods.com/cyberpunk2077/mods/32312) | 0.18 adds game-version-dependent archive/tweak mounting; author documents version-specific provider paths, and conditional import/declaration handling. 0.19.1 updates RedRequire optional-dependency diagnostics. This matters for dynamic effective-source discovery and compiler fixture construction. |
| [AudioXL](https://www.nexusmods.com/cyberpunk2077/mods/33442) | Author notes 0.9.0 support for both game versions; earlier 0.1.2 changed address resolution from hardcoded offsets to RED4ext address hashes; version-specific audio banks and RedConsole requirement documented. RedLogger optional. Preserve audio event and asset lifecycle; exact latest package version not independently retrieved. |
| [Browser Extension](https://www.nexusmods.com/cyberpunk2077/mods/10038) | Needed by supplied GigCore source; exact 2.5 release changelog and runtime compatibility unverified. No compatibility claim. |

### Other relevant framework leads

- [Native Settings UI](https://www.nexusmods.com/cyberpunk2077/mods/3518) and [Side Menu Add-on](https://www.nexusmods.com/cyberpunk2077/mods/16218): relevant to CET UI callback/dormancy. Indexed notes advertise a 2.5 update to the add-on; exact authoritative Native Settings 1.97 delta not established. Do not substitute similarly named GitHub project releases.
- [Audioware](https://www.nexusmods.com/cyberpunk2077/mods/12001?tab=logs): indexed author changelog reports 2.5 support and replacing busy-spinning with yielding on shutdown. Exact release mapping and package bytes not independently retrieved; treat as regression lead only, not a verified optimization comparison.
- [Official REDmod tooling](https://www.cyberpunk.net/en/modding-support): no independently verified new technical REDmod changelog in this review. Official mod.io integration is distinct from loose files and REDmod. No blanket assertion that every new mod source is already discoverable by GCO.

## 8. Practical relevance to existing GCO work

- **Native migration:** highest-risk boundary is CET deferred registration + SDK/RTTI/frame ABI, not a new semantic library. Compare the exact binaries, source revisions and lifecycle transitions. Keep native optional until actual capability proof.
- **REDscript:** fix stock provider closure before evaluating composed output. For version-mounted providers, inventory only active paths and respect conditional imports. Never compile a union of mutually exclusive variants.
- **CET/REDscript semantics:** first identify upstream improvements already present; preserve author scheduling, dirty flags, callback registration, direct-field semantics and existing caches. Current-source proofs and measurements control generator eligibility.
- **Capture/install/recovery:** script reload and mod.io enable/disable introduce a lifecycle concern; unsupported reload must not silently contaminate a capture or invalidate original-byte restore. No new required capture or new UI is authorized by this document.
- **Measurement:** upstream allocator/render/framework changes mean old 2.31 allocations, callback rates and frame-time numbers are evidence of the old stack only. Record versions, source winners and graphics/FG state before comparing. No claimed performance improvement from changelog alone.

Related project evidence: [package staging pins](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/blob/94f8c85a825aa9385e13ae4cb5a66279d5eb3ec8/integrations/three-profiler-test/Cet-PackagePins.psd1), [source-provider release pins](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/blob/94f8c85a825aa9385e13ae4cb5a66279d5eb3ec8/integrations/cp25/ScriptProviderReleasePins.json), [current semantic migration checklist](CP25-SEMANTIC-NEXUS-PORTS.md), [latest verification](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/blob/94f8c85a825aa9385e13ae4cb5a66279d5eb3ec8/docs/MILESTONE-RECAP.md). Public author release notes and source comparisons were reviewed on 2026-12-02; unresolved Nexus notes are explicitly bounded above. All implementation and package gates remain governed by CURRENT-TASK and AGENTS. No source, pin, workflow or production change is made by this research.


## 9. Collection migration risk reference (2026-12-08)

This supplementary section applies the documented changes to the owner's whole installed collection, independent of GCO optimization eligibility. It is not a compatibility verdict or a second task plan; [CURRENT-TASK](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/blob/94f8c85a825aa9385e13ae4cb5a66279d5eb3ec8/CURRENT-TASK.md) owns the local assessment plan, acceptance and open work. Original technical changelog above deliberately excluded many cosmetic/content changes. Full paired vanilla archive/resource and TweakDB comparison is not yet available. Predictions below are triage hypotheses, not evidence that a specific mod works or breaks.

### Category risk and discriminating evidence

| Category | Predicted risk (before scan) | Reason and useful check |
|---|---|---|
| Standalone textures/recolors | Low | Little direct ABI dependence. Compare resource key, material/texture type and referenced assets; check changed vanilla overrides and render/resource format. |
| Hair/eyes/makeup/tattoos | Low to medium | Appearance/material/slot dependencies; ArchiveXL appearance changes and character customization. Verify exact references and overrides, not just file type. |
| Player body/mesh/rig and cyberware | Low to medium, higher for hand/equipment replacements | New hand cyberware customization; garment/appearance paths. Compare body/rig/mesh and attachment resources, appearance and equipment definitions. |
| Clothing collections and refits | Low to medium | Independent items often less exposed than vanilla equipment replacement. ArchiveXL 1.28.x garment/mesh/appearance fixes; inspect dependencies, item records, garment/appearance targets and body framework. |
| Virtual Atelier shops | Low to medium | Target Atelier/Codeware/etc. version and item definitions. Verify required provider APIs and valid records. |
| Standalone car collections | Low to medium | Vehicle entity/appearance/mesh references and TweakDB records; independent content vs replaced vanilla records. |
| Car handling | Medium | Record/property and default-value changes can invalidate assumptions or undo new behavior; compare relevant baseline records and patches. |
| Car distribution / traffic / NPC population | Medium to high | Codeware 1.21.4 spawner correction and world/population dependencies. Check actual changed records, spawn lists and sector/community references. Framework fixes do not prove the base population data changed. |
| Apartments / interiors / added locations | Medium to high for replaced vanilla sectors | ArchiveXL/Codeware cooked/instanced world-node handling and mappins; additive new entities generally less exposed than entire vanilla sector replacement. Compare sector/resource overlap, references, load order and changed content. A working old sector may silently erase new content. |
| NPC appearance/equipment | Medium | Entity/appearance state, community/spawner and equipment changes; check vanilla reference and garment/cyberware assumptions. |
| Weather/lighting/rendering | Medium | Documented rendering/upscaler changes plus environment resources; compare resource overrides and renderer-dependent code. |
| Inventory/HUD/menu/photomode | High for altered UI hooks | Stash filtering, save menu changes, framework/menu/event lifecycle. Compare widget resources, script types, hooks and target framework support. |
| Combat, weapons, mechanics | Variable; high for weapon/perk/equipment/input state | Dual-wielding, equipment and cyberware introduce new states; scan affected methods, enum/record usage, control-flow assumptions and dependencies. |
| Gameplay fixes / new mechanics | Variable | Independent additions may survive; old replacement of vanilla behavior can undo new fixes even when SCC passes. Review exact affected function and original fix purpose against actual upstream changes. |
| Camera/input/scanning | Higher review priority | Published camera, scanning/tagging and input changes; Input Loader version-specific vanilla XML and merge behavior. Compare actual action IDs, input XML, methods and state handling. |
| Native DLL/ASI | High | Confirmed ABI/layout changes. Check actual target build/support and SDK/loader/dependencies; never blanket-admit on file extension or successful compilation of adjacent scripts. |

### Coverage boundary

Existing evidence is strongest for native ABI, reflected RTTI/class/method/property/enum changes, source compilation and framework releases; use these in local scans. The paired RTTI tools recognize bounded lexical/reflected candidates, not arbitrary dynamic Lua or full runtime behavior. The remaining major gaps are vanilla resource content/path comparison, TweakDB record/property/default changes, internal archive load precedence, streaming-sector overlap, actual effective version-specific dependency closure and behavioral changes. Resource indexes and targeted comparison should avoid bulk extraction; their coverage and reader support must be demonstrated first. A resource name/hash match does not establish identical content; compression differences do not establish changed gameplay. Asset-only does not mean compatible. No percentages of the owner's collection can be inferred from these category predictions.

Owner has working CP2.31 and CP2.5 game roots plus Vortex staging on the same disk. These are authoritative local inputs subject to identity/provenance checks; the exact paths, clean vanilla baselines and resource reader have not yet been verified. No modification, upload or runtime experiment is authorized. See the living assignment for local execution and reporting.
