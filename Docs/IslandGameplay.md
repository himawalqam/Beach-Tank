# Island gameplay changes

Unity 2022.3 / existing URP and AI Navigation. No extra packages, downloaded assets or physical bullets.

## Environment

`GameplayEnvironment` contains four solid perimeter walls, a `WaterSurfaceProbe` copied from the existing water mesh, and `WaterRefuge`. Original Geometry and baked NavMesh are preserved. The probe is on Ignore Raycast, excluded from future navigation builds, ignored by the player CharacterController and camera collision query. The original water mesh has two height levels; the refuge checks feet against the actual water surface rather than treating its whole bounding box as water.

Water grants concealment immediately. Enemies cancel charging, stop updating the player's position, search only their last seen land position, then resume patrol. Spawning pauses while concealed. Recovery begins 2 seconds after entry, restores 0.5% maximum health per second, and pauses for 4 seconds after damage. Full health retains concealment but hides healing effects. Dead characters cannot heal. The existing player max health is unchanged.

## Enemy AI

Three distributed roles: skirmisher (small lateral movement), flanker (larger side approach), sentinel (holds a more distant firing position). Low health triggers retreat. Vision checks range, acquisition angle and raycast line of sight; last known position expires after 5 seconds. Agents choose separate golden-angle approach slots and repel nearby neighbors. NavMesh avoidance priorities, height, speed, attack cadence and hover phase differ per instance. Path decisions are staggered around 0.3 seconds rather than recalculated every frame. Destinations and sampled path segments must stay inside the arena and the prefab's habitat, and the NavMesh path must be complete. The current bake already has disconnected sea / land regions; no new links, areas or rebake were added.

`EnemyHabitat` is the prefab identifier / configuration component, avoiding name-based checks or a shared gameplay Tag. Swarm08: Water, spawn weight 0.2, water population cap 2, preferred player distance 6–16m, height 0.8–1.8m above the actual water surface. Swarm09PA: Land, weight 0.8, land cap 8, distance 15–25m, height 0.9–2.5m above the NavMesh. Heights are independently randomized per instance with an additional 0.1m bob. If the player is inland and no sea lies in the preferred range, Swarm08 samples within 8m of the nearest navigable sea point (nearest-sea search capped at 80m); it never falls back to dry land. At the current start position, nearest navigable sea is about 31m away. Spawn weights are relative selection weights, not a guaranteed per-wave ratio.

For new enemy prefabs, add `EnemyHabitat`, choose Land / Water, configure weight / habitat population cap / spawn distances / height range, then add the prefab to `EnemyDirector.enemyPrefabs`. The existing baked NavMesh must include that habitat. Base speeds remain 2.8 and 3.1, each varied by 15%; flankers gain 10%. Attacks retain a 0.45s warning, locked aim point and one damaging ray per release. Cooldowns are never shorter than the configured 2 seconds.

Swarm gameplay Animator copies under `Assets/Animations` retain all vendor clips and state names but remove the unconditional demo transitions that previously chained patrol into Die. Patrol uses each swarm's MoveFWD clip; idle, attack, hit and death are selected by AI state, with actual Animator state checks. Original vendor controllers and clips remain untouched.

Original implementation inspired by [Craig Reynolds' steering behaviors](https://www.red3d.com/cwr/steer/index.html) and [DetourCrowd per-agent speed / separation settings](https://github.com/recastnavigation/recastnavigation/blob/main/DetourCrowd/Include/DetourCrowd.h). No third-party source code was copied.

Ally colliders are transparent to perception but still block the damaging shot. A blocked firing lane triggers a side-step / flank instead of losing the player and converging on their position.

## Visuals and validation

Each weapon uses five reusable renderers: three overlapping full-trajectory LineRenderers, a soft directional muzzle flash, and a fading surface-normal-oriented impact (soft core, expanding ring and three small sparks in one mesh). A trajectory grows from muzzle to hit, remains fully visible briefly, then fades; player traces are yellow and enemy traces are thicker orange. Impact scheduling belongs to each cached trace, so subsequent shots cannot postpone all impact feedback. Traces and impacts remain in world space when the weapon moves. Damage remains instant hitscan; these renderers have no projectile physics, colliders or per-shot object spawning. Healing uses one ring and three small rising plus signs, with existing HUD green feedback and a cover/recovery label. No new raster images.

The health fill and delayed trail now use opaque sprite-free horizontal filled Images, avoiding the builtin sprite's transparent padding at both ends. Reload remains one Radial 360 filled Image.

## Player movement and warning fixes

The existing CharacterController stays the sole movement owner; root motion remains disabled. Movement uses camera yaw sampled before the player's update, clamped diagonal input, acceleration / braking, SmoothDampAngle turning, a nonalloc ground probe, slope-tangent velocity, ground-only step offset and reduced air control. Scene walk / run / jump values (2 / 6 / 1.5) remain unchanged. `PlayerGameplay.controller` copies the vendor controller, preserves the upper-body combat layer and adds a five-motion 2D MoveX / MoveZ walk blend, including 45-degree aiming motion.

Patterns were referenced from Unity's [ThirdPersonMotor](https://github.com/Unity-Technologies/Standard-Assets-Characters/blob/master/Assets/_Standard%20Assets/Characters/Scripts/ThirdPerson/ThirdPersonMotor.cs), [ThirdPersonBrain](https://github.com/Unity-Technologies/Standard-Assets-Characters/blob/master/Assets/_Standard%20Assets/Characters/Scripts/ThirdPerson/ThirdPersonBrain.cs), and [OpenCharacterController](https://github.com/Unity-Technologies/Standard-Assets-Characters/blob/master/Assets/_Standard%20Assets/Characters/Scripts/Physics/OpenCharacterController.cs). No third-party controller source or package was imported.

Terrain-painted palm trees used unsupported MeshColliders. Three copies under `Assets/Prefabs/Environment` now use trunk CapsuleColliders and replace only TerrainData.treePrototypes; all 37 tree instances, their positions/scales, Terrain dimensions, Geometry transforms and the existing NavMesh asset are preserved. Original palm prefabs remain intact. Towel had two bindings of the same material for a one-submesh mesh; its duplicate binding was removed, updating all six scene instances without deleting any material asset.

Edit Mode validation menus: Tools / Combat / Validate Hitscan (27 checks), Validate Island Gameplay (39), and Validate Movement Habitats and Feedback (32). These use temporary additive scenes and synthetic receivers, never mutate the live player's health or enter Play Mode. Rendering previews under `Captures/CombatRevision-*` verify full-health fill, contrasting full-length trajectories / impacts, and the actual MoveFWD animation poses. These are Editor renders, not Play Mode recordings. Terrain / Towel warning causes are structurally checked; runtime scene processing and movement feel still need a user Play test.

Manual test: check Console after entering Play; test normal / aiming 45-degree movement, rapid turns and slopes; observe correct forward patrol animation; verify yellow / orange full shot trajectories and impacts during continuous fire; test Swarm08 sea-only patrol near the closest coast, land-only Swarm09 and varied heights; check full and low-health bar endpoints. Also walk to all four outer edges; enter/leave shallow and deep water with missing health; verify delay, slow recovery and cover label; enter water during an enemy warning; hide behind terrain/props; observe separation with 10 enemies; check hit stun, death and resumed spawning after returning to land. Live path following, animation timing and combat balance need the user's Play Mode test.
