# Burning Kingdom: Warden Arena verification

Implemented and applied manually in the existing Unity 6000.3.23f1 editor on 2026-10-07. No second Unity instance or startup rebuild was used.

## Applied layout

- Intact combat floor: 32.5 m radius (65 m diameter). Surviving central platform: 21 m radius. Both are level at scene Y −0.05 m.
- Arena centre: (30.8, −0.05, 151.15), unit scale. Checkpoint: (34.2, −0.05, 92.7). Fog gate: (30.8, 1.55, 118.15). The existing forecourt leads over an 18.1 m causeway into the enlarged doorway.
- PolygonDarkFantasy Cathedral demo composition: 22–28 m broken pointed arches, windows, buttresses and roof ribs, throne canopy, perimeter rubble, layered castle/city ruins. Architecture is attached to the existing moving pieces. Installed statue prefabs with unresolved mesh references are skipped; vendor files are unchanged.
- Local smoky sunset, cool fill, distant smoke/fires and sparse ash. Four street fire lights plus two broad fill lights cast no shadows. Distant city geometry does not cast shadows. Smoke/fire/ash particle caps are 64/28/96 per system. Wind and fire ambience is synthesized at runtime; listening/mix acceptance is still outstanding.

## Preservation and repeat setup

The arena-only command was run repeatedly outside Play Mode. `Preservation.txt` confirms unchanged arena, checkpoint and fog-gate poses, one generated arena/skyline/atmosphere group, and no duplicate first city-fire socket. Serialized BossLord fields differ only in the required reference to the replaced CoreSanctum component. Combat tuning, controller and sword fitting are preserved.

- BossLordBase.controller SHA256: `FB73221E189F042AEEA08FC7E5AE585F787091BE2216344E73A390961A01C2AD`.
- BossSword.prefab SHA256: `69FD13D04030ED7F06648A1002E6E14E1B22FF82BDD6DDA7D4A85188E65676D7`.
- First backup before applying this arena: `Assets/_Project/ArtDirection/00_TestBlockout_BeforeWarden_20261007_225649.unity`. Further repeat runs have timestamped backups, including `_232600`.
- Manual command: **Tools > Project Restart > Warden > Rebuild Burning Kingdom Arena Only**. Full **Setup Warden Fight** also rebuilds combat assets and should not be used for arena-only work.

## Geometry and runtime verification

`ArenaAudit.txt` passes 768 radial floor probes, three approach lanes sampled every 0.35 m, checkpoint support, radius checks, four floating runway gaps, non-overlapping recovery volumes, encounter containment, fog-gate alignment and off-centre reach. A cast 30 m from centre has 62.5 m to the opposite edge; radial waves account for the attack origin.

Runtime/editor dotnet builds and Unity import/compilation passed. Attack windup, strike and recovery timings, damage, blade reach, body scale and close movement remain authored. Long hazard coverage/lifetimes derive from CoreSanctum. Purple wall cues begin during existing windups and remain active through long waves. Core leap remains 17 m.

Live smoke results are recorded separately in `LiveSmokeReview.txt`. The review uses debug phase controls, runtime teleports and temporary high player health. It checks 60 m initial separation and pursuit, cycles all available sequence moves, exercises the real collapse transition, renders the finale and tests player death/reset. Sequence completion is not certification of a complete hazard's damage footprint.

Final arena rerun before the taller-wall follow-up: 22 sequence moves completed (12 in phase 2, 10 in phase 3), zero timeouts and zero runtime exceptions in the run's Unity log segment. Opposite-edge pursuit, collapse to the 21 m platform and player death/reset passed; player revived, arena restored and boss returned dormant. The finale was triggered and rendered; the Core finishing input was not executed. The generic `_Live.png` files now contain the subsequent taller-wall collapse review described below.

The complete cycle exposed an existing empty baked-mesh fallback for Reaper's Wheel (installed prefab existed but its mesh was unavailable). WardenArsenal.Get now returns null for an empty bake or missing ghost shader so SpectralBlade uses its existing procedural fallback. Scene teardown also no longer creates a fresh WardenAudio host when stopping an already-destroyed audio bed.

Entrance, combat and overhead composition captures are actual Unity renders. Shattered and finale views are captured in Play Mode. Temporary review cameras exclude UI and do not reproduce the main camera's post effects or certify camera behavior.

## Performance

Same 1920×1080 Game-view resolution, quality 0, 90 warm-up frames, 300 sampled frames at the entrance:

| Editor sample | Mean | Median | P95 |
|---|---:|---:|---:|
| Previous arena | 43.65 ms | 43.08 ms | 53.90 ms |
| Burning Kingdom | 48.71 ms | 48.26 ms | 56.92 ms |

Mean increased 5.06 ms (11.6%). These samples include the open editor's Scene/Game views and editor overhead; they are not standalone GPU/CPU profiling or a frame-rate guarantee.

## Taller wall-run faces — 7 October follow-up

The four wall-run slabs now have 18 m solid faces, up from 7.5 m. Their roots, original bottom edge, horizontal gaps, lower purple route lines and Core approach anchors are unchanged. The extra 10.5 m extends upward; the centre of each BoxCollider is offset by 5.25 m instead of moving the entire slab. The shattered face reaches approximately 14.8 m above the surviving platform at its centre. Wall art uses three stacked masonry courses, and vertical purple cracks extend up the enlarged face. Cathedral architecture remains attached to the moving Visual.

Both dotnet projects built with zero warnings/errors. Unity compiled/imported successfully, and the arena-only command was run manually outside Play Mode. It backed up the scene to `Assets/_Project/ArtDirection/00_TestBlockout_BeforeWarden_20261007_235426.unity`. The geometry audit passed all existing checks plus 16 direct collider rays across the lower and upper faces of the four slabs and checks of their serialized shattered height. The saved scene contains four 25.2 × 18 × 1.2 m colliders with local centre Y 5.25.

Controller and sword prefab hashes remain as recorded above. The BossLord serialized fields match the preceding scene, apart from its regenerated sanctum reference. Scene SHA256 after rebuilding and after leaving Play Mode: `8706FD9E121644FD9925B3E6359955F0E0949808F9B56176FD4F46D99836ECAD`.

Play Mode review used the existing entrance and phase-3 debug commands. The collapse moved the taller slabs and their architecture into place; the lower route stayed visible. Actual renders are saved in `Combat_TallWalls_Shattered.png` and `Overview_TallWalls_Shattered.png`; `Combat.png` and `Overview.png` show the new intact arena. `TallWallPlay.log` contains no runtime exceptions/errors during this review. Unity was left outside Play Mode with its saved scene unchanged.

This follow-up did not repeat the full signature/death/finale smoke review. Hands-on wall-run input at the new height, Core finishing input, camera clearance and performance after adding the extra masonry courses remain unverified. The performance figures above predate this taller-wall change.

## Boss pressure and weapon disappearance — 8 October follow-up

Summoned weapons now hide their full-size steel at dissolution and release crimson/ink fragments and a short expanding particle puff along the weapon's world-space length. The receding energy edge remains; the mesh no longer shrinks. The new project-owned URP shader is `Assets/_Project/Resources/Shaders/WardenWeaponPuff.shader`. Puff particles are limited to 256 and cast no shadows.

Impaler's Ring uses 3.8 m copies of the Warden's own sword (greatsword fallback), follows the player during gathering, and commits each opposite pair to a predicted escape position before its warning. Fired swords never home. Phase 3 includes its eight-sword version. Crown and Armory show their full projectile-width lanes during windup; spinning axes use their actual larger sweep radius. Guillotine's warning includes its existing 0.5 m end extensions, and the impact lights both sides of the complete floor lane.

Sword Rain predicts the actual 1.07 s small-strike arrival instead of the previous 0.4 s lead. Two thirds of primary drops target that predicted position; secondary drops bracket escape paths and cover the floor without the old player-centred exclusion bubble. Small blades are 2.8 m, the final blade is 8 m, and active small strikes are capped at 48. Damage, ordinary melee, fitted sword assets, body size, normal clip timings and individual cooldowns remain unchanged. Kiting/healing now also favours ranged pressure moves instead of suppressing them.

Worldsplitter summons a temporary 12 m sword extension and locks a centre-crossing band before its five-beat countdown. `CoreSanctum.ArenaBand` owns the same one-third floor footprint for the warning, rupture damage and side-rain exclusions. Two fronts erupt along the band while 3.4 m swords fall into the side banks. A 5 m crosswise corridor remains free of side rain, and a 1.2 s clear punish window follows the last hazards. This attack's combined hazard/recovery sequence intentionally changes; the existing finale sequence and solid central floor remain intact.

Both dotnet projects and Unity compilation passed with zero compile warnings/errors. The manual signature audit passed rotated/translated boundary and floor-area checks at both arena radii, and the imported puff shader had no shader errors. The live warning mesh covered 33.33% of the surviving floor.

The manually started Play Mode review completed 12 phase-2 signatures, 11 phase-3 signatures and ThousandBladeJudgment, with zero timeouts. It confirmed full-size mesh hiding plus live particle emission, observed 37 simultaneous rain strikes, passed 60 m pursuit, real collapse to the 21 m platform, and player death/reset. No summoned weapons, rain or ruptures remained after reset. The finale was triggered and rendered; Core finishing input was not executed. Captures include `SwordRain_Overview.png`, `ImpalersRing_Phase2_Combat.png` and `Worldsplitter_Phase3_Overview.png`.

The combat cycle had no runtime exceptions. Leaving Play Mode exposed an existing Core tether teardown error: one LineRenderer survived while its ink partner had already been destroyed, but the cleanup guarded only the first renderer. Both renderers now have independent null checks and are independently recreated when needed. After rebuilding/importing, the focused partial-destruction regression passed in Play Mode and exiting that session produced no exceptions/errors (`TetherCleanupPlay.log`). `CombatPressurePlay.log` preserves the initial discovery as well as the completed sequence cycle. The full attack cycle was not repeated for this final cleanup-only change.

No arena or controller rebuild was needed for these runtime changes. The current saved scene SHA256 remained `EFA04A8E212C0CE0326FDA0536D46189D87D546838793729DC77C85E14E17267` throughout this review; controller and fitted-sword hashes remain those recorded above. Unity was left outside Play Mode.

The smoke review uses debug phase changes, temporary high health and teleports. Its captures use temporary world-only cameras. These results do not certify ordinary walking/dodging escape difficulty, exact damage/telegraph agreement in every pose, natural combat balance, main-camera clearance, wall-run/Core finishing input or peak-combat frame time. The previous performance figures predate these new attacks; active-combat performance has not been compared.

## Aldren cinematics and airborne Worldsplitter — 8 October follow-up

The latest Worldsplitter supersedes the earlier 12 m extension described above. Aldren teleports 12 m above the opposite arena edge, manifests a 55 m sword following his animated fitted blade, and releases the central-third rupture with side-bank sword rain. A temporary combat-camera adjustment keeps the airborne silhouette and floor warning in view without locking player input or fading the HUD. After the hazards finish, an arrival warning precedes a teleport beside the player and the three authored ThreeCut attacks. The separate 17 m Core leap, normal melee reach and fitted sword asset are preserved.

Five story sequences now use a Cinemachine camera, animated 2.39:1 black bars, HUD fade, subtitles and reversible player input/capsule locks:

- Intro: approximately 15.3 s. Final doors open, Aldren waits backturned with his sword planted, the protagonist approaches, Violet and Crimson pulses answer each other, Aldren looks toward the Core, draws his sword, says “So it survived.”, turns and presents his title. A one-second control interval precedes pursuit.
- Phase 2: approximately 4 s. Stagger, dropped sword, chest suppression gesture, violent pulse, floating stone, peeling shards, spectral swords, brief lift and heavy landing. No dialogue.
- Phase 3: approximately 21.1 s. One-knee false victory and silence, protagonist approach and triple Violet warning, arena fracture, failed chest suppression, orbiting cathedral fragments assembling into armour, rising greatsword, weighted catch, world strike, actual arena collapse and purple traversal activation. “Then come.”
- Desperation: approximately 8.1 s of camera ownership. Aldren stops resisting, rises with architecture, the player briefly lifts then stabilises with a Violet burst. “Then let it end.” The existing End of the Warden remains playable. The smoke report’s 9.42 s includes its final capture wait; it is not the control-lock duration.
- Ending: approximately 19 s after the last visual correction. Actual attack input is required after the Core leap; leaping alone no longer finishes the fight. Brief hit-stop and Core-colour isolation, crystal fractures and white flash, sword landing first, Aldren descending onto one knee, protagonist approach, sequential armour-light shutdown, “Do better than we did.”, Core extinction, staggered architectural falls, ancient machinery response, opening sealed gate and fade to black. The scene returns to the surviving court after black because no subsequent destination scene was specified.

Animation uses the installed combat clips with procedural hand/head posing and a two-bone kneeling solve. The exposed ending Core is presented in front of the intact chest mesh, and its first close-up follows the animated Core. The ordinary gameplay Core fitting is unchanged. Dialogue is subtitled; recorded voice, bespoke facial animation and gravity-driven hair/cloth animation are not supplied. Sound cues and music use the existing Warden audio system.

The royal entry doors, exit portal, opposing machinery gears and supported processional bridge are project-owned runtime additions. Opening the exit lowers the live rear wall and throne architecture; reset restores their original positions and collider states. No vendor asset, saved scene, controller or sword prefab was rebuilt for this request.

Both dotnet projects build with zero warnings/errors. Unity imported the runtime/editor changes manually in the already-open editor. The manual **Review Aldren Cinematics (Play Mode)** review passed reset during intro, all five presentation/control handoffs, the airborne 55 m sword and follow-up sequence, and continuous support plus standing-capsule clearance through the opened gate. The main review used temporary high health and debug staging; results are in AldrenStoryReview.txt, with actual Game-view screenshots Aldren_*.png and Aldren_Worldsplitter_*.png.

Focused ending reviews corrected the buried Core, fixed-camera fall close-up, premature prone death clip and missing GPU binding of the four armour-shutdown regions. The shared project-owned wire shader now declares those bone vectors as material properties; unaffected materials retain zero shutdown. AldrenEndingReview.txt records restored player/control, open gate and shader checks. Actual Game-view close-ups are AldrenEnding_*.png. Main story runtime logs are in AldrenStoryPlay.log; focused ending logs are recorded separately. The final focused ending review passed on the current code, and AldrenEndingPlay.log contains zero exception or compile/shader error lines through Play Mode exit. The full cinematic/Worldsplitter cycle preceded these final ending presentation corrections; the focused ending was rerun afterward. Existing stale Inspector errors during assembly reload are distinct from runtime review errors.

Scene SHA256 remains EFA04A8E212C0CE0326FDA0536D46189D87D546838793729DC77C85E14E17267. Controller and fitted-sword hashes remain those recorded above. Runtime additions do not require either Warden setup command. Unity was left outside Play Mode after the final review.

These debug reviews do not certify a natural full fight, hands-on wall-run or Core finishing input, exact damage/telegraph agreement in every pose, all camera clearance, gamepad input, audio mix or peak-combat frame time. The older entrance performance comparison predates this sword and the cinematic effects; active-combat performance has not been compared.
## Still requiring player acceptance

- Every wall-run route and jump at normal health, Core leap/strike input and the completed killing finale.
- Exact damage/telegraph agreement at far edges, complete projectile/wave travel and hazard gaps during ordinary combat.
- A full fight through natural phase progression; balance, animation readability, foot sliding and every camera angle near walls/throne/floating architecture.
- Gamepad controls and atmosphere audio listening/mix.
- Standalone performance under active combat; the editor entrance sample does not cover peak combat cost.

Existing AnimatorInspector stale-selection errors occurred on editor assembly reload, and existing negative-scale collider warnings elsewhere in `map/Cathedral` remain. They are separate from successful compilation and the generated arena geometry audit.
