# Current task — Publish latest v1.2.8 GCO packages

Owner authorized publishing the newest green full GCO builds to the existing GitHub release while keeping tag and product version v1.2.8.

## Verified inputs

- CP2.31: full GCO workflow [#1213](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/actions/runs/52631391019), source `2c60a45b58f58414df4a8ae7b81ff87bf03af1e9`, artifact 18192511681, `Gs-Cyberpunk2077_v2.31_Optimizer-v1.2.8-run1213-a1`, SHA-256 `bb00f7fd8580d48f1184d09af931ee3e3c0bc1a1fb0dd28b0bdb139eeb216abc`.
- CP2.5: full integration workflow [#85](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/actions/runs/52635698993), source `168cf11a13be857d38a9b15c4aae779f1f25c7b8`, artifact 18193214428, `Gs-Cyberpunk2077_v2.5_Optimizer-v1.2.8-run85-a1`, SHA-256 `43c3ce7ceef35d45a3b1a9cc6c84bcc1a45587f4b877ec87717a952aa937924d`.
- The CP2.31 build consumes CET owner #2746 from source `ce2b570922c2c96e1758befd9fe9882987820c0d`; exact owner artifacts and hashes are recorded in the CP2.31 release candidate.

## Execution

Update the existing CP2.31 and CP2.5 release candidate manifests from those exact successful runs. Use the existing `.github/workflows/release-verified-artifact.yml` to validate both exact archives and replace the old assets in CP2.31-then-CP2.5 order. Refresh the existing v1.2.8 release notes to link the new assets. Preserve the release tag, version, title and target commit. Do not change native pins or game installations.

## Status

The first publisher attempt (#10) failed in pre-publication archive verification before the release was modified. It exposed stale CP2.31 CET/GRSP/controller payload hashes and stale CET-native/GRSP producer references. The CP2.31 candidate now records the exact producer artifacts from CET native CI #115 and GRSP CI #30 and payload hashes from full package #1213. The second attempt (#11) verified the CP2.31 archive (471 files, 279 PE files) but exposed stale CP2.5 CET/GRSP/G-Engine payload and provenance records. The CP2.5 candidate now matches `COMPONENT-PROVENANCE.json` from run #85, including native owner runs and exact DLL hashes. Next: rerun both archive checks and publish CP2.31, then CP2.5. Live-game compatibility and measured performance remain unverified.
