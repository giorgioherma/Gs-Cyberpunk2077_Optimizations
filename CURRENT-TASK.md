# Current task — CP2.31 local release stabilization

Owner authorized local corrective maintenance on `dev/cp231-backport` at baseline `7af45251`. Direct shutdown patch synchronized at `17f2cde3`; MO2 shutdown follow-up supplied as a local patch, pending application and Windows validation. Keep version, pins and protected installations unchanged. No further push, Actions dispatch, release packaging or publication without owner authorization. See [local checks and remaining verification](docs/LATEST-WORK.md).

Explicit START replaces the unsealed run. Main-window Escape/X asks whether to restore profilers and exit. No leaves capture and installation untouched; Yes attempts evidence preservation and provider-specific restoration independently of capture validity, skipping while Cyberpunk runs. MO2 shutdown patch preserves a verified native pair where possible and skips uncertain pending launch transactions. Failed preservation does not prohibit safe restoration; failed restoration retains ownership and must not prevent exit. Existing owner command deadlines remain; no additional shutdown deadlines or retries. Tray hibernation is unchanged. Local Windows validation pending for the shutdown changes. Automatic WPF hibernation keeps the recording alive. Keep sealed results and mandatory restoration ownership. Both native recordings remain mandatory.

## Prior completed publication — v1.2.8

Owner authorized publishing the newest green full GCO builds to the existing GitHub release while keeping tag and product version v1.2.8.

## Verified inputs

- CP2.31: full GCO workflow [#1213](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/actions/runs/52631391019), source `2c60a45b58f58414df4a8ae7b81ff87bf03af1e9`, artifact 18192511681, `Gs-Cyberpunk2077_v2.31_Optimizer-v1.2.8-run1213-a1`, SHA-256 `bb00f7fd8580d48f1184d09af931ee3e3c0bc1a1fb0dd28b0bdb139eeb216abc`.
- CP2.5: full integration workflow [#85](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/actions/runs/52635698993), source `168cf11a13be857d38a9b15c4aae779f1f25c7b8`, artifact 18193214428, `Gs-Cyberpunk2077_v2.5_Optimizer-v1.2.8-run85-a1`, SHA-256 `43c3ce7ceef35d45a3b1a9cc6c84bcc1a45587f4b877ec87717a952aa937924d`.
- CET owner #2746, CET native #115, and GRSP #30 producer records for CP2.31 match the exact package provenance. CP2.5 native and G-Engine provenance matches the exact run #85 package manifest.

## Publication

The existing [v1.2.8 release](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/releases/tag/v1.2.8) was refreshed successfully by release workflow [#12](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/actions/runs/52699119979). The publisher passed exact artifact and archive verification, replaced the assets in CP2.31-then-CP2.5 order, re-downloaded and hash-checked both assets, and updated the release notes. The tag, title and target commit remain unchanged.

- CP2.31 asset: [Gs-Cyberpunk2077_v2.31_Optimizer-v1.2.8-run1213-a1.zip](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/releases/download/v1.2.8/Gs-Cyberpunk2077_v2.31_Optimizer-v1.2.8-run1213-a1.zip) — asset 970018672, 86,667,950 bytes, SHA-256 `bb00f7fd8580d48f1184d09af931ee3e3c0bc1a1fb0dd28b0bdb139eeb216abc`; archive audit: 471 files, 279 PE files.
- CP2.5 asset: [Gs-Cyberpunk2077_v2.5_Optimizer-v1.2.8-run85-a1.zip](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/releases/download/v1.2.8/Gs-Cyberpunk2077_v2.5_Optimizer-v1.2.8-run85-a1.zip) — asset 970019955, 86,739,207 bytes, SHA-256 `43c3ce7ceef35d45a3b1a9cc6c84bcc1a45587f4b877ec87717a952aa937924d`; archive audit: 453 files, 279 PE files.

The exact publication details are recorded in [the CP2.31 candidate manifest](docs/distribution/release-v1.2.8.json) and [the CP2.5 candidate manifest](docs/distribution/release-v1.2.8-cp25.json).

## Remaining verification

Live-game compatibility and measured performance remain unverified. These are build-verified development packages, not independent security certifications.
