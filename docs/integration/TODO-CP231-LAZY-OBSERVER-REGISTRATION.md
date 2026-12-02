# TODO — CP2.31 demand-driven observer registration

**Recorded:** 2026-12-02. **Status:** backlog, research first; no implementation or release authorization. Preserve the frozen CP2.31 production baseline and the active CP2.5 migration. Resume only when the user explicitly prioritizes this milestone.

## Objective

Avoid registering CET observers for features that are never used in a session. Register once on independently proven demand; after registration reuse existing Lua dormancy and optional G-Engine native suppression. Lua remains the demand authority. No separate native semantic library, repeated hook registration/unregistration, new scheduler or mandatory CET upgrade.

Distinguish two mechanisms:
- CET 1.38 deferred hook registration is a lock-contention/deadlock fix, not lazy feature activation.
- GCO demand-driven registration intentionally delays a callback's initial registration until its feature needs it. Investigate on stock CP2.31/CET 1.37.1; do not assume runtime registration is safe. CET 1.37.1 lacks the upstream deferred-registration fix, so a safe registration context and lock ordering are mandatory. Never introduce a potentially blocking runtime Observe call merely to reduce allocation.

## TODO

- [ ] Audit existing CET dormancy rules and real installed sources. Identify callbacks with independent activation signals, such as existing UI opening or feature-enable events; distinguish self-activating observers, initialization, input/cleanup obligations and always-needed callbacks.
- [ ] Establish measured opportunity: existing captures, callback invocation/allocations, current native suppression coverage, unused features and avoidable chain/argument preparation. Do not equate fewer registrations with measured performance improvement.
- [ ] Verify CET 1.37.1 registration safety and worker-thread/Lua lock ordering. Determine if a proven safe registration context exists; if not, retain eager registration for that operation. Do not patch or replace CET without separate approval.
- [ ] Prototype the smallest eligible operation using the existing source-aware Lua Resolver and Scheduler. Register once, preserve exact phase, callback ordering, arguments, state, first relevant event and lifecycle. If first-event delivery/order cannot be guaranteed, retain original registration.
- [ ] Maintain current native attachment contract: pending/unbound means normal Lua behavior and no native suppression; bind only on actual invocation with verified identity; mirror current demand after binding. Handle additional members, clear/reload, cancellation, failure, shutdown and wake/sleep without stale ownership.
- [ ] Verify stock → complete optimization in one generation, partial completion, already optimized no-op, compatible custom source, scoped refusal and repeated generation zero changes. Preserve fixed generic → native → generic finalization → source-aware semantic order, actual LuaJIT compilation, dependencies, original files and game-only output.
- [ ] Test feature never activated, first activation, repeated activation, simultaneous activation, activation during dispatch, worker-thread contention, reload/cleanup, mixed Before/After chains, failed registration and absent native backend. Compare observable gameplay behavior and callback order against stock.
- [ ] Measure incremental value against the existing optimized CP2.31 baseline (not merely stock). Use matched settings/route and distinguish Lua allocation/GC, native and frame-time evidence. Decide whether the additional complexity is justified before expansion.
- [ ] If proven, generalize only safe reusable structural patterns; retain eager registration everywhere else. Integrate at a user-approved milestone, with exact artifacts, CI, measured results and rollback.

## References

- [Relevant upstream technical changelog](CP25-RELEVANT-UPSTREAM-CHANGELOG.md)
- [CET upstream 1.37.1 → 1.38.1 diff](https://github.com/maximegmd/CyberEngineTweaks/compare/v1.37.1...v1.38.1)
- [Existing native milestone](https://github.com/giorgioherma/G-CET_Runtime_Profiler/blob/dev/native-fixed-cache-player-state/docs/PROJECT-B-ONAction-MILESTONE-2026-11-30.md)

No gain or eligible owner count established yet. This backlog does not supersede CURRENT-TASK or authorize a production change.
