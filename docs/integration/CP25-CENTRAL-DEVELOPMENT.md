# Central CP2.5 development and source migration

> **Owner policy (2026-12-31):** Historical administrative instructions below are superseded by AGENTS.md. Record completion once per assignment in CURRENT-TASK.md (10–15 lines maximum): assignment/status, changes, validation, deliverables and remaining blockers or unverified behavior. No intermediate checkpoints or duplicate logs. All other documentation updates require explicit owner authorization. Historical task, branch, CI dispatch and handoff instructions do not authorize execution. Preserve applicable technical and safety contracts.

**Decision (2026-12-02):** GCO `dev/cp25-compatibility` is the single active source, CI, packaging, architecture and documentation branch for Cyberpunk 2.5. GCO 1.2.7 / Cyberpunk 2.31 and its production component counterparts are frozen: do not edit main, release tags, production refs, workflows, pins or published artifacts. No merges or promotions into the frozen line.

Component ownership remains a code boundary, not a requirement to develop in separate repositories. Import the verified donor sources once into `components/cet` (including G-Engine under native-static-locations), `components/grsp` and `components/redruntime`. Keep source-owned managers, generators, existing API boundaries and tests. The GCO REDscript Resolver stays in its existing src directory. Do not fork a second generator/manager or create parallel implementations.

- [Immutable donor manifest](../../integrations/cp25/ComponentSourceImports.json) records exact source commits. ImportedSourceLedger.json is written only after all donor blobs are verified, preserving per-file SHA-256, Git blob identity and executable modes. Existing 2.31 profiler DLL in the CET donor is excluded. No private game/source bundles, SCC, raw captures or credentials are imported. Historical workflows and task files are archived under docs/reference/cp25-donors, inactive. Other donor documentation is retained for technical reference; all new active documentation is maintained in GCO.
- One-time source import verified complete: [CI 46825760437](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/actions/runs/46825760437), commit `43aa2c41580844f8f7bfa243797e53eb0b03154a`, 670 exact staged files; ledger `integrations/cp25/ImportedSourceLedger.json`. The import workflow and checkpoint were retired on 2026-12-04; historical proof remains immutable. Never refresh snapshots over local changes.
- Three CP2.5 development entry points exclusively; see the checkpoint table below. Preserve all nine inherited CP2.31 workflows unchanged. No native rebuild for source migration itself.
- Historical successful standalone native CI artifacts remain valid candidates for unchanged generating source. Their original run/source/hash provenance is immutable; subsequent central native builds must attest GCO commit and component path. Verify actual binary and compatible manager, not just archive identity. Adapt the existing package pipeline to consume local component sources and correct artifacts; never fall back to Current/2.31. Do not mark the integrated package ready until actual validation passes.
- [AGENTS.md](../../AGENTS.md) governs startup and milestone lifecycle. CURRENT-TASK.md is the sole living assignment and current checkpoint, ARCHITECTURE.md the design, and [MILESTONE-RECAP.md](../MILESTONE-RECAP.md) completed milestones. Reconcile active state in place at material checkpoints; Git retains historical versions. New active work remains here, not in standalone repositories. No rolling journal or competing plans.
- Intermediate captures are permitted only when they resolve a specific live-only question. Specify exact artifact/setup, actions, timing, expected evidence, pass/fail criteria, returned files and why existing evidence/CI is insufficient. No arbitrary capture requests; integrated package remains the primary deliverable.


## Verified central relocation

- Source import: 670/670 staged files, CI 46825760437, commit `43aa2c41580844f8f7bfa243797e53eb0b03154a`.
- G-Engine Linux core: CI 46826041650 GREEN (4 Python, 12 Lua, 8 CTest, spatial fixture). REDruntime: CI 46826041720 GREEN (13 source tests and framework staging). GRSP: CI 46826225394 GREEN (24 source contracts, native job skipped). CET native rebuild intentionally not requested; previous exact artifact remains candidate.
- The inherited production build refuses CP2.5 before old `Current` pins can be selected. This is a temporary package-admission gate, not a second installer. Adapt existing build to local sources and target-specific pins before enabling the integrated milestone.
- GCO main and donor HEADs rechecked unchanged. Freeze is a development policy and branch isolation; administrative GitHub branch-protection changes are not part of this migration.

Independent `.ci/checkpoints/cp25-profiler-inputs.txt` verifies exact historical native ZIPs, DLL bytes, staged manifests and actual Windows owner lifecycle without rebuilding native. `.ci/checkpoints/cp25-scc-fixture.txt` checks private cache and public official SCC 0.5.32 inputs separately. The existing private repository is accessible; its prior fixture is not the 2.5 cache. The project resource `cache.zip` contains the exact required vanilla bytes, which must stay private.

Owner lifecycle run 46829383261 GREEN; both actual owner managers and CET Resolver compile under .NET 10. Exact original/native byte and strict F11 contracts passed on an inert fixture. Actual Windows SCC checkpoint now stages a minimal private fixture at `Compiler_2.5/CP25-private-SCC-fixture.zip` in the authorized private source repository, downloads exact official compiler, executes existing proof for supplied source and standalone REDruntime, and deletes raw logs/private sources. No public private-source assets; no gameplay or full-stack claim. Trigger only after fixture transfer.

User supplied exact private fixture at commit `ec8d09d6922ab5097503da4067c4ad5af975f16c`; transfer blocker resolved by Git blob equality, archive/member checks remain required in CI. Private fixture is read-only and pinned.

## 2026-12-02 — Actual Windows SCC 0.5.32 proof GREEN

[CI 46835748357](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/actions/runs/46835748357), job `143303637603`, GCO source `27f4baafd0bf8116f0743cb61f35881528936bfd`. Exact private fixture and official compiler archive/member hashes verified. Existing managed Resolver built and executed the native SCC 0.5.32 API on Windows. Both scopes compiled successfully, exit 0, zero reported error codes, original cache unchanged: supplied single-script stack produced 16,772,182 bytes (0.40 s compiler time), standalone centralized G-REDruntime produced 16,853,920 bytes (0.41 s). Private checkout and raw logs removed; no game/compiler binaries published. This proves actual SCC execution and standalone REDruntime compilation against vanilla CP2.5. It does not prove full installed mod stack, combined generated overlay, gameplay, or G-Engine ABI. No native profiler rebuild.

## 2026-12-04 — Consolidated CI entry points

[Implementation 15b99d6](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/commit/15b99d60168f10c221e7492df710ec64b560c037). Three CP2.5-only workflows replace twelve; all 16 non-import validation jobs retained. Expanded comparison verified 112 original steps equivalent plus four shared two-step SCC preparation sequences. One-time import retired. Nine production workflow blobs unchanged. The selector reads the actual push diff (including multi-commit/shallow-checkout cases); only changed TXT paths select jobs. No additional checkpoint paths. Use a fresh request ID for every request. Existing GRSP test/build contract remains exactly two lines. Modes below use first line = mode, second line = unique request ID; historical free-text requests retain the listed defaults.

| Workflow | Existing TXT checkpoint (under .ci/checkpoints/) | Scope / mode |
|---|---|---|
| cp25-native.yml | cp25-cet-native.txt | CET native build and paired evidence |
| cp25-native.yml | cp25-grsp.txt | test or build; build adds Windows native job |
| cp25-native.yml | cp25-engine-core.txt | core (default), dispatch (explicit historical PE/PDB and Windows regression), all |
| cp25-native.yml | cp25-engine-sdk.txt | actual SDK DLL, core/closed-gate tests |
| cp25-optimization.yml | cp25.txt | managed compatibility |
| cp25-optimization.yml | cp25-redruntime.txt | framework source tests and staging |
| cp25-optimization.yml | cp25-scc-fixture.txt | actual private Windows SCC |
| cp25-optimization.yml | cp25-legacy-corpus.txt | historical paired compiler corpus |
| cp25-optimization.yml | cp25-mod-compatibility.txt | discovery or providers; all (historical default); research only when explicitly requested |
| cp25-optimization.yml | cp25-semantic-release.txt | cet or reds; all (historical default) |
| cp25-integration.yml | cp25-profiler-inputs.txt | owner (default); route-test verifies routing only |

Four private SCC jobs use `.github/actions/cp25-scc-prepare/action.yml` to invoke the same existing exact fixture admission and managed Resolver build. Private checkout refs/scopes, secret access, cleanup and sanitized artifact boundaries preserved. Separate selected jobs retain isolated workspaces; do not share raw private fixtures across runners. Existing verified artifact staging and pinned research retrieval retained; no redundant native build or artifact pin promotion. Research-specific download steps remain isolated and opt-in rather than reworking verified research code. Larger shell/PowerShell blocks moved to `scripts/cp25/ci/`. Existing full integration and owner lifecycle tests remain gated; extend the CP2.5 integration entry point with the real package build as milestone E/G progresses, not an inherited CP2.31 fallback.

Focused verification: [native 47276726639](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/actions/runs/47276726639) GREEN route and GRSP source contracts only; [optimization 47276726837](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/actions/runs/47276726837) GREEN route and actual private Windows SCC, including shared preparation; [integration 47276726540](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/actions/runs/47276726540) GREEN routing only, owner lifecycle intentionally skipped pending updated pins. Five executed jobs green, thirteen skipped. No native binary rebuilt. Not a fresh execution of every retained job or a full integrated package proof. No measured runner-time saving claimed.
