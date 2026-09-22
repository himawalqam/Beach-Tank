Unity 2022.3 LTS import package

1. Copy the entire Unity_EliteEnemy folder into the Unity project's Assets folder. The editable Blender source is delivered separately as ../character_unity_fixed.blend so Unity does not import a duplicate model.
2. Keep the Textures folder beside character_unity_fixed.fbx. The FBX stores relative references to these PNG files.
3. The Editor/EliteEnemyFbxPostprocessor.cs script configures Generic rig import and creates clips named Idle, GetHit and Attack.
4. Idle loops. GetHit and Attack do not loop. Root position and rotation are locked.
5. Attack invokes Animation Event Fire at 0.500 seconds (frame 12 at 24 fps).
6. FirePoint is a child of RightShoulderCannon and its Unity local +Z points out of the muzzle.
7. Add EliteEnemyFireRelay to the prefab root. Assign its onFire UnityEvent to the projectile spawning method, or call your existing EnemyAI Fire method directly.
8. If materials are not assigned automatically, use the FBX Materials tab > Extract Materials, then assign EyeWhite, EyeRed, EyePupil and EyeCatchlight. All four use opaque PNG textures; no alpha blending is required.
