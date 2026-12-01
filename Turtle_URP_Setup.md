# TurtleShell: visual setup

Everything below is **already applied**. To rebuild it, use **Combat Gods > Enemies > Apply Turtle Visuals**.
The menu overwrites the material values with those in
`Assets/Game/Enemies/Editor/TurtleVisualsBuilder.cs`, so make lasting changes there.

## 1. Obsidian and magma material
The model maps its textures to flat colour swatches, so painted cracks are not possible with URP Lit.
The body uses the custom shader `CombatGods/CrackedArmor`, which draws chunks and cracks itself.

| Setting (`Turtle/TurtleObsidian`) | Value |
|---|---|
| Rock colour | 0.2, 0.17, 0.22 |
| Metallic | 0.35 |
| Smoothness (low = rough) | 0.24 |
| Crack glow (HDR) | 1, 0.27, 0.015 |
| Glow intensity | 2.4 |
| Crack width / Coverage | 0.055 / 0.38 |
| Chunks per unit | 6.5 |
| Chunk tilt / shade variation | 0.4 / 0.65 |

- Rougher rock: lower Smoothness. Bigger, jagged chunks: lower Chunks per unit, raise Chunk tilt.
- The eye keeps its original material (second submesh of `Turtle/Obsidian_TurtleShell.asset`).

## 2. Making the glow brighter from C#
The shader has a **Heat** value: 0 is normal, 1 is about to burst. Heat raises brightness, lights more
cracks and speeds up the pulse. `ThermalShockwaveAbility` sets it with a `MaterialPropertyBlock`,
so only that turtle changes and the shared material is never edited:

```csharp
static readonly int HeatId = Shader.PropertyToID("_Heat");

var block = new MaterialPropertyBlock();
renderer.GetPropertyBlock(block);
block.SetFloat(HeatId, heat);          // 0 to about 1.8
renderer.SetPropertyBlock(block);
```

A second pair, **_SpotHeat** and **_Spot** (rest-pose centre and radius), heats only one area.
`DreadnoughtSnapAbility` uses it to make the neck blaze while winding up. Use `GetPropertyBlock` before
setting values, as above, so the two abilities do not erase each other.

With a plain URP Lit material you would instead set `_EmissionColor` the same way (HDR colour times
intensity), with **Emission** ticked on the material.

## 3. Bloom
Glow needs a Volume with Bloom, **Post Processing** ticked on the camera, and HDR on in the URP asset.
The test arena has all three (`Assets/Game/Rendering/CombatGodsVolume.asset`). See
`CorruptedKnight_URP_Setup.md` to add them to another scene.

## 4. Components on `TurtleShellEnemy`
| Component | What it does | Main settings |
|---|---|---|
| EnemyBrain | movement, sight, 20-damage attack | speed, damage, ranges |
| DreadnoughtSnapAbility | Dreadnought Snap | wind-up 1.5 s, damage 34, cone angle and reach, wind push 3 |
| FortifyAbility | Rebound spin, parry, flipped state | threshold, spin damage 14, flipped time |
| ThermalShockwaveAbility | three strikes, then eruption | strikes, radius, damage 24 |

No colliders, tags or Animation Events need to be set up.

## 5. For the player's combat code (not built yet)
- Heavy attack hitting the spinning shell: call `FortifyAbility.HeavyStrike()`.
- Parry system: call `FortifyAbility.TryParry(attackerPosition)`.

## 6. Dreadnought Snap effect
Built in code by `Assets/Game/Enemies/Abilities/TurtleBiteVfx.cs`; nothing to attach.

| Part | When | Change it in |
|---|---|---|
| Molten ground cracks and thin far rim (the dodge warning) | wind-up | `GroundCracks`, `Begin` |
| Rising stones, embers, mouth light | wind-up | `Charge` |
| 3D stone jaws with fangs (`Resources/TurtleJaw` material) | wind-up and strike | `BuildJaws`, `Place`, `Open` |
| Jaws slam, rubble, dust, sparks, ring, flash | bite | `Snap`, `AbilityVfx.BiteImpact` |
