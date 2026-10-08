# Coastal character conversion

`export_coastal_characters.py` converts licensed Blender Studio Rain v3.3 / Snow
v4.2 into the five coastal character FBX files. It runs Blender in background mode
with embedded rig scripts disabled. Unity Play Mode is never needed.

Download the source packages from the official pages linked in
`Assets/ThirdParty/BlenderStudioCoastal/LICENSE.md`. Unzip to:

- `.utmp/character-revision/rain/Rain v3.3/rain_v3.2.blend`
- `.utmp/character-revision/snow/Snow/snow_v4.2.blend`

Keep each source's sibling `textures` folder. With Blender 4.5 LTS:

```powershell
& $blenderExecutable --background --disable-autoexec --python Tools/Art/export_coastal_characters.py -- default summer tide pirate casual
```

The exported FBXs live in `Assets/ThirdParty/BlenderStudioCoastal`. The generated
triangle-count report lives in `.utmp/character-revision/export-report.json`.
In Unity Edit Mode, call `BeachCharacterRevisionSetup.Install()` to rebuild URP
materials, full player prefabs, portraits, catalog references and menu artwork.
The original Polyart robot prefab and portrait remain unchanged.
