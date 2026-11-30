# Slime: visual setup

Everything below is **already applied**. To rebuild it, use
**Combat Gods > Enemies > Apply Slime Visuals** (this also rebuilds the Mini Slime).
The menu overwrites the material values with those in
`Assets/Game/Enemies/Editor/SlimeVisualsBuilder.cs`, so make lasting changes there.

## 1. Faceted mesh
No Blender work is needed. The builder makes a lower-poly copy of the pack's slime
(`Assets/Game/Enemies/Slime/Jelly_Slime.asset`) by merging nearby vertices, so it keeps every animation.
The eye is left at full detail in a second submesh.
- Bigger, fewer facets: raise `ChunkSize` (0.13), delete `Jelly_Slime.asset`, then run the menu.

## 2. Jelly material (`Slime/SlimeJelly.mat`)
URP's Lit material has no Refraction option (that belongs to HDRP), so this uses the custom shader
`CombatGods/Jelly`.

| Setting | Value | Effect |
|---|---|---|
| Jelly colour | red | tint of the body and of what shows through |
| Body opacity | 0.30 | lower = clearer |
| Refraction | 0.07 | how much the background bends |
| Highlight sharpness | 0.86 | sharp glints on flat faces |
| Rim glow (HDR) | 1.5, 0.22, 0.16 | bright outline |
| Flash | 0 | driven by code for warnings |

**Requirement:** `Assets/Settings/PC_RPAsset` > **Opaque Texture** must be on (it is).
`Mobile_RPAsset` has it off, so the jelly will look wrong on that quality level until it is enabled.

Limits: you cannot see one see-through slime through another, and only opaque things show in the refraction.

## 3. Glowing core
`Slime Core` is a small faceted ball parented to the `Spine01` bone, using `Slime/SlimeCore.mat`
(URP Unlit, HDR colour 5, 1.9, 0.15). Values above 1 make Bloom glow. During Acidic Siphon the code
swells it and turns it acid yellow-green.

## 4. Post-processing
Bloom comes from a Volume with **Post Processing** ticked on the camera. The test arena has this
(`Assets/Game/Rendering/CombatGodsVolume.asset`). See `CorruptedKnight_URP_Setup.md` to add it elsewhere.

## 5. Abilities (components on the prefabs)
| Prefab | Component | Moves |
|---|---|---|
| SlimeEnemy | SlimeArtsAbility | Gelatinous Lunge, Acidic Siphon |
| SlimeEnemy | MitosisAbility | splits into thrown minis, leaves a puddle |
| MiniSlimeEnemy | MiniSlimeAbility | Coalesce, Volatile Pop |

Attack slow: the player has no attack yet. When it does, multiply its attack speed by
`PlayerSlow.AttackSpeed(player)`.
