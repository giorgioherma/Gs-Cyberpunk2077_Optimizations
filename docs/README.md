# Documentation index

## Current release

- [GCO v1.2.8 — Cyberpunk 2.31 and 2.50](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/releases/tag/v1.2.8)
- [Changelog](../CHANGELOG.md) · [Source changes from v1.2.7](distribution/CHANGES-v1.2.8.md) · [Release record](distribution/RELEASE-v1.2.8.md)
- [Build provenance](distribution/BUILD-PROVENANCE.md) · [CP2.31 exact JSON](distribution/release-v1.2.8.json) · [CP2.50 exact JSON](distribution/release-v1.2.8-cp25.json) · [Validation](VALIDATION.md)
- [Licensing and notices](distribution/LICENSING.md) · [Runtime behavior and security evidence](distribution/RUNTIME-SECURITY.md)
- [v1.2.7 release record](distribution/RELEASE-v1.2.7.md) · [v1.2.7 exact JSON](distribution/release-v1.2.7.json)

## Application and components

[Architecture](ARCHITECTURE.md) covers both target packages and the common workflow. [Component contracts](technical/COMPONENT-CONTRACTS.md), [shared .NET runtime](technical/SHARED-NET-RUNTIME.md), [technical architecture](technical/ARCHITECTURE.md), [user instructions](GCO-INSTRUCTIONS.pdf), [two-page workflow](product/UNIFIED-TWO-PAGE-WORKFLOW.md), [MO2 design](integration/MO2-INTEGRATION-DESIGN.md), [REDscript optimizations](integration/REDSCRIPT-RESOLVER-AGREED-OPTIMIZATIONS.md), [native dispatch](integration/SHARED-CET-NATIVE-REDRUNTIME-DISPATCH.md), [CP2.31 controller ABI](CP231-CONTROLLER-ABI.md).

Exact source-owner documentation:
- CP2.31: [CET manager/Resolver documentation](https://github.com/giorgioherma/G-CET_Runtime_Profiler/tree/007e07109af416a43f5aa88a8ad8bb1be6734eb9/docs) · [native G-Engine source](https://github.com/giorgioherma/G-CET_Runtime_Profiler/tree/12b482d24d3ef1b3797837fbaebf0cd74c0ff7f2/native-static-locations) · [GRSP native](https://github.com/giorgioherma/GRSP-G-REDscript-Profiler/tree/4df3d5847795ab42b5e6d01b1fc3bbade2000976) · [G-REDruntime](https://github.com/giorgioherma/G-REDruntime_Framework/tree/e6f91ebdfda6970e293706fef56daf12300442d8).
- CP2.50: [central CET documentation](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/tree/f7b15c05e952ad77b405bb87b9ab3536d9908a04/components/cet/docs) · [native G-Engine documentation](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/tree/f7b15c05e952ad77b405bb87b9ab3536d9908a04/components/cet/native-static-locations/docs) · [GRSP documentation](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/tree/f7b15c05e952ad77b405bb87b9ab3536d9908a04/components/grsp/docs) · [G-REDruntime source and documentation](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/tree/f7b15c05e952ad77b405bb87b9ab3536d9908a04/components/redruntime).
- [Controller source CP2.31](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/tree/3e6b68b71a2acb387e48f0da104c269703735d90/components/controller) · [CP2.50 exact producer](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/tree/d56579af332b0c39cc2c872598720880b0f62741/components/controller) · [all component producer pins](distribution/BUILD-PROVENANCE.md).

## Cyberpunk 2.50 migration

- [Central development and donor source import](integration/CP25-CENTRAL-DEVELOPMENT.md)
- [Initial migration audit](integration/CP25-MIGRATION-AUDIT-2026-12-01.md)
- [Relevant upstream changes](integration/CP25-RELEVANT-UPSTREAM-CHANGELOG.md)
- [Cross-component change-impact audit](integration/CP25-CHANGE-IMPACT-AUDIT.md)
- [Semantic source migration evidence](integration/CP25-SEMANTIC-NEXUS-PORTS.md)
- [Official SCC 0.5.32 proof](integration/CP25-SCC-PROOF.md)
- [Milestone recap](MILESTONE-RECAP.md) and [original donor reference snapshots](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/tree/94f8c85a825aa9385e13ae4cb5a66279d5eb3ec8/docs/reference/cp25-donors)

## Engineering history

[Current assignment](../CURRENT-TASK.md) · [Engineering rules](../AGENTS.md) · [Latest checkpoint and historical records](LATEST-WORK.md) · [Product decisions](product/CURRENT-DECISIONS.md) · [Design documents](design/) · [Integration references](integration/) · [Roadmap](ROADMAP.md).

Main consolidates public project documentation; exact implementation and evidence links point to the owning target revision. Dated research documents preserve their original conclusions and limitations, not additional active tasks. Private collection research inputs and personal capture data are not included in the documentation consolidation.
