Free 3D VFX Sampler - Vol. 2
============================

These are 3D mesh effects for Unity. Each one is a prefab made of a few
meshes - arcs, rings, tubes, shells, spikes - with textures moving across
their surfaces, plus particles for the small things: droplets, sparks,
leaves and mist. Because the shapes are real geometry, the effects hold up
from any camera angle, which a flat sprite cannot do.

Nothing is a baked recording. A MeshFxPlayer component animates every layer
from curves, so an effect can be resized, recoloured, re-timed or replayed
from code.


What is in the pack
-------------------
  Prefabs/Campfire.prefab          Campfire, loops
  Prefabs/CritHit.prefab           Crit Hit, plays once (1.40 s)
  Prefabs/Explosion.prefab         Explosion, plays once (1.40 s)
  Prefabs/Fireball.prefab          Fireball, loops
  Prefabs/FrostAura.prefab         Frost Aura, loops
  Prefabs/LaserBeam.prefab         Laser Beam, loops
  Prefabs/LightningStrike.prefab   Lightning Strike, plays once (1.40 s)
  Prefabs/MagicCircle.prefab       Magic Circle, loops
  Prefabs/SwordSlash.prefab        Sword Slash, plays once (1.40 s)

Start with the demo scene
-------------------------
Demo/Free3DVFXSamplerVol2 Demo.unity has every effect laid out on a dark floor with its
name at its foot. Press Play to watch them. The one-shots - Crit Hit, Explosion, Lightning Strike, Sword Slash - replay after a short pause in the demo, set by Replay Delay on the scene copies; the prefabs themselves play once.


Dropping one into your scene
----------------------------
Drag a prefab from Prefabs/ into the scene and press Play.

The player on the prefab root has four settings:

  Play On Enable   start as soon as the object is enabled
  Loop             run continuously instead of once
  Replay Delay     play a one-shot again this many seconds after it ends;
                   0 plays it once
  Duration         the length of one play, in seconds

To fire an effect from a script, turn off Play On Enable and call Play() on
its MeshFxPlayer - for a hit, a cast or a pickup:

  GetComponent<MeshFxPlayer>().Play();


Render pipelines
----------------
Built on Unity 6 and checked in the Built-in pipeline and in URP, with
nothing to switch over. HDRP has not been tested.

Every material uses Taproot/VFX Mesh, which ships in Shaders/. It is written
against UnityCG.cginc and declares no lighting pass, so both pipelines draw
it as an unlit transparent surface. Its controls:

  Tint               colour multiplier (HDR, so it can go above 1)
  Intensity          overall brightness
  Surface            the texture that scrolls across the mesh
  Shape Mask         a fixed mask over the mesh's UVs; white leaves it whole
  Erosion            the noise the surface dissolves through
  Dissolve Edge      colour of the band along the dissolving edge
  Fresnel Rim        0 is off; toward 1 only the rims of domes and shells glow
  Fade Toward V Ends softens the ends of arcs, tubes and ribbons

Additive materials suit glowing effects on dark scenes. Blood is alpha
blended, so it reads on light ground as well.


Scale
-----
The effects are authored for a two metre humanoid. Scale the prefab root to
resize one; meshes and particles both follow the transform.


Making them your own
--------------------
Each layer on the MeshFxPlayer lists its renderer, when it starts, how long
it lasts, and curves over its life for scale, alpha, dissolve progress and
spin, plus a scroll speed for the surface and erosion textures. Particle
systems sit as children and are edited as usual.

Materials are shared inside an effect. Duplicate a material before recolouring
it if you only want to change one effect.
