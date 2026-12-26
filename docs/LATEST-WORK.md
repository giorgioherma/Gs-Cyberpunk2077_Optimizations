## 2026-12-26: v1.2.8 artifact refresh

The existing v1.2.8 release now contains CP2.31 [#1192 attempt 2](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/actions/runs/51884134473) and CP2.5 [#59](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/actions/runs/51885436433). [Release refresh #7](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/actions/runs/51890616315) passed independent archive/manifest inspection and public asset re-download SHA-256 verification. The tag and version are unchanged. The capture-verifier updates account for malformed PresentMon rows while retaining the sealed CSV hash and source-row count. Package verification does not establish broad live-runtime certification.

# Latest checkpoint — GCO v1.2.8

## 2026-12-10: parallel public release

The [v1.2.8 release](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/releases/tag/v1.2.8) contains the exact CP2.31 [#1184](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/actions/runs/48431158018) and CP2.50 [#47](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/actions/runs/48459593602) archives. The [publication workflow #4](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/actions/runs/48465875105) passed independent archive/manifest inspection and re-download SHA-256 verification. v1.2.7 remains intact. Both target packages retain their original source, native payloads and conservative evidence status.

The shared project documentation is now consolidated on main. [Changelog](../CHANGELOG.md), [source delta](distribution/CHANGES-v1.2.8.md), [build provenance](distribution/BUILD-PROVENANCE.md), [validation](VALIDATION.md), [architecture](ARCHITECTURE.md) and [milestones](MILESTONE-RECAP.md) provide the current state; main's implementation is unchanged.

## Historical and target-specific evidence

- [CP2.31 maintenance evidence](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/blob/cd810b95e4cc5c1aba3dedb504f7be73b70a73f7/CURRENT-TASK.md) and [previous detailed checkpoint journal](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/blob/cd810b95e4cc5c1aba3dedb504f7be73b70a73f7/docs/LATEST-WORK.md).
- [CP2.50 target checkpoint](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/blob/94f8c85a825aa9385e13ae4cb5a66279d5eb3ec8/CURRENT-TASK.md), [central migration record](integration/CP25-CENTRAL-DEVELOPMENT.md) and [cross-component audit](integration/CP25-CHANGE-IMPACT-AUDIT.md).
- [Historical CP2.31 main journal before consolidation](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/blob/6384556e14e3a0c13400197671c14b7ecadaf4c2/docs/LATEST-WORK.md).

Earlier source, failed experiments, exact test identities and dated constraints remain available in Git. These references are not competing active assignments. [CURRENT-TASK](../CURRENT-TASK.md) describes the present scope. Collection migration and CP2.51 remain paused; no new CI or implementation work.
