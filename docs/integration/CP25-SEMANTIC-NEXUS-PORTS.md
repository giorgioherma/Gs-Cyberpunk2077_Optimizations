# CP2.5 semantic mod migration — recorded evidence

> Dated CP2.50 engineering evidence. The [v1.2.8 change map](../distribution/CHANGES-v1.2.8.md) and [release record](../distribution/RELEASE-v1.2.8.md) describe the published state. Earlier pending work, branch policy and version references below describe the recorded checkpoint, not additional release requirements. [Original snapshot](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/blob/94f8c85a825aa9385e13ae4cb5a66279d5eb3ec8/docs/integration/CP25-SEMANTIC-NEXUS-PORTS.md).

Last checked: 2026-12-02. Scope: only existing GCO semantic owners (111 CET rules + 44 REDscript stages). One row per normalized research owner group; merge aliases only with source/identity evidence. Some labels are internal folder names, some mods may share a package, and some port pages may represent rewritten code. This is not a confirmed count of distinct Nexus mods. No general catalogue or unrelated replacements. All 155 IDs accounted for; no rule is removed or disabled.

| Pile | Owner groups | Associated existing rules/stages |
|---|---:|---:|
| Author-page 2.5 support found | 18 | 35 |
| Unknown / identity or release support unresolved | 80 | 120 |
| Explicitly incompatible (verified) | 0 | 0 |
| **Total research owner groups** | **98** | **155** |

Unknown does not mean incompatible. The first pile is a shortlist for source validation, not a gameplay guarantee or permission to apply a historical optimized file. Source matches, exact author packages, current dependencies, generated-output proof, SCC/Lua validation, idempotence and gameplay remain separate. Author 2.5 support is sufficient to move a mod to the research shortlist, even if a single package supports both versions; do not design dual-version adapters merely for this.

## Pile A — 2.5 support found

| Mod / Nexus page | Domain | Existing associated rules/stages | Author release evidence |
|---|---|---:|---|
| [Dark Future](https://www.nexusmods.com/cyberpunk2077/mods/16300) | REDscript | 3 | [Author release 3.0.0-for-2.5](https://www.nexusmods.com/cyberpunk2077/mods/16300?BH=21) |
| [Cyberware-EX](https://www.nexusmods.com/cyberpunk2077/mods/9429) | REDscript | 1 | [Explicit game 2.5 requirement](https://www.nexusmods.com/cyberpunk2077/mods/9429?file_id=153709) |
| [Custom Quickslots](https://www.nexusmods.com/cyberpunk2077/mods/3096) | REDscript | 2 | [5.7.1 game patch 2.5 update](https://www.nexusmods.com/cyberpunk2077/mods/3096?tab=files) |
| [Shattered Chrome](https://www.nexusmods.com/cyberpunk2077/mods/29105) | REDscript | 2 | [Author changelog states game 2.5 update](https://www.nexusmods.com/cyberpunk2077/mods/29105?tab=description) |
| [Quickhack Fixes](https://www.nexusmods.com/cyberpunk2077/mods/18290) | REDscript | 1 | [Author files identify 2.5 edition](https://www.nexusmods.com/cyberpunk2077/mods/18290?tab=files) |
| [RedWindows](https://www.nexusmods.com/cyberpunk2077/mods/32370) | REDscript | 4 | [Author lists both game 2.5 and 2.31 support](https://www.nexusmods.com/cyberpunk2077/mods/32370?tab=files) |
| [Neuralware - Chipware Expansion](https://www.nexusmods.com/cyberpunk2077/mods/19798) | REDscript | 3 | [Author changelog explicitly states patch 2.5 compatibility](https://www.nexusmods.com/cyberpunk2077/mods/19798?BH=7) |
| [Stealthrunner](https://www.nexusmods.com/cyberpunk2077/mods/7616) | REDscript | 1 | [1.11.2 patch 2.5 update; 1.11.5 also listed](https://www.nexusmods.com/cyberpunk2077/mods/7616?category=archived&tab=files) |
| [Minimap Widgets](https://www.nexusmods.com/cyberpunk2077/mods/17477) | CET | 3 | [Author changelog records game 2.5 checks](https://www.nexusmods.com/cyberpunk2077/mods/17477?tab=description) |
| [Better Loot Markers](https://www.nexusmods.com/cyberpunk2077/mods/3486) | CET | 2 | [Author page states updated to 2.5](https://www.nexusmods.com/cyberpunk2077/mods/3486?file_id=114028) |
| [Immersive Third Person - Best Of Both Worlds](https://www.nexusmods.com/cyberpunk2077/mods/32203) | CET | 3 | [Author changelog states game 2.5 update; verify the rewritten source against existing CET owner](https://www.nexusmods.com/cyberpunk2077/mods/32203?tab=logs) |
| [Drone Companions Revamp](https://www.nexusmods.com/cyberpunk2077/mods/23980) | CET | 1 | [Author page explicitly labels 2.5 edition](https://www.nexusmods.com/cyberpunk2077/mods/23980?tab=description) |
| [Native Interactions Framework](https://www.nexusmods.com/cyberpunk2077/mods/21422) | CET | 2 | [Author file changelog states patch 2.5 update](https://www.nexusmods.com/cyberpunk2077/mods/21422?tab=files) |
| [Blowout Jobs - GigCore](https://www.nexusmods.com/cyberpunk2077/mods/30988) | CET | 1 | [Author changelog states game 2.5 update](https://www.nexusmods.com/cyberpunk2077/mods/30988?source_placement=requirements) |
| [AutoLoot](https://www.nexusmods.com/cyberpunk2077/mods/5202) | CET | 2 | [Author changelog documents a game v2.5 update](https://www.nexusmods.com/cyberpunk2077/mods/5202?file_id=87572&nmm=1&tab=requirements) |
| [Immersive First Person 2.0](https://www.nexusmods.com/cyberpunk2077/mods/2675) | CET | 1 | [Author changelog identifies 2.5 support; camera rework requires source validation](https://www.nexusmods.com/cyberpunk2077/mods/2675?tab=logs) |
| [DigitalVixen Core](https://www.nexusmods.com/cyberpunk2077/mods/28390) | REDscript | 2 | [Author instructions cover matching 2.5 or 2.31 framework versions](https://www.nexusmods.com/cyberpunk2077/mods/28390?BH=1) |
| [Night City Remembers](https://www.nexusmods.com/cyberpunk2077/mods/29008) | REDscript | 1 | [Author changelog fixes faction classification on game 2.5](https://www.nexusmods.com/cyberpunk2077/mods/29008?tab=logs) |

Prior 14 page findings retained from earlier audit; four new author-page findings verified in this research batch. Nexus identity-to-installed-source correspondence remains to be proven for each package. No confirmed optimized 2.5 outputs yet. In particular, Immersive Third Person and Immersive First Person rewrites may require changes in source recognition.

### Rule associations

- Nexus 16300, Dark Future: `dark-future-infinite-tag`, `dark-future-status-icons`, `dark-future-aggressive-throttles`.
- Nexus 9429, Cyberware-EX: `cyberware-ex-input-hub`.
- Nexus 3096, Custom Quickslots: `custom-quickslots-input`, `custom-quickslots-dpad`.
- Nexus 29105, Shattered Chrome: `shattered-chrome-periodic-jobs`, `shattered-chrome-dot-row-bound`.
- Nexus 18290, Quickhack Fixes: `quickhack-direct-tags`.
- Nexus 32370, RedWindows: `redwindows-widget-lookup`, `redwindows-shape-label-cursors`, `redwindows-render-dormancy`, `redwindows-redundant-setters`.
- Nexus 19798, Neuralware - Chipware Expansion: `pass8-chipware-throughput`, `pass8-chipware-combat-cache`, `chipware-perk-result-memo`.
- Nexus 7616, Stealthrunner: `stealth-runner-pickpocket-input`.
- Nexus 17477, Minimap Widgets: `minimap-widgets-time-weather-snapshot`, `minimap-widgets`, `minimap-stealth-widget-locality`.
- Nexus 3486, Better Loot Markers: `better-loot-markers`, `better-loot-markers-category-no-temporary-table`.
- Nexus 32203, Immersive Third Person - Best Of Both Worlds: `immersive-third-person`, `immersive-third-person-action-routing`, `immersive-third-person-dedra-toggle-signal`.
- Nexus 23980, Drone Companions Revamp: `drone-companions-revamp`.
- Nexus 21422, Native Interactions Framework: `nativeinteractions`, `nativeinteractions-no-pins-observer`.
- Nexus 30988, Blowout Jobs - GigCore: `gigcore-blackboard-once`.
- Nexus 5202, AutoLoot: `autoloot`, `autoloot-world-pin-and-early-distance`.
- Nexus 2675, Immersive First Person 2.0: `immersivefirstperson`.
- Nexus 28390, DigitalVixen Core: `dvcore-footsteps`, `digitalvixen-ui-dormancy`.
- Nexus 29008, Night City Remembers: `ncr-maintenance-scheduler`.

## Pile B — unknown / not yet confirmed

Every remaining existing semantic owner is listed. Candidate URLs retained from earlier research are not verified identity links; unreviewed means no sufficient public evidence has been established, not that an exhaustive search failed. Prioritize high-impact owners first.

| Source owner / search label | Domain | Rules | Status / next evidence |
|---|---|---:|---|
| advanced_settings | CET | 1 | Unreviewed / insufficient evidence |
| AerialRace | CET | 1 | Unreviewed / insufficient evidence |
| AirBackFlip | CET | 1 | Unreviewed / insufficient evidence |
| Alternative Midair Movement | CET | 1 | Unreviewed / insufficient evidence |
| Apartment Choice | REDscript | 1 | Unreviewed / insufficient evidence |
| [AppearanceMenuMod](https://www.nexusmods.com/cyberpunk2077/mods/790) | CET | 2 | Translation update is not evidence for original mod. |
| Auto Ammo Crafting (I need more bullets) | CET | 1 | Unreviewed / insufficient evidence |
| AutoDropWeaponOnPickupEquip | CET | 1 | Unreviewed / insufficient evidence |
| BackStepDuo | CET | 1 | Unreviewed / insufficient evidence |
| Browser Extension | REDscript | 2 | Unreviewed / insufficient evidence |
| CallList-VehicleDetailsOverlay-CET | CET | 1 | Unreviewed / insufficient evidence |
| Card Collection | CET | 2 | Unreviewed / insufficient evidence |
| Combat | CET | 1 | Unreviewed / insufficient evidence |
| CyberStunts-StuntJumps-CET | CET | 2 | Unreviewed / insufficient evidence |
| [CyberTrials](https://www.nexusmods.com/cyberpunk2077/mods/16094) | CET | 2 | Candidate page; explicit release support not verified. |
| Dedka Auto Shop | CET | 3 | Unreviewed / insufficient evidence |
| DedraJNCJoytoy | CET | 1 | Unreviewed / insufficient evidence |
| DedraPalmjetQuickslot | CET | 1 | Unreviewed / insufficient evidence |
| DedraThirdPersonCombatAddon | CET | 1 | Unreviewed / insufficient evidence |
| DisablePositionReveal | REDscript | 1 | Unreviewed / insufficient evidence |
| DiscardAmmoOnReload | CET | 1 | Unreviewed / insufficient evidence |
| DriveAerialVehicle | CET | 1 | Unreviewed / insufficient evidence |
| DriveBus | CET | 1 | Unreviewed / insufficient evidence |
| Drug Dealer | REDscript | 1 | Unreviewed / insufficient evidence |
| DynamicOutfitsJudy | CET | 1 | Unreviewed / insufficient evidence |
| EasyTrainer | CET | 2 | Unreviewed / insufficient evidence |
| ELM_ImmersiveWay | CET | 1 | Unreviewed / insufficient evidence |
| Enhanced Vehicle System | REDscript | 2 | Unreviewed / insufficient evidence |
| f80h_aroused_expressions | CET | 2 | Unreviewed / insufficient evidence |
| FenixMantisBlade | CET | 1 | Unreviewed / insufficient evidence |
| [Flushing Etiquette](https://www.nexusmods.com/cyberpunk2077/mods/27902) | REDscript | 3 | Updated author page found; explicit game 2.5 statement not yet verified (2.5% gameplay number is irrelevant). |
| FovSentinel | CET | 1 | Unreviewed / insufficient evidence |
| Gambling System - Roulette | CET | 1 | Unreviewed / insufficient evidence |
| gambling-system-blackjack | CET | 1 | Unreviewed / insufficient evidence |
| GameEntityExaminerTool | CET | 1 | Unreviewed / insufficient evidence |
| [Gear Recovery System](https://www.nexusmods.com/cyberpunk2077/mods/31032) | REDscript | 3 | Candidate page; explicit release support not verified. |
| GhostVoidSystem | CET | 1 | Unreviewed / insufficient evidence |
| GiveCraftMat | CET | 1 | Unreviewed / insufficient evidence |
| GiveMeEverything | CET | 1 | Unreviewed / insufficient evidence |
| GoodFeelings | CET | 2 | Unreviewed / insufficient evidence |
| GTA - JoyRide | CET | 1 | Unreviewed / insufficient evidence |
| Holo Travel | REDscript | 1 | Unreviewed / insufficient evidence |
| HoloGirl | REDscript | 1 | Unreviewed / insufficient evidence |
| hotscenes | CET | 1 | Unreviewed / insufficient evidence |
| illegal_mechanic_phase1a | CET | 4 | Unreviewed / insufficient evidence |
| Immersive Cyberware | REDscript | 1 | Unreviewed / insufficient evidence |
| ImmersiveHeadInertia | CET | 1 | Unreviewed / insufficient evidence |
| InertiaReturns | CET | 1 | Unreviewed / insufficient evidence |
| InfiniteGigs | CET | 1 | Unreviewed / insufficient evidence |
| JoytoysOfNightCity | CET | 1 | Unreviewed / insufficient evidence |
| marmurbank | CET | 4 | Unreviewed / insufficient evidence |
| Negotiable Affection | REDscript | 1 | Unreviewed / insufficient evidence |
| NightCityAlliesMissions | CET | 1 | Unreviewed / insufficient evidence |
| NightCityBilliards | CET | 1 | Unreviewed / insufficient evidence |
| NightCityPizza | CET | 1 | Unreviewed / insufficient evidence |
| NPC Outfit Manager | CET | 3 | Unreviewed / insufficient evidence |
| NPCD_Hotline | CET | 1 | Unreviewed / insufficient evidence |
| OverclockedJenkinsTendons | CET | 1 | Unreviewed / insufficient evidence |
| QuestRunner | CET | 2 | Unreviewed / insufficient evidence |
| QuestTrackingToggle | CET | 1 | Unreviewed / insufficient evidence |
| [Reinforcements System](https://www.nexusmods.com/cyberpunk2077/mods/21532) | REDscript | 2 | Candidate page; exact source/release evidence pending. |
| [repeatable_cyberpsychos](https://www.nexusmods.com/cyberpunk2077/mods/33335) | CET | 2 | Candidate page; verify whether same author/source, not a replacement. |
| [repeatable_increased_criminal_activity](https://www.nexusmods.com/cyberpunk2077/mods/33329) | CET | 3 | Candidate page; verify whether same author/source, not a replacement. |
| Running Man | REDscript | 1 | Unreviewed / insufficient evidence |
| Shift | CET | 1 | Unreviewed / insufficient evidence |
| Simple Notepad - CET | CET | 1 | Unreviewed / insufficient evidence |
| [sitAnywhere](https://www.nexusmods.com/cyberpunk2077/mods/7299) | CET | 2 | Translation and third-party mentions only; original release proof unresolved. |
| songsdeck | CET | 1 | Unreviewed / insufficient evidence |
| SpecterM11RecoveryDev | CET | 1 | Unreviewed / insufficient evidence |
| Straight Edged Controls | CET | 1 | Unreviewed / insufficient evidence |
| StreetGamesPoker | CET | 4 | Unreviewed / insufficient evidence |
| TeleportGatewaySystem | CET | 1 | Unreviewed / insufficient evidence |
| trainSystem | CET | 1 | Unreviewed / insufficient evidence |
| TriggerModeControl | REDscript | 1 | Unreviewed / insufficient evidence |
| tunnel_rescue | CET | 4 | Unreviewed / insufficient evidence |
| Vehicle Call Plus | REDscript | 1 | Unreviewed / insufficient evidence |
| VehicleMileage | CET + REDscript | 2 | Unreviewed / insufficient evidence |
| [Virtual Atelier](https://www.nexusmods.com/cyberpunk2077/mods/2987) | REDscript | 1 | Third-party references to 1.6.4; author file compatibility still to verify. |
| yaibaPenthouse | CET | 3 | Unreviewed / insufficient evidence |
| ziggy_last_play | CET | 3 | Unreviewed / insufficient evidence |

### Unknown rule associations

- advanced_settings: `advanced-settings`.
- AerialRace: `aerial-race-active-idle-split`.
- AirBackFlip: `air-backflip`.
- Alternative Midair Movement: `alternative-midair-movement`.
- Apartment Choice: `apartment-choice-input-gate`.
- AppearanceMenuMod: `appearance-menu-mod-squeeze`, `appearance-menu-mod-preset-once`.
- Auto Ammo Crafting (I need more bullets): `auto-ammo-crafting`.
- AutoDropWeaponOnPickupEquip: `auto-drop-weapon-dynamic-routing`.
- BackStepDuo: `backstep-duo`.
- Browser Extension: `browser-extension-journal`, `browser-extension-input`.
- CallList-VehicleDetailsOverlay-CET: `calllist-action-lazy-display-query`.
- Card Collection: `native-location-card-collection`, `card-collection-native-worker`.
- Combat: `combat`.
- CyberStunts-StuntJumps-CET: `native-location-cyberstunts`, `cyberstunts-native-worker`.
- CyberTrials: `cybertrials-closed-overlay-provider`, `cybertrials`.
- Dedka Auto Shop: `dedka-auto-shop`, `native-location-dedka`, `dedka-native-worker`.
- DedraJNCJoytoy: `dedra-jnc-joytoy-inactive-ui-draw`.
- DedraPalmjetQuickslot: `dedra-palmjet-quickslot`.
- DedraThirdPersonCombatAddon: `dedra-third-person-combat-wake`.
- DisablePositionReveal: `disable-position-tracing`.
- DiscardAmmoOnReload: `discard-ammo-on-reload`.
- DriveAerialVehicle: `driveaerialvehicle`.
- DriveBus: `drivebus`.
- Drug Dealer: `drugdealer-input-hub`.
- DynamicOutfitsJudy: `dynamic-outfits-judy`.
- EasyTrainer: `easytrainer`, `easytrainer-background-dormancy`.
- ELM_ImmersiveWay: `elm-immersiveway-idle-gc`.
- Enhanced Vehicle System: `evs-onaction-ps`, `pass6-evs-camera-admission`.
- f80h_aroused_expressions: `native-location-f80h-aroused`, `f80h-active-gc-sweep`.
- FenixMantisBlade: `fenix-mantis-blade`.
- Flushing Etiquette: `flushing-etiquette-input`, `flushing-etiquette-session-pins`, `flushing-etiquette-input-hub`.
- FovSentinel: `fov-sentinel`.
- Gambling System - Roulette: `roulette`.
- gambling-system-blackjack: `blackjack`.
- GameEntityExaminerTool: `gameentityexaminertool`.
- Gear Recovery System: `gear-recovery-input-hub`, `gear-recovery-poll-scheduler`, `gear-recovery-statecache`.
- GhostVoidSystem: `ghost-void-system`.
- GiveCraftMat: `give-craft-mat`.
- GiveMeEverything: `givemeeverything`.
- GoodFeelings: `good-feelings`, `good-feelings-hard-draw`.
- GTA - JoyRide: `gta-joyride`.
- Holo Travel: `pass5-holotravel-material`.
- HoloGirl: `hologirl-material-event`.
- hotscenes: `hotscenes-ui-action-dormancy`.
- illegal_mechanic_phase1a: `illegal-mechanic-npc-position-reuse`, `illegal-mechanic`, `native-location-illegal`, `illegal-mechanic-native-worker`.
- Immersive Cyberware: `pass8-immersive-cyberware`.
- ImmersiveHeadInertia: `immersive-head-inertia`.
- InertiaReturns: `inertia-returns-ground-transition-velocity`.
- InfiniteGigs: `infinitegigs-empty-queue-fastpath`.
- JoytoysOfNightCity: `joytoys-of-night-city-bridge-active-split-idle-facts-v2`.
- marmurbank: `marmurbank`, `native-location-marmurbank`, `marmurbank-modern-input`, `marmurbank-native-worker`.
- Negotiable Affection: `negotiable-affection-action-gates`.
- NightCityAlliesMissions: `nightcity-allies-missions`.
- NightCityBilliards: `nightcitybilliards`.
- NightCityPizza: `nightcitypizza`.
- NPC Outfit Manager: `npc-outfit-manager-id-normalization`, `npc-outfit-manager-idle-state`, `npc-outfit-manager-radar-gc`.
- NPCD_Hotline: `npcd-hotline`.
- OverclockedJenkinsTendons: `overclocked-jenkins-tendons`.
- QuestRunner: `questrunner`, `questrunner-engine-worker`.
- QuestTrackingToggle: `quest-tracking-toggle`.
- Reinforcements System: `pass4-reinforcements-geometry`, `pass7-chase-frame-floor`.
- repeatable_cyberpsychos: `repeatable-cyberpsychos`, `native-location-cyberpsychos`.
- repeatable_increased_criminal_activity: `repeatable-increased-criminal-activity`, `rica-lazy-completion-details`, `rica-engine-worker`.
- Running Man: `pass9-runningman-dormancy`.
- Shift: `shift`.
- Simple Notepad - CET: `simple-notepad-cet`.
- sitAnywhere: `sitanywhere`, `sitanywhere-engine-worker`.
- songsdeck: `songsdeck`.
- SpecterM11RecoveryDev: `specter-recovery-prerequisite-reads`.
- Straight Edged Controls: `straight-edged-controls-input-dormancy`.
- StreetGamesPoker: `streetgamespoker-hud-invisible-native-idle`, `streetgamespoker`, `native-location-poker`, `poker-native-worker`.
- TeleportGatewaySystem: `teleport-gateway-system`.
- trainSystem: `metro-system`.
- TriggerModeControl: `trigger-mode-literal-tags`.
- tunnel_rescue: `tunnel-rescue-v3`, `native-location-tunnel`, `tunnel-native-worker`, `tunnel-missing-hooks-diagnostics`.
- Vehicle Call Plus: `vehicle-call-quest-reuse`.
- VehicleMileage: `native-location-vehicle-mileage-pumps`, `vehicle-mileage-scheduler`.
- Virtual Atelier: `pass6-virtual-atelier-pacing`.
- yaibaPenthouse: `yaiba-penthouse-distant-bathtub`, `native-location-yaiba-bathtub`, `yaiba-native-worker`.
- ziggy_last_play: `ziggy-last-play-navigation-sentinel-v3`, `native-location-ziggy-offered`, `ziggy-native-worker`.

## Pile C — explicitly incompatible

None proven at whole-mod level in this inventory. Do not equate historical 58 compiler diagnostics or missing Nexus results with mod incompatibility. Add only specific release plus author statement or reproducible failure with correct dependencies. Keep associated rules in the catalogue.

## Maintenance

Move one owner row from unknown to supported or incompatible when evidence warrants. Keep Nexus ID, author evidence link, checked date and existing rule associations. Treat ambiguous identities, unofficial ports, translations and replacements separately until verified. No additional application feature or broad CI required for docs-only updates. Reconcile all 155 rule IDs on each substantial update. Current scope remains semantic owners; broaden only after explicit user approval.

## Actual semantic adaptation — first author package

Better Loot Markers 1.4.1, official [author release](https://github.com/rodikh/BetterLootMarkers-Cyberpunk-mod/releases/tag/1.4.1), explicit CP2.5 support, source tag commit `3b59bd67d02aeefa82c1142847f4c94ad54e2598`; release ZIP SHA256 `e0f77b22e12f913929b31baa0e442833ae9c9a196718d3bb5bf4a9cd15cb3d49`. Compared actual legacy original and author source. Both existing semantic IDs retained; old allocation injector could not admit protected `Utils.TryValue` reads and `isIconic or false`; now recognizes the two proven operation shapes and preserves actual protection, false fallback and count/winner ordering. Existing off-state gate now proves actual Tick early return and structurally recognizes completion rather than trusting a marker. No author code archive published. Actual official release and historical output generation, partial/idempotence, drift, LuaJIT behavior checkpoint started; results pending. No new semantic IDs or unofficial mod ports.

- First [author-release CI 46882291900](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/actions/runs/46882291900): managed Resolver build and all existing GC/idle contracts passed. Actual author and historical pristine sources each emitted both semantic transforms; repeated generation of each emitted zero additional semantic transforms. Run stopped at `PARTIAL_FIXTURE_ANCHOR` because test regex did not admit CRLF; production generator had passed all four cases. Correct fixture only; add opposite partial-state case and changed Tick refusal; repeat focused checkpoint. Behavioral LuaJIT checks had not run yet.

- [Better Loot Markers recheck GREEN 46882615189](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/actions/runs/46882615189), job 143465345225: exact author and old stock 2/2, both repeats 0/2, both partial states, independent Tick/scorer refusal, custom and marker-only source passed; LuaJIT syntax and category output/native-call-order/fallback comparisons passed. No gameplay claims.

## Next author release implementation — Immersive First Person

Official [v2.2.0](https://github.com/cp2077/ImmersiveFirstPerson/releases/tag/v2.2.0) author release explicitly supports 2.5; source commit `9a10ce7940bd78b04deaff99548b8bcbb45c0946`, archive SHA256 `f576d7fa67818f87e231f8afc4c1840d0afc82c0c1be26c74646efd478c15809`. Author added periodic weak player/blackboard rebinding and centralized enable/API suspension. Adapt existing IFP injector to forward frame delta without replacing rebind, force fresh probe at rebind/non-frame input, preserve original camera math allocation reuse, synchronize current author mode/enable/session transitions and keep old fallback. No new rule ID. Test exact author archive and historical owner through existing pipeline, partial/custom/drift/idempotence and emitted LuaJIT syntax. Status: implemented, focused CI pending; full gameplay and scoped lifecycle behavior not yet proven.

Cyberware-EX inspected current official repository commit `3cb25913f61b018f9e1ee2563b4d04d860219dcb`: old `ToggleSprint` Overclock handler no longer exists in `OnAction`; new `IconicCyberware` gameplay differs, so existing input-hub rule must not recreate old flow. Current source revision is not yet matched to Nexus release archive. Leave rule intact; scoped refusal/no applicable old operation, pending exact release. Native Interactions author repository source also found, but October 28 commit `8f113451f5073603f90ad4444c514a88f320f01b` not yet matched to Nexus 2.5 package (official GitHub release v1.0.3 predates patch); need exact archive before final verdict.

- [IFP author-release CI GREEN 46887819541](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/actions/runs/46887819541), job 143483523251, source `2ff34ad3430ff6f45c7d10a7f5afa353efc080e4`: exact official 2.2.0 and historical stock each generated existing IFP rule; repeat 0, partial camera completion, custom and drift checks passed; 28 actual Lua files passed LuaJIT syntax; existing IFP/ITP math and BLM contracts also passed. Scoped IFP activation behavior/live gameplay remain unproven.

## Native Interactions current author-source adaptation

Pinned actual upstream author commit `8f113451f5073603f90ad4444c514a88f320f01b`, source comparison to private historical stack: init changed only scene-fact documentation, project manager unchanged, world update now treats `nif_scene_active` as positive startFactID, hides unrelated active interactions, and resource helper now dispatches scene end by ID. Old GCO `==1` and skipping world during active scene would be incorrect. Adapt existing owner generator structurally: keep entire actual hide path, >0 full-rate selection, world callback runs during active scene; preserve old boolean behavior for actual old sources. No rule IDs added, native code untouched. Verify current upstream source vs historical source through existing generator and test emitted worker scene IDs/reconciliation. This is author SOURCE proof only, not exact Nexus package proof. Current author release archive still requested for final verification. CI pending.

## Remaining exact author-release inputs — one private batch

Already obtained and actually generated: Better Loot Markers 1.4.1 (2 rules), Immersive First Person 2.2.0 (1 rule). No need to download these again. The 16 remaining author-supported owners cover 32 existing rule IDs. Public repository/source research has not established matching release packages for these. This is an input request, not a verdict that the existing generator is incompatible. Do not fetch unofficial mirrors or bypass Nexus authorization. Download the author-supported **game 2.5 main files** via Nexus; preserve archive names and the Nexus file ID when available. Put originals in one private archive or `giorgioherma/original_cet_source/Compiler_2.5/semantic-author-releases/`; do not commit them to the public GCO repository. No installation or capture necessary. For REDscript, also include current author dependencies if a particular package requires a provider beyond the six already verified; determine those from actual compile evidence. Partial batches are usable.

| Mod | Domain | Existing rules | Required input |
|---|---|---:|---|
| [Dark Future](https://www.nexusmods.com/cyberpunk2077/mods/16300?tab=files) | REDscript | 3 | Public author GitHub release explicitly 2.31; 2.5 Nexus package needed. |
| [Cyberware-EX](https://www.nexusmods.com/cyberpunk2077/mods/9429?tab=files) | REDscript | 1 | Current author source inspected; old ToggleSprint action removed. Verify exact release before concluding. |
| [Custom Quickslots](https://www.nexusmods.com/cyberpunk2077/mods/3096?tab=files) | REDscript | 2 | Exact current author package needed. |
| [Shattered Chrome](https://www.nexusmods.com/cyberpunk2077/mods/29105?tab=files) | REDscript | 2 | Exact current author package needed. |
| [Quickhack Fixes](https://www.nexusmods.com/cyberpunk2077/mods/18290?tab=files) | REDscript | 1 | Choose 2.5 author edition. |
| [RedWindows](https://www.nexusmods.com/cyberpunk2077/mods/32370?tab=files) | REDscript | 4 | Author package supports 2.5/2.31; need current main file. |
| [Neuralware - Chipware Expansion](https://www.nexusmods.com/cyberpunk2077/mods/19798?tab=files) | REDscript | 3 | Exact current author package needed. |
| [Stealthrunner](https://www.nexusmods.com/cyberpunk2077/mods/7616?tab=files) | REDscript | 1 | Exact current author package needed. |
| [DigitalVixen Core](https://www.nexusmods.com/cyberpunk2077/mods/28390?tab=files) | REDscript | 2 | Exact current author package needed; keep compatible dependencies. |
| [Night City Remembers](https://www.nexusmods.com/cyberpunk2077/mods/29008?tab=files) | REDscript | 1 | Exact current author package needed. |
| [Minimap Widgets](https://www.nexusmods.com/cyberpunk2077/mods/17477?tab=files) | CET | 3 | Exact current author package needed. |
| [Immersive Third Person - Best Of Both Worlds](https://www.nexusmods.com/cyberpunk2077/mods/32203?tab=files) | CET | 3 | Use actual 2.5 main release, not compatibility addon/translation. |
| [Drone Companions Revamp](https://www.nexusmods.com/cyberpunk2077/mods/23980?tab=files) | CET | 1 | Use author 2.5 main file, not archived 2.31 edition. |
| [Native Interactions Framework](https://www.nexusmods.com/cyberpunk2077/mods/21422?tab=files) | CET | 2 | Current author source adapted; need exact Nexus release archive for final match. |
| [Blowout Jobs - GigCore](https://www.nexusmods.com/cyberpunk2077/mods/30988?tab=files) | CET | 1 | Core main file, not separate career mods. |
| [AutoLoot](https://www.nexusmods.com/cyberpunk2077/mods/5202?tab=files) | CET | 2 | Original author AutoLoot, not third-party replacement. |

After receipt: verify exact files, inspect pristine and generated sources, use existing generic-first pipeline and actual SCC 0.5.32 or LuaJIT checks; adapt only failed structural recognition with preserved behavior, reject removed gameplay operations narrowly. Reconcile all 35 supported-associated rule IDs; 120 other IDs remain out of this immediate batch. No public unofficial port work.

- [Native Interactions author-source CI GREEN 46888839908](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/actions/runs/46888839908), job 143487110270, generator commit `fd8ee10f68c52082580e2cc17545364130e9ca02`: published managed Resolver, actual pinned current author source and historical pristine each generated both existing NIF rules; repeats emitted zero, custom source passed, changed author scene-ID hide predicate refused. Emitted LuaJIT worker scene selection and exit reconciliation passed for positive author scene ID 200 and historical boolean 1. Existing worker ownership and BLM/IFP contracts passed. Exact Nexus release/source equivalence, additional NIF partial-state proof and live gameplay remain outstanding. No claim of new performance measurements.

### Executable status after this batch

| Scope | Owners | Rule IDs |
|---|---:|---:|
| Exact author 2.5 release archives — generated and CI checked | 2 | 3 |
| Current NIF author source — generated and CI checked, exact Nexus release pending | 1 | 2 |
| Cyberware-EX — changed upstream operation reviewed, exact release pending | 1 | 1 |
| Other supported owners — current author archives required | 14 | 29 |
| **Total author-supported shortlist** | **18** | **35** |

No new IDs, no unofficial port work, no native rebuild. The other 120 semantic IDs remain intact. One private intake of 16 remaining release archives is sufficient to continue the existing owner validation work; no full 2.5 collection needed.

## Private 2.5 batch intake — 2026-12-02

User supplied extracted packages, private source commit `e160287dfff1287499a49305de39074d221a7a53`, path `1_batch_of_mods_for_2.5/`. All 16 requested owner names located (1,171 .reds and 125 .lua (1,371 total r6 files including non-script assets)). Original archive/file-ID metadata was not supplied, so this is a user-supplied extracted source pin rather than independently attested Nexus archive provenance. Native Interactions' entire 45-file Lua tree matches the already-tested upstream author commit `8f113451f5073603f90ad4444c514a88f320f01b` by relative path and Git blob identity, no missing/extra Lua files. Existing positive author-source evidence therefore covers the actual supplied Lua bytes. Additional partial empty-pin contract is pending.

Minimap Widgets and Drone Companions have REDscript owners in this batch but no matching CET Lua owner. Their four existing CET rules are retained; actual old/new source comparison is required before classifying operations as removed or portable. The ITP package contains Lua, REDscript and native plugin payload; do not infer native ABI or behavior from Lua syntax.

Existing semantic-release TXT checkpoint expanded to test the supplied NIF source and partial state, perform current AutoLoot/GigCore/ITP generation + LuaJIT syntax + repeat discovery with synthetic test admission, and independently establish the full supplied stock REDscript SCC 0.5.32/provider baseline using the existing private fixture and provider proof. No source generators changed, no new semantic IDs, no public mod files or raw compiler logs. This checkpoint is discovery/partial proof, not full acceptance; missing rule emission requires actual source inspection, and stock SCC rejection must be classified before generated compilation. CI requested; results not yet observed.

Cyberware-EX actual supplied `CyberwareEx.Global.reds` independently inspected: the `ToggleSprint` registration remains, but the PlayerPuppet OnAction wrapper now handles IconicCyberware press/hold/release and delegates other actions. The quickhack UI has its own context_help release handler, not the old player pad-release branch. Existing injector's scoped PlayerPuppet witness cannot admit this version and must refuse the old operation without touching the new author behavior or registration. Added a private actual-source CLI refusal contract using the current runtime ABI and requiring `CW_INPUT_OWNER_WRAPPERS_MISSING_OR_AMBIGUOUS`, zero edits and no .reds output. This is a source-inspection finding until the contract executes; not a mod incompatibility finding. Historical rule stays intact. Independent stock SCC and CET discovery steps run even if a sibling behavioral contract fails. The atomic source-checkpoint ref update did not expose a run in repeated GitHub listings, so use a separate existing TXT trigger commit, not a workflow-dispatch or new workflow. Results pending.

### Uploaded-batch CI #5/#6 — observed failure, diagnostic correction

[Run 46922274617](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/actions/runs/46922274617) and [run 46922828831](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/actions/runs/46922828831) both RED (CET job; second run job 143609002105). All previous BLM/IFP/NIF contracts passed, including actual supplied NIF empty-pin partial completion and repeat. Actual Cyberware-EX scoped refusal passed in second REDscript job 143609001529, zero output. Actual SCC 0.5.32 provider-only compile succeeded (18,693,032 bytes), supplied 1,171-file stock stack rejected: 62 unresolved imports, 51 unresolved types, 134 unresolved references, 13 unresolved methods, 9 unresolved members, plus other diagnostics. REDscript job success means the diagnostic experiment completed, NOT stock compiled. No generated REDscript or gameplay proof.

New CET probe failed AutoLoot LuaJIT syntax, GigCore/ITP missing stdout JSON; original harness suppressed exact parser/CLI failure. CLI intentionally returns an error on no applicable transforms, and emits structured error on stderr. Corrected probe: classify actual stderr, admit only exact clean no-op on repeat with no output/refusal, not stock; parse emitted Lua bytes without a UTF-8 text assumption; report bounded parser category/line, known file identity, stock vs emitted failure, applied rules and controlled injector labels. All actual syntax and repeat assertions retained. This is diagnostic work, not a confirmed generator fix. Re-run only the existing focused checkpoint. No production change.

### CP2.5 Chipware owner migration — implementation batch

Actual supplied `ChipwareExpansion` owner contains byte-identical target scripts for the existing throughput, combat-cache and perk-memo stages (chipPerkUnlock, flashAndThunderclap, wreckingBall, kerenzikovUpdate); comparison to the prior private corpus is evidence only, not a generator hash gate. Their method-level admission remains authoritative. Previous generators silently skipped the renamed folder or emitted helpers into the historical owner. Adapted all three source generators and canonical composer ownership: select the live old/new root, derive helper paths from it, recognize a uniquely defined helper in installed or already-composed files including relocation, refuse duplicate owner roots/helpers, retain existing structural checks. Added memo renamed/relocated/idempotence/duplicate-owner contracts. No new rule ID or historical source transplant. Actual C# build, generated-output proof, partial/repeat behavior on both owners and SCC remain pending; do not claim release validation until executed.

### CP2.5 uploaded CET compatibility implementation

- AutoLoot: current author UI is a proven local module rather than the historical member; recognize both, retain the existing default-action subscriber lifecycle and generic registrar names. The actual press handler writes its last-action state for every press before filtering, and releases consult that state. The old finite route could miss unrelated presses; use the existing shared router's wildcard when that exact source witness is present, preserve known old finite installations by upgrading the original router table, and retain finite routing for source without that state. This is a correctness correction within the existing rule, not a new native rule or claimed speedup. 
- GigCore: existing shared-board stage now recognizes the two independently installed getter rewrites and completes the missing invocation-local getter/declaration where its scope/order is proved. Accept CRLF; refuse cache ownership/lifetime drift. Original phone, marker, NPC, damage and authoring bridge stages retained.
- ITP: actual supplied author pending and FPP guard functions have the same empty-state exits. Existing rule now completes independent missing guards even when earlier stages already exist, rejects duplicate calls, and preserves CRLF and detached-worker ownership. Literal/latch and routing/Dedra stages unchanged. No claim that all existing author source stages generate until actual CI.

No new semantic IDs. Chipware nested historic owner compatibility retained. Existing outstanding AutoLoot syntax failure has not yet been localized by the corrected diagnostic checkpoint. Run actual output and regression CI before acceptance; no gameplay or performance claim.

### Night City Remembers — CP2.5 deferred session lifecycle
- Existing maintenance generator now follows the author's deferred StartSessionOnChannel rather than moving work into OnSessionReady. Proves session callback, generation invalidation, original tick callback guard and current interval; preserves fallback, generation-scopes the scheduled job, and completes missing generated generation field/binding/guard. Does not change faction maintenance or other callbacks. Source implementation pending actual compilation and behavior proof.

### Uploaded semantic batch — actual combined generation proof
- Focused CP2.5 release checkpoint now runs existing generic-first canonical plan and stage over the entire supplied REDscript source tree, with the current runtime source and test-only admission. Reports rule IDs, generated files, independent stock/generated owner SCC results (supplied module-import closure), and actual repeat-generation edits. No production authorization, private source artifact or raw diagnostics. Dependency-rejected stock blocks compilation claims, never counts as compatibility. Added NCR deferred lifecycle and partial/negative tests and existing Chipware contracts to this checkpoint. CI not yet executed.

### Checkpoint #9 actual results and CET source/dialect correction

Repository-wide Actions listing reveals [run 46932463605](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/actions/runs/46932463605), source `6d47b642d9ea1c6932a69b27d14fd00510161d8a`, overall RED, CET job 143644727102 failed; REDscript job 143644727734 succeeded. Earlier #7/#8 runs 46927399511 and 46928478764 were also RED. Branch-filtered listing was stale: check unfiltered repo Actions listing before requesting any new checkpoint. Canonical REDscript generation: 157 edits / 45 files; repeat exactly 0 edits / 0 files; Chipware and NCR synthetic contracts 9+10 passed. Official SCC stock AND composed isolated owner groups compiled for ChipwareExpansion, CyberwareEx (generic only; removed operation refused), DarkFuture, DroneCompanions, QuickhackFixes, StealthRunner, CustomQuickslots. GigCore, MinimapWidgets, NCR, RedWindows and ShatteredChrome stock groups failed dependencies; combined stock still fails, generated combined compilation blocked. No gameplay or full stack acceptance. Three existing ITP rules generated and 13 emitted Lua files parsed, repeat clean. BLM, IFP, NIF previous contracts retained. AutoLoot two emitted files failed standard Lupa LuaJIT, but both corresponding untouched author files also failed at the same structural location. Actual CET upstream `213151fa22c79182922a08a44e4a44d44739d1cd` uses OpenResty GC64; historical xmake recipe `f1df1c451f7721a81367bde49879d56c57d6feb3` pins v2.1-20230119 (OpenResty source `2cf5186418b1f51b6d2e8d5f6ca486e568c06398`), Lua 5.2 compatibility, 120 upvalues and 200 locals. Standard Lupa dialect is not the shipped parser. Actual-source probe now builds that parser only, asserts its semicolon/upvalue/local-limit capabilities, parses bytes without executing author code, and refuses ANY emitted syntax error. Existing Lupa behavioral tests remain. No waiver for stock parse failures. AutoLoot current author radius stage uses nil locals, local result/items and direct guarded GetOwner instead of pcall; support exact original and radius-first source sequences while preserving the current author guard and scopes, use existing authoritative injector for completion rather than historical closure-only anchors. Tighten real callback span evidence, expected rule output, validate entire disposable overlay before applying it, check repeat owner-byte changes. GigCore diagnostic remains unclassified; capture structured owned exception frames and known failure categories without source disclosure. No production pin changes/new semantic IDs. CI pending.


### Confirmed GREEN — uploaded owner checkpoint #11 (2026-12-02)

[Run 46934249594](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/actions/runs/46934249594) completed SUCCESS, 2/2 jobs, source `542b28ba9eda0f7f108de2d92085e09423355b00`. CET job 143651400693 and REDscript job 143651400567 both succeeded. Previous run 46933953377 isolated GigCore's failure to a native runtime requirement; AutoLoot and ITP already emitted their expected rules and parsed cleanly.

- Source fix `c5b5436768ae71054cd99e4343015c617585cc9d`: native player-vector admission now requires the packaged backend. Without it, preserve the original getter for subsequent generic Lua composition; independent Lua optimization continues. Final native dependency/ownership validation is unchanged. No fake/legacy DLL, no native rebuild, no suppressed parser errors. Actual-source contract rejects native-only transforms, native payload and unsatisfied native dependency in the managed-only test.
- Current supplied AutoLoot: 2/2 rules, 4 changed owner files, 15 Lua chunks parsed. GigCore: 1/1 rule, 21 changed owner files, 32 Lua chunks parsed. ITP: 3/3 rules, 2 changed owner files, 13 Lua chunks parsed. All three repeat cases emitted zero changes with exact clean no-op diagnostics. All 60 output chunks parsed by the matched CET OpenResty dialect; previous BLM, IFP and NIF contracts also passed. Synthetic admission, not measured/live gameplay proof.
- REDscript: 157 edits / 45 files; repeat 0 edits / 0 files; Chipware and NCR owner contracts passed. Actual SCC 0.5.32 stock and composed isolated groups compiled for ChipwareExpansion, CyberwareEx (generic only; changed operation refused), DarkFuture, DroneCompanions, QuickhackFixes, StealthRunner and CustomQuickslots.
- Overall CI green means the focused contract completed, not whole-stack release acceptance. GigCore, MinimapWidgets, NCR, RedWindows and ShatteredChrome stock SCC groups remain dependency-rejected; combined stock still fails, composed combined compilation remains blocked. The DVCore owner compile selector currently omits actual DigitalVixenCore folder. No gameplay or performance claim.
- Next: include DigitalVixenCore in isolated SCC owner coverage and establish current missing script providers before claiming dependency closure. Current footstep author resolves and caches ReflectionMemberFunc (including its author-controlled miss handling) instead of historical FindAudioClass; do not graft a class cache onto it. RedWindows current Find has an author-owned ring hint, while shape/label searches use indexed loops; assess existing rule stages against those structural variants without duplicating fields or altering duplicate-ID semantics. DVC body-map pin flow needs separate proof. Retain all historical rule IDs and scoped refusals. Native CP2.5 artifact and live integration remain separate acceptance gates. Production branches untouched.

### CP2.5 REDscript current lookup/owner-coverage batch (pending CI)

- Fixed RedWindows shape/label generator at source: each method is scoped to the real RWWidget class; fields are emitted only for that independently admitted legacy cursor, not for refused sibling searches. This corrects the #11 fields-only output. Current author indexed first-match searches over public mutable arrays are not equivalent to a circular first-hit order if IDs repeat. Within the same existing lookup rule, recognize the actual synchronous read-only indexed loop with arbitrary local names and hoist only its stable invocation-local length, preserving the original index order, hit/miss, null behavior, comments and current array identity. Recognize author/manual bound completion; no added cursor/cache fields on the current indexed path. Historical accepted cursor source remains unchanged; do not claim new duplicate-ID safety for its historical ring semantics. Tests cover two current loops, one manual completed bound, drift with no ghost fields, scoped legacy field conflict, repeat and old fixtures. No new rule ID.
- Current RWWindow author retains a ring hint and exposes mutable widget references via public HitWidget/SpanBarAt. Existing historical exact-reference-cache/next-index upgrade cannot be proven to preserve the author's current first-hit ordering when IDs change or repeat. Keep its actual existing hint unchanged; report RW_FIND_AUTHOR_RING_PRESENT_NEXT_INDEX_AND_REF_CACHE_UNPROVEN. Do not mark the entire mod incompatible. The other RedWindows operations remain independent.
- Current DVC body map uses independent HitFigure window and control-window pin/config synchronization plus figure/editor visibility and cleanup. The historical single-window early exit is not safe for this flow. Explicit scoped refusal, no changes to the paired window. Item editor and status window generation remains independent. Footstep author already caches the resolved function and owns failure behavior; retain the old scoped refusal.
- Corrected actual SCC owner selector (DigitalVixenCore instead of only DVCore), assert coverage, and emit unresolved import-family diagnostics using public API namespaces, hashing unknown names. These are source heuristics including conditional imports, not SCC compatibility decisions. Actual SCC must decide required dependency closure. Research confirms RCF (Nexus 30726, CP2.31/2.5), RedLogger (31920), AudioXL (33442), RedFunctions (32312), Browser Extension (10038), Calendar (30331) and Street Location System (32912) as relevant provider candidates. Exact 2.5 source bytes not yet available for these dependencies; no historical substitutions, no fabricated release pins. Additional optional imports include Exposure, CyberEnemies and ImmersiveCyberware; do not require absent optional modules solely from a textual import. Focused existing checkpoint will run added legacy/current/sibling/refusal tests and the whole supplied canonical source + SCC diagnostic proof. No native build, no production changes, no gameplay or performance claim.

### Confirmed GREEN — CP2.5 semantic checkpoint #12

[Run 46937490233](https://github.com/giorgioherma/Gs-Cyberpunk2077_Optimizations/actions/runs/46937490233) SUCCESS 2/2, source `786e74d97cfb07ee3074aa915135113975167109`. CET job 143662813289 succeeded (all prior contracts). REDscript job 143662812242 succeeded: 45 focused unit/actual generator contracts (Chipware 9, NCR 10, RW Find 8, RW Cursors 9, DVC UI 9). Canonical actual supplied source generation 157 edits / 45 files; repeat 0 edits / 0 files. The current RedWindows indexed-bound adaptation replaces the previous fields-only output: no RW cursor refusal remains on stock or repeat, no circular reorder or new persistent fields for the current ordered searches. Historical RW Find author-ring upgrade, DVC footsteps, DVC paired-window early exit and removed CW input operation remain explicitly scoped refusals. Seven isolated owner groups compiled unchanged stock AND composed output with SCC 0.5.32. Six groups blocked at STOCK compile: DigitalVixenCore (now covered), GigCore, MinimapWidgets, NCR, RedWindows, ShatteredChrome. Full combined stock still has 62 unresolved imports, 51 unresolved types, 134 unresolved refs, 13 unresolved methods and other cascades; combined generated compilation is blocked, not passed. No gameplay or benefit measurement claim. Current exact full dependency packages unavailable to CI; author RCF 3.2.4 (https://www.nexusmods.com/cyberpunk2077/mods/30726?tab=files) needs RedFunctions 0.14.2+; current RedFunctions 0.19.1 (https://www.nexusmods.com/cyberpunk2077/mods/32312?tab=files) documents both versions. Primary new fixture inputs: RCF including its bundled script provider(s), RedFunctions, AudioXL (https://www.nexusmods.com/cyberpunk2077/mods/33442?tab=files), Browser Extension (https://www.nexusmods.com/cyberpunk2077/mods/10038?tab=files; 2.5 runtime support still unproven). RedLogger/RedConsole/RedIMGRetriever/EquipmentEx and other optional import families only if actual compiler/dependency evidence requires them; do not activate optional paths blindly. Old historical RCF files import RedData.Json and DVRCFInput, unlike current documented RedFunctions/RedRCFInput dependency architecture; don't silently reuse them. Source-only private intake, no install, no capture, no audio/archive/assets needed. Stock must compile before generated claims.

Actual Minimap Widgets CP2.5 supplied package is REDscript, no CET Lua owner. Its time and weather update functions already read GameTime once per relevant call; UpdateAllWidgets uses a scheduled callback, cached poll interval, settings revision and per-widget divisors, with event-driven immediate updates. Historical Lua time/weather and timer-first rules are not appropriate for these author-owned implementations; retain historical rules, no duplicate scheduler. Its MinimapStealthMappinController wrapper still exists, but REDscript direct field reads replace CET Lua property marshalling; historical Lua locality measurements do not establish a new REDscript hotspot. Preserve wrappedMethod, flags and current visibility logic; defer any REDscript-specific adaptation to actual measured evidence. DroneCompanions supplied REDscript owner compiles stock/generated; no supplied CET owner, inspected actual combat path uses DCR Android-specific handlers rather than old CET override. Retain the old CET rule, no unsupported language-port claim. Exact remaining source states and actual gameplay evidence outstanding. No production changes.
