Late specialist framework, 2026-10-31

Three appended kinds preserve serialized values0–7. ConduitWarden(8, chapter11), SiegeBomber(9, chapter15), BurrowHunter(10, chapter19) each cost3. Late authored squads cap at six entries and12threat, contain at most one of each specialist, open the learning chapter's first wave with its new kind, and mix ordinary enemies. Existing eight prefab slots remain unchanged: Director explicitly clones Healer/Artillery/Leaper respectively, applies the requested runtime kind and specialist component, and holds the quota if unavailable or a same-kind specialist already lives. Repeated objective reinforcements continue using ordinary enemies.

The forked mast and external38HP sphere identify the95HP Warden; at most two same-squad living nonboss EnemyAI targets within9m receive35%reduction. Each link has an owner-held line and a0.3slease. Shooting the actual external Health node clears protection immediately, stuns the owner1.4s and gives5scaled seconds of exposed recovery. Player/facility/escort Health are never selected for support. Existing Health.ReduceDamage is used only on enemy roots; there are no other production enemy callers of this API.

The110HP Bomber carries three raised mortar barrels and a wide rack. It prioritizes Director.ProtectedFacility, otherwise its existing combat target; it must reach a clear8–28m firing lane. A1.65sinterruptible windup locks the real3.2m danger circle, then applies24damage to legal targets still inside it, followed by3.4srecovery. The marker never tracks a moving target after lock.

The100HP Hunter has a forward digging wedge and three dorsal fins. Its1.3svisible windup marks both origin and a legal dry NavMesh endpoint near the target. A0.55sunderground transit relocates only after endpoint revalidation; the2.7m20damage eruption is followed by3.6svulnerable recovery. There is no swept corridor damage or charge velocity. Interrupt, death, disable, field-rest suspension and reuse restore any hidden renderers/colliders and clear markers/links. No specialist runs its own attacking Update: EnemyAI's current ownership and interruption gates drive every Tick. Scaled-time pause explicitly cancels pending work.

Public integration: BeachEnemyArchetype.ConfigureRuntimeKind(kind); EnemyAI.BindElite(controller); BeachEliteController.Configure(kind,director,refuge), Tick(delta,targetConcealed), Cancel(). Read-only Kind/Phase/OwnsMovement/WarningActive/NodeHealth/SupportCount support inspection. BeachEliteCycle supplies deterministic Idle/Windup/Travelling/Recovery timing.

Dual-relay integration in EnemyDirector assigns two of every three ordinary planned arrivals to alternating `mission.FacilityTargetFor(spawnOrdinal)` native Health targets through `EnemyAI.ConfigureTarget(relay.transform,null)`; every third keeps player pressure. Bosses, specialists and operation-role enemies retain their targeting. Other missions return null. Existing EnemyAI→BeachEnemyBolt→HitscanWeapon required-target ownership accepts the relay's actual collider and native Health; no automatic facility damage was added.

Validation already executed without Unity calls:

- RED: production planner failed with `Missing late specialist: ConduitWarden` on check1.
- RED after planner implementation: `Missing cancellable specialist clock` on check3029.
- GREEN: `PASS enemy plan and cycle behavior:3036checks`, executing the production planner and clock, including pause/negative/NaN delta, exact release, no duplicate completion, cancellation recovery, all late chapters/waves and four mission selectors.
- Full runtime-source fallback Roslyn compile against actual generated-project Unity/package references exited0; no errors. Ordinary serialized-field compiler warnings appear outside Unity's serializer-aware pipeline. This is not an Editor import/PlayMode/build claim.

Re-run pure tests from the project root:

```powershell
dotnet run --project Docs/Testing/CombatVariety-20261031/enemy-plan-tests.csproj -p:BaseIntermediateOutputPath=D:/unityProject/Beach-Tank/.utmp/combat-variety-enemies/obj/ -p:MSBuildProjectExtensionsPath=D:/unityProject/Beach-Tank/.utmp/combat-variety-enemies/obj/
```

`enemy-runtime-validation.cs` is an external Edit Mode fixture for the existing C# host; invoke `BeachEliteValidation.Run()` after the root imports runtime scripts. It uses actual authored models, native Health, real node collider/gun damage, support limits, interruption, suspension, pause, reuse and locked-blast escape. It creates/closes only its own additive temporary scene and never saves/enters PlayMode. It has not been run by the enemy subagent.

Root runtime follow-up: on a temporary NavMesh fixture validate all three Director fallback kinds, count/cost caps, same-kind quota retained until death, Bomber choosing facility then player after facility loss, Hunter source/destination warning→relocation→one eruption→visible recovery, endpoint loss cancel, interrupt/death during transit, and pool reuse. Do not use live production saves.

Existing `BeachThreatValidation.Run()` assumes every enum value has a physical authored prefab; it now fails that assumption for the new runtime-composed kinds. Keep that limitation explicit and use the fallback-specific fixture instead. Existing first eight archetype/Agility behavior is preserved. No scenes, prefabs, packages, project settings, Editor scripts or save formats were changed by this work.

Additional root-coordinated Editor evidence: root reports the external actual-Health/ray/relay fixture passed29checks after clean Unity compilation. Both-map NavMesh and production guarded-state follow-up passed34checks; successful native Hunter Warp remains explicitly unverified because Edit Mode does not register the agent. Four actual specialist camera renders were generated. See `enemy-nav-and-visual.md`, `enemy-nav-results.txt` and the preserved initial `enemy-nav-native-limit.txt` for exact evidence and limits.
