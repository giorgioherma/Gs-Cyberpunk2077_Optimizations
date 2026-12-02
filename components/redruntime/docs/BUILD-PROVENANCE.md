# Review of G-REDruntime in GCO v1.2.7

Start with the [exact GCO build record](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/blob/main/docs/distribution/BUILD-PROVENANCE.md).

- The included core is [v0.6.2 source e6f91ebd](https://github.com/giorgioherma/G-REDruntime_Framework/tree/e6f91ebdfda6970e293706fef56daf12300442d8/r6/scripts/G-RedRuntime), [framework contracts CI #17](https://github.com/giorgioherma/G-REDruntime_Framework/actions/runs/45539094611). GCO checks out this exact commit and copies the 12 .reds files byte-for-byte; the packaged `components/redruntime/source-sha256.json` indexes them.
- [GCO #1165](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/actions/runs/46494345632) compiled that packaged core with official redscript 0.5.31 against vanilla alone, with zero external script providers. The compiler and vanilla game cache are CI-only; not distributed in the portable GCO package.
- Shared input/state/context/scheduling/signals are source-visible and dependency-free beyond vanilla REDscript. The framework is not a profiler and contains no managed optimizer. GCO conditionally emits framework source with approved dependent mod rules. See [developer blueprint](../README.md) and [architecture](ARCHITECTURE.md).
- Optional native location REDscript declarations and research remain outside the packaged core; no automatic GCO REDscript native backend is claimed. Native G-Engine is a separate CET-owned service. Source compile contracts do not prove every runtime consumer's gameplay equivalence. Compilation does not establish runtime security.
- Rights/credits and exact archive evidence are tracked by the central reviewer checklist. Historical releases and evidence remain unchanged.
