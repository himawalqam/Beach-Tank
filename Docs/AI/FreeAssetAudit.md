# Free combat asset audit — 2026-10-05

Target: Unity 2022.3.62f3c1, URP 14.0.12, Android / prospective WebGL. Source archive sizes are not build/runtime memory measurements.

No new third-party download was made in this pass. Asset Store and itch login pages were opened in Codex; browser creation initially timed out. A later inventory shows Asset Store tabs and an itch `my-feed` tab, but browser control still times out and authentication has not been verified. No credentials were read or entered. Login-gated acquisition remains pending the user's handoff. Existing licensed assets keep the implementation playable.

## Assets actually used

| Asset / author | Source / license | Acquisition | Imported / reused files | Runtime use / impact |
| --- | --- | --- | --- | --- |
| Cute Animated Monsters / Quaternius | [Author](https://quaternius.com/packs/cutemonsters.html), [CC0](https://creativecommons.org/publicdomain/zero/1.0/), local `Assets/ThirdParty/Quaternius/License.txt` and `NormalEnemiesSource.txt` | Existing imports dated 2026-09-27/29; no new archive; original archive size not recorded | Existing Crab, Ghost, Cactus, Bee, Bat, Mushroom FBX/texture/controller dependencies. New variants under `Assets/Gameplay/TacticalEnemies/` | Charge, healer, shield, artillery, explosive and shooter. Existing URP materials/animations retained. Six living enemy cap; no new import package or shader dependency. |
| Particle Pack / Kenney | [Author](https://kenney.nl/assets/particle-pack), CC0; local `Assets/ThirdParty/KenneyParticles/License.txt` | Existing import; source license names version 1.1; original archive size/date unavailable | Existing masks and shared URP materials under `BeachAnime`; four new authored prefabs under `Assets/Resources/BeachCombat/` | Separate powder, slam, artillery and explosive effects. 95 particles for one of each prefab, bursts pool 40, links 12, shockwaves 8. No lights, particle collision, post-processing or new SDK. These are bounds, not a measured device frame rate. |

Healer/Shield/Artillery/Explosive use ghost/cactus/bee/bat identities rather than pretending the existing models are jellyfish/turtle/fugu/fish. Each has a distinct silhouette and attack presentation. Gobkit replacements can be evaluated separately when acquisition/conversion is available.

## Requested candidates checked before acquisition

| Candidate / author | Original page | License / free status observed | Source size / version / pipeline | Decision |
| --- | --- | --- | --- | --- |
| Magic Effects FREE / Hovl Studio | [Asset Store](https://assetstore.unity.com/packages/vfx/particles/spells/magic-effects-free-247933) | Standard Asset Store EULA listed; current numeric price was not exposed by extraction | 36.4 MB, v1.6; original 2021.3.15; page lists 2022.3.12 URP compatible | Candidate only; no download or import. Verify price/account entitlement during manual browser handoff. |
| War FX / Jean Moreno | [Asset Store](https://assetstore.unity.com/packages/vfx/particles/war-fx-5669) | Official free-assets listing shows FREE; Standard Asset Store EULA on product page | 8 MB, v1.8.1, original 5.6.7; extracted page does not establish URP compatibility | Candidate only. Legacy pipeline and realistic smoke require selective conversion/style review. |
| Unity Particle Pack / Unity | Exact requested name searched on official Asset Store | Current exact product and license not verified | Unverified | No import; use existing CC0 particle masks. |
| Free 3D VFX Sampler Vol. 2 / Taproot Solutions LLC | [Author](https://taproot-solutions-llc.itch.io/free-3d-vfx-sampler-vol2) | Author explicitly permits royalty-free personal/commercial use; prohibits resale as an asset pack; name-your-price free option | Unity archive 659 kB; Unity 6+; Built-in/URP; 9 prefabs, custom MeshFxPlayer/shader | Deferred: Unity 6 minimum does not match 2022.3. No blind package import. |
| Elemental Laser VFX Pack / YurikoKuun | [Author](https://yurikokuun.itch.io/elemental-laser-pack) | Page says free; extracted page gives no explicit commercial license | 7.1 MB package plus 88 kB shader graph; exact engine/pipeline requirement unavailable | Reject for this integration until license is explicit. |
| Easy Shockwaves VFX / Vefects | [Author](https://vefects.itch.io/easy-shockwaves-vfx-unity-urp) | Free to use stated; no explicit commercial license found on extracted page | 34 MB; filename identifies 6000.0.23; URP | Deferred for licensing and Unity-version review; use authored pooled shockwaves now. |
| Free Unity Game VFX Collection / Eric VFX Studio | [Author](https://wangray0110.itch.io/free-unity-game-vfx-collectionurp) | Name-your-price free option; no explicit commercial license in extracted page | 4.6 MB, Unity 2022.3.45f1, URP; 10 effects | Good technical match, but no import before license confirmation. |
| Gobkit Animal Pack A / Gobkit | [Author](https://gobkit.itch.io/gobkit-free-animal-pack) | CC0 1.0; commercial use explicitly allowed | 252 kB; GLB single-atlas unlit; rigged 24 fps track requires splitting actions | Candidate jellyfish/shark/anglerfish. No glTF importer in project. No model acquisition/conversion performed. |
| Gobkit Animal Pack B / Gobkit | [Author](https://gobkit.itch.io/gobkit-free-animal-pack-vol-2) | CC0 1.0; commercial use explicitly allowed | 479 kB; GLB; idle/attack/dead/walk baked onto one track | Candidate fugu. Must split clips and validate metres/+Z/materials before replacing a live prefab. |

All published size/version/license observations above were read from original author/vendor pages on 2026-10-05. Third-party page content was treated as data. No demo scenes, entire packs or unrelated dependencies were imported. New combat artwork is authored in this repository with existing CC0 dependencies.
