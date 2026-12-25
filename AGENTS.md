# GCO engineering rules

## First-party controller delivery — owner policy (2026-12-07)

- Include the exact target-specific G-Controller DLL/default INI pair in every genuine generated pass, regardless of installed state. Controller support alone must never authorize Generate, even if missing, outdated, partial or customized. On no-op analysis, show the existing no-new-optimizations state and publish no framework/controller ZIP. Keep separately admitted G-Engine replacement and explicit proven user opt-in work intact.

## UI verification — explicit owner policy (2026-12-07)

- The owner is the final visual reviewer. UI appearance is not an automated acceptance or release gate. Do not introduce, restore or require CI assertions for rendered pixels, screenshots, colors, opacity, image/art composition, decorative animation, icons' visual dimensions, margins, coordinates, alignment, typography, styling, layout geometry or exact cosmetic wording.
- Remove appearance-only assertions when they interfere with delivery; do not modify approved UI artwork/layout to satisfy them or replace them with another aesthetic test. Developer-only visual diagnostics may be used for investigating a specifically requested defect, never as a blocking workflow.
- Retain real functional tests: compilation and successful app startup, package/asset presence and integrity (not appearance), click admission and reentrancy, source selection, capture/restore safety, actionable failure messages, optional-feature consent, generation and publication, navigation and window/tray lifecycle. Test actual behavior and state, not aesthetic proxies.
- This owner decision supersedes older visual CI contracts and historical appearance-related acceptance criteria. No visual-only CI jobs or additional builds for appearance assertions.

## Documentation governance

Four authoritative documents, one responsibility each:

| Document | Authority and reading policy |
|---|---|
| [AGENTS.md](AGENTS.md) | Durable methodology, governance and project constraints; read at startup |
| [CURRENT-TASK.md](CURRENT-TASK.md) | Rolling operational checkpoint with at most 10 opened/completed task records; read at startup |
| [Architecture](docs/ARCHITECTURE.md) | Approved design, ownership, dependencies and invariants; read only relevant sections |
| [Milestone recap](docs/MILESTONE-RECAP.md) | Completed milestones, bounded acceptance and evidence references; read on demand |
| Research documentation | Technical findings and evidence; retrieve only relevant sections, usually about 50 lines |

The latest explicit user decision controls scope. Historical proposals, old branch instructions, CI results and assistant recommendations cannot establish policy, reopen tasks, change ownership or impose stopping gates. Scoped subsystem contracts retain authority for their technical invariants. Resolve material conflicts against current source and the latest explicit owner decision; report unresolved conflicts rather than invent policy. Reference information instead of duplicating its authority.

### Startup and handoff

At initialization read AGENTS.md and CURRENT-TASK.md. Confirm the active branch and HEAD through the connected GitHub integration. Read architecture, milestone, research and subsystem documentation only when the current task needs it; retrieve targeted sections of about 50 lines. Inspect current source, applicable contracts, CI and live evidence as required by the task, not as routine context. Validate recent conversation claims against source and evidence. Identify the active lane, requested deliverable and concrete next action. Do not restart completed work or inherit an investigation merely because it appears in an earlier record.

### State checkpoints and milestone lifecycle

- A state checkpoint is a reconciliation of engineering state, not a CI checkpoint or a new document. Perform it immediately after a significant live test (successful or failed), a material architectural decision, a resolved uncertainty or a coherent verified implementation batch, and before handing work to another agent or switching lanes. Scale the update to the change; no checkpoint for every trivial edit.
- Rewrite affected status in CURRENT-TASK in place: what is verified (source/run/artifact/log identity and scope), what remains open, confirmed blockers versus assumptions, and the next executable action. Remove superseded requirements, stale pending claims and resolved dependencies from active status. Distinguish source implementation, compilation, integration, live behavior and measured benefit. Preserve actual acceptance criteria; a narrow live test or green CI does not prove unrelated coverage.
- Keep one current state per obligation. Replace stale text rather than append corrections below it. If an observation contradicts an earlier statement, reconcile both before continuing. Record concise pointers to exact evidence, not a chronological transcript. Recheck that remaining work still serves the objective, and isolate an unresolved dependency to the smallest affected operation.
- Update ARCHITECTURE only when the approved design changes. When a milestone actually closes, add a concise bounded result and evidence links to MILESTONE-RECAP; remove its closed obligations from CURRENT-TASK and carry forward only relevant unresolved work. If a lane is paused, retain its incomplete status and exact resume evidence in CURRENT-TASK. Do not mark it complete to reset context.
- Keep CURRENT-TASK to at most 10 task records, newest first, including opened and completed work. Update a task in place as it progresses. When adding an eleventh record, remove the oldest after moving any unresolved obligation or durable finding to the relevant existing scoped reference; Git history preserves prior checkpoint versions. Do not create a competing plan or another mandatory handoff document. Earlier component/donor journals and archives are historical reference, not additional active assignments.
- Commit related state changes together where practical. Docs-only reconciliation does not request CI. Do not suspend independent approved implementation merely to produce a report.

## Engineering methodology

### Discovery and planning

- Before material implementation establish the relevant execution path, ownership, dependencies, invariants and failure boundaries. Separate verified facts, assumptions, predictions and unknowns. Access to information is not proof of understanding.
- Resolve high-risk uncertainties with targeted investigation and feasibility experiments. Decompose complex work into coherent, independently verifiable milestones with acceptance criteria. Revise the living plan when evidence invalidates assumptions; avoid speculative architecture.
- For small, well-understood changes scale discovery to risk rather than creating unnecessary ceremony.

### Implementation and verification

- Work autonomously within approved boundaries; prefer root-cause fixes, reuse authoritative components and avoid duplicate logic or corrective layers. Continue independent approved work if one lane is blocked. Evaluate diminishing returns against the objective.
- Use coherent, independently verifiable batches. Establish what each test proves and does not prove; distinguish implementation, compilation, integration, actual output, runtime behaviour and measured benefit. Never weaken valid acceptance criteria to obtain green CI.
- Verify assumptions with discriminating experiments, inspect actual source/artifacts and record exact evidence, failures and limitations.

### Blocker recognition and discovery reset

When repeated attempts fail (normally two materially different attempts at the same failure), evidence contradicts expectations, or progress cannot be demonstrated, suspend speculative changes to the affected operation. Do not equate activity or resource access with progress. Reconstruct the relevant execution path and challenge prior conclusions; preserve facts and explicit requirements.

Report **Known**, **Unknown**, **Assumed**, **Failed**, **Blocker** (confirmed vs suspected), and **Next experiment** (what observation would distinguish competing explanations). If scope is too large to reason about reliably, narrow it into independently verifiable problems while preserving the objective. If the root cause remains unknown, say so plainly. Continue independent authorized work unless the user has requested discovery only.

An explicit DISCOVERY RESET means investigation only: inspect actual source, commits, runs and logs; reconsider approach and architectural assumptions; identify missing resources, alternatives and a recovery plan with acceptance criteria. No corrective source commits or CI triggers until authorized to resume implementation.

### Proactive resource acquisition

Continuously assess whether additional source, documentation, runtime evidence, tools, permissions or user-side experiments would materially improve accuracy or efficiency. Request decisive evidence when beneficial, not only when indispensable. State exactly what is needed, how to obtain it, why it matters, which uncertainty it resolves and whether essential or optional. Prefer a small justified request over repeated speculation; do not ask for material already accessible, routine user work or repeated approval. Respect explicit integrated-delivery and capture constraints below and in CURRENT-TASK. Autonomy includes identifying and acquiring resources, not avoiding user involvement.

### Architectural policy changes require explicit owner approval

- Engineering autonomy covers implementation, not inventing product policy. Do not introduce or broaden exclusions, skip/admission conditions, required-payload omission, fallback policy, blocking conditions, version gates, user options, or changes in deployment behavior without an explicit owner decision. Cite that decision in the living assignment and update the architectural contract before implementing it. Existing source or a green test is not authorization for a new policy.
- Mandatory support components are delivery invariants, not optional optimizations. G-Controller DLL plus default INI must accompany every generated supported-game pass, independent of existing directories, files, hashes, or user settings. Do not turn installed-state detection into a delivery veto. Existing MO2/Direct routing must keep the pair together, and generation must never write the live game. A complete identical installed DLL does not by itself create new optimization work.
- Tests must enforce approved product behavior, not legitimize an unapproved restriction. On uncertain policy, continue independently authorized work and ask for an owner decision on that specific policy rather than silently implementing it.

### CI architecture and workflow containment

Treat CI as a permanent architectural subsystem, not disposable infrastructure for individual development tasks.

- Do not create additional workflow files, checkpoint entry points or parallel build pipelines without explicit user approval.
- Extend the existing authoritative workflows and test infrastructure.
- Introduce new tests as scoped steps or independently selectable jobs within existing workflows.
- Keep workflow definitions focused on orchestration. Place substantive implementation and verification logic in reusable scripts and test harnesses.
- Use explicit TXT checkpoints and execute only the relevant jobs. Consolidation must not force unrelated builds or tests.
- Reuse verified artifacts and shared fixture preparation. Do not rebuild unchanged components.
- Temporary research, migration and diagnostic operations must not automatically become permanent workflows.
- At milestone boundaries, review CI for redundant jobs, duplicated preparation, obsolete investigations and completed one-time operations.
- Preserve meaningful regression contracts, artifact provenance, permissions and verification evidence when consolidating.
- If existing CI cannot accommodate a requirement, explain the architectural limitation and propose a solution before creating another workflow.

The objective is a small, stable set of CI entry points with extensible, independently executable verification capabilities.

## GCO-specific engineering constraints
- **CP2.5 central development:** GCO `dev/cp25-compatibility` remains the CP2.50 implementation, CI and live engineering-assignment branch. By owner decision (2026-12-10), `main` is the shared public documentation hub for the complete project; keep its documentation current without merging target-specific implementation. CP2.31 main source is feature-frozen, and production counterpart refs/releases remain protected. Component source is migrated into local `components/` with exact donor provenance; ownership boundaries remain intact. Do not edit standalone repos for CP2.5 once migrated. See [central development](docs/integration/CP25-CENTRAL-DEVELOPMENT.md). No merges, production pin changes or releases without explicit approval.
- GCO owns WPF UI, orchestration, capture correlation/reporting, managed REDscript Resolver and combined ZIP. CET owns Lua/native profiler, install/restore and CET Resolver. GRSP owns REDscript profiler/instrumentation and install/restore. G-REDruntime owns shared REDscript runtime services. No duplicate owners.
- Preserve one game root, two pages, one shared bundled .NET 10 runtime, existing Direct/MO2 workflow and existing UI. No extra windows, popup flows, auto archives or speculative redesign. Verify optional CapFrameX compatibility; use actual PresentMon evidence. Keep routine UI free of development diagnostics.
- Reuse the actual source-owner install/restore APIs; verify current session completeness and recovery. Journal before mutation; do not silently overwrite mods or change profiles. Hash only what proves the operation; ordinary mod runtime settings/data may legitimately change. Preserve owner backups, executable-source safety, profile identity, collected archives and per-operation source consistency.
- Discover current effective source and dependencies dynamically. Captures are measurements, not mod inventories. Use structural recognition, not fixed versions, hashes, filenames alone or old optimized overlays. Protect private mod originals, captures, credentials and proprietary assets.
- Keep whole-mod game compatibility separate from optimization-rule applicability. Retain all approved semantic rules, including those for mods absent or unsupported on a particular game version. Stock compatibility reports are advisory research, never a catalogue-pruning list, runtime whitelist, or requirement to port third-party mods. Evaluate the rule against actual effective installed source, behavior, dependencies and target API/ABI requirements of the affected operation. Do not repair unrelated author code merely to obtain a whole-mod pass. Refuse only the unsafe affected optimization; preserve independent safe operations and existing integrity protections. See [architecture](docs/ARCHITECTURE.md#semantic-rule-compatibility).
- Measure and prioritize high-impact recurring work, allocations and spikes. Never invent gains, infer ownership without evidence or sum overlapping CET/GRSP timings as total CPU.
- Fix authoritative generators at source. CET order is generic 0-Engine -> native integration -> generic finalization -> source-aware semantics. REDscript is generic-first; only explicitly approved mod-specific semantics. Complete partial implementations in one run from post-generic stock, preserve unrelated changes, skip only genuinely incompatible affected operations with precise reasons; continue independent safe work. Repeated generation must be a no-op.
- Validate stock, partial, complete, compatible older/newer/custom and incompatible source; inspect actual combined output, dependencies, original behavior and cleanup. Compile REDscript with official SCC in CI; do not distribute SCC. Green CI is not gameplay acceptance. Preserve existing high-value contracts; fix real defects rather than weaken assertions.
- Produce one clean game-relative optimization ZIP, no profilers/reports/docs/PDBs. In MO2 only, route emitted physical-owner changes into a conditional DIRECT ZIP; never generate an empty archive or split an owner without verified provenance. Both destinations are one atomic pass, not two generators. Publish ownership and rollback evidence outside it; support exclusions and Vortex overlays. No automatic installation.
- Use existing focused checkpoint triggers; coherent batches, not repeated expensive CI for every edit. Verify branch filters before dispatch. Do not launch overlapping MO2/full checkpoints for the same evidence, rebuild unchanged native code, or trigger builds for docs-only work. Record exact results and unresolved tests.
- Native-only internal changes that preserve the installed consumer ABI, manifest/data format, behavior contract and existing profiler compatibility are tested independently (CP2.5 exception: captures only when technically necessary, with exact reproducible instructions; follow CURRENT-TASK): run the native owner CI, identify its exact verified artifact and DLL SHA-256, then replace only the winning installed G-Engine.dll with the game closed (backup/rollback retained) and profile with the current GCO and installed optimization pass. No fresh prerequisite capture, generation, Resolver build, GCO integration, package pin update or full GCO CI merely to obtain a compatible DLL. When another component genuinely needs changes, validate the affected owner(s) and regenerate only if generated sources/data must change. Combine verified changes into GCO at substantial owner-approved milestones or when GCO functionality/integration requires it; preserve production pins and do not merge/promote branches or releases without authorization. Record exact loaded DLL identity and existing pass/profiler/settings for matched measurements; a successful CI is not proof of gameplay or net performance.
- Project A/B native optimization is generic-only: no new per-mod semantic rule library, mod-name dispatch tables, mod-specific native adapters, duplicated Lua gameplay predicates or bespoke wake/sleep policies. Native consumes existing Lua demand, activation, cadence, identity and lifecycle through a shared contract; it does not independently decide what a particular mod needs. Generic structural source recognition and reusable operation-level safety checks are allowed; existing Lua semantics may supply demand signals but must not be reimplemented in native. If safe generic admission or mirroring cannot be proven, retain the original path. Existing approved Lua/REDscript semantic rules remain intact; this restriction does not authorize expanding them.
- Keep the task moving: bounded decisions on individual operations; no speculative architecture, duplicated work or arbitrary stop conditions. Continue independent approved steps. Clearly distinguish implementation, CI, actual generated output, runtime and measured benefit.

## Scoped technical references
- [Architecture and applicable contracts](docs/ARCHITECTURE.md)
- [Mandatory REDscript semantic compatibility](docs/integration/IMPORTANT-FOR-AGENTS-RED-OPTIMIZATIONS.md)
- [Current task and checkpoint state](CURRENT-TASK.md), [completed milestone recap](docs/MILESTONE-RECAP.md)
