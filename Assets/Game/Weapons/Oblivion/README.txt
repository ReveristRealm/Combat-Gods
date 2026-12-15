OBLIVION KEYBLADE - Combat Gods

New procedural, stylized 3D model inspired by the Kingdom Hearts Oblivion design.
Reference: https://www.khwiki.com/Oblivion

Open OblivionKeyblade.prefab to inspect the actual mesh. Four URP Lit materials.
Local +Y points along the blade; origin is the grip center, matching ExplorerPlayer's OHS03 socket.
Chain is static geometry, with no Rigidbody or collider to interfere with character movement.

Implemented stats are documented in OblivionStats.json (runtime values live in PlayerWeapons in WeaponStand.cs):
1.3x damage, 1.0x attack speed, +0.3 reach (2.4 total with the current player).
Use the existing four attack animations.

The visual prefab is used by Assets/Game/Player/Resources/OblivionStand.prefab.
In MossgateShrine Play Mode, OblivionSummitSpawner places the pickup inside the StagcrownHeights mountain summit, between the Stag Statue and Day Bell. Look for the purple glow / minimap marker.
Runtime hierarchy: Stagcrown Summit > OblivionStand (Summit). Placement waits for the mountain terrain and scene offset, then checks clear ground. The Great Blade remains at the village well.
Press E near the pickup to collect and equip. T opens inventory; arrow keys select a weapon, E equips it.
PlayerSwordLook swaps mesh and all four materials and restores the starter materials when switching back.
Switching is blocked during attacks, hit reactions, death and pause. Respawn retains the equipped weapon.
Ownership lasts for the current play session, matching the existing Great Blade workflow; no disk save system was added.
No map scene or purchased package was edited.
For manual placement in another scene, drag the OblivionStand prefab onto walkable ground. Its display is generated in Play Mode.

Reproducible geometry source: AgentScripts/BuildOblivionKeyblade.cs.
The builder refuses to overwrite an existing prefab.
Pickup authoring: AgentScripts/ConfigureOblivionPickup.cs.
Play Mode verification: AgentScripts/VerifyOblivionIntegration.cs (run only in a disposable test session; collects weapons and tests death/respawn).
