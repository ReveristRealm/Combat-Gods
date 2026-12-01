# Corrupted Knight: visual setup

Everything below is **already applied** by two menu items. No dragging or attaching is needed.
Re-run them after changing values in `Assets/Game/Enemies/Editor/KnightVisualsBuilder.cs`.

| Menu | Does |
|---|---|
| Combat Gods > Enemies > Apply Knight Visuals | Armor materials, faceted helmet, horns, shoulder plates, blade trail, rock material |
| Combat Gods > Enemies > Apply Arena Look | Post-processing and dusk lighting in `EnemyTestArena` |

Note: the first menu **overwrites** the material values with the ones in the script. To keep a change
you made in the Inspector, copy it into the script.

## 1. Post-processing (URP)

Profile: `Assets/Game/Rendering/CombatGodsVolume.asset`

| Override | Setting | Value |
|---|---|---|
| Tonemapping | Mode | ACES |
| Bloom | Threshold / Intensity / Scatter | 0.95 / 0.85 / 0.65 |
| Bloom | High Quality Filtering | On |
| Vignette | Color / Intensity / Smoothness | very dark violet / 0.3 / 0.45 |
| Color Adjustments | Post Exposure / Contrast / Saturation | 0.7 / 10 / 8 |

The menu only creates this profile when it is missing. Delete the asset to rebuild it from the script.

**To use it in another scene** (for example Mossgate Shrine, which has its own profile):
1. Hierarchy > right-click > Volume > Global Volume.
2. Drag `CombatGodsVolume` into **Profile**. Set **Priority** to 1 so it wins over other volumes.
3. Select the camera the player uses > Rendering > tick **Post Processing**.
4. In `Assets/Settings/PC_RPAsset`, keep **HDR** on. Bloom needs it.

Check with the scene owner first: this changes how the whole level looks.

## 2. Materials

### Cracked armor (`CombatGods/CrackedArmor`)
A custom shader, used instead of URP Lit. The Knight's model maps its textures to flat colour swatches,
so a painted crack texture cannot work on it. The shader draws chunks and cracks from the mesh itself.
Materials are in `Assets/Game/Enemies/CorruptedKnight/Visuals/`.

| Material | Metallic | Smoothness | Glow intensity | Crack width | Coverage |
|---|---|---|---|---|---|
| KnightCrackedArmor | 0.55 | 0.38 | 2.4 | 0.055 | 0.42 |
| KnightCrackedHelm | 0.62 | 0.45 | 2.2 | 0.04 | 0.30 |
| KnightCrackedBlade | 0.70 | 0.55 | 3.0 | 0.075 | 0.70 |
| KnightCrackedShield | 0.50 | 0.32 | 2.4 | 0.05 | 0.35 |

- **Rougher metal:** lower Smoothness. **Chunkier:** lower "Chunks per unit", raise "Chunk tilt".
- **More energy:** raise Coverage first, then Glow intensity. Above about 4, cracks wash out to white.
- Flat facets come from the shader, so no hard-edged model is required.
- If you add a new mesh, it needs its rest position in UV3. The builder's `RestCopy` does this.

### Plain URP Lit alternative (other models)
Surface Opaque, Metallic 0.6, Smoothness 0.35, tick **Emission**, choose an HDR emission colour with
intensity 2 to 3, and supply an emission map that is black except for the cracks.

### Eyes
`Materials/Knight_Eye` is URP Unlit with an HDR red (5, 0.25, 0.2) so Bloom picks it up.

## 3. Components on `CorruptedKnightEnemy`

| Component | Moves | Main settings |
|---|---|---|
| EnemyBrain | movement, sight, basic attack | speed, damage, ranges |
| KnightArtsAbility | Guard, Veil, Lunge, Slam, Phantom Cleave | one header per move |
| CleaveAbility | Vortex Cleave | pull radius and speed |
| WarcryAbility | Super Armor shout | radius, duration |

Animation states are played by name from code (`Guard`, `Counter`, `Lunge`, `Slam`, `Phantom`, `Warcry`),
so no Animation Events or extra transitions are needed.

### Effects
- **Blade trail:** Trail Renderer on the sword (`Blade Trail` child). Time 0.22, Min Vertex Distance 0.35
  (long segments give the blocky look), no corner or cap vertices, width 0.42 tapering to 0.03,
  material `KnightBladeTrail` (additive). Code switches **Emitting** on only during swings.
- **Phantom Cleave:** glowing blocks hang in the air, then explode after **Eruption Delay** (0.5 s).
  Damage is checked by flat distance and angle at that moment.
- **Tectonic Slam:** five rock clusters erupt over 0.5 s; the corrupted ground hurts for **Corruption Time**
  (5 s). Rocks use `Abilities/Resources/KnightRock`. Particles are built in `AbilityVfx.cs`.
- **Deflecting Veil:** low-poly wire sphere for **Veil Time** (1.5 s). No colliders or tags to set up.

## 4. Not built yet
- There are no player projectiles or damage types. A hit from farther than **Melee Range** (3) counts as
  ranged and is reflected. When projectiles exist, call the projectile's destroy code from the same place
  (`KnightArtsAbility.Reflect`).
