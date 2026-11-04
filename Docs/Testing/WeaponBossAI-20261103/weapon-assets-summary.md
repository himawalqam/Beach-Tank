# Native weapon asset verification

Completed in the existing Unity Editor on 2026-11-04, Edit Mode only.

- Slot 1: `SurfSMG.prefab`, stable GUID `e746f73ffc36721458e1198aeec6772a`, native Assult Rifel 2.
- Slot 2: `CoralShotgun.prefab`, stable GUID `5db75bbaf413f2c41995b7f29d3c8a79`, native Launcher 1.
- Slot 3: `CoastalPrecision.prefab`, stable GUID `ca67e99349acc3c45bef8993dddc13e4`, native Assult Rifel 3.
- Existing wrapper roots and contact-marker identities retained; native mesh/material instances replaced through PrefabUtility.
- All 11 compatible UserCharacters prefabs now reference these actual wrappers in their serialized models[1..3]. Existing character catalog references and trial selection therefore use the same models.
- Main menu shop component still references Weapon1/2/3.png, now native 1024x512 renders, with their existing texture GUIDs unchanged. No scene save was needed.

`BeachExoticWeaponAssets.Validate()` passed native source, material, marker, all-11 binding and missing-script checks. `CaptureEquipped()` produced nine full-body images for Futaba, Tactical and Yong with the three weapons, using the existing animation graph and IK.

An initial physical contact assertion exposed a 0.1204266 metre left-hand/model-grip error for Tactical. `BeachWeaponVisuals.Select` now omits the old model-specific contact correction only for slots 1–3. Repeated capture checks measured physical grip error below 0.00005 metres in all nine fixtures. Slots 0 and 4 retain the prior correction path. Rendering frames actual baked skin vertices to avoid inflated import bounds.

`weapon-preservation.txt` records identical SHA256 values for all 23 protected files and unchanged slot0/4 serialized references across all 11 character prefabs. The protected files include source URP mesh/material prefabs, rifle/electric/IronGuard wrappers, Polyart player prefab, and shop0/4/5 images. No scene or character catalog asset changed.

Unity's supported prefab save also updates PlayerAnimation serialization to its current class shape: two obsolete transition fields disappear and four empty nativeIdleBody curves are written. Existing live animation settings remain unchanged.

Final Editor state: compileFailed=False; Console errors=0; only BeachMainMenu loaded, active and clean; PlayMode=False. No full-battle, device performance or gameplay-balance claim is made by these asset checks. The global SaveAssets call was removed from the helper to avoid saving unrelated dirty assets.
