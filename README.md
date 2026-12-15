# Combat Gods

A single-player, third-person hack and slash game built in Unity, made as a team project for the Final Game Design and Development course. Zogratis, the King of the North, has seized Mossgate Shrine with help from the Usurper Dragon. Defeat Zogratis in the shrine court, then cross Brookmill Village and slay the dragon in the Autumn Ruins to win. Along the way you can explore side areas, fight optional guardians, find a better sword, and watch the day turn to night.

How we responded to playtesting: [Playtest feedback and response](PlaytestFeedback.md).

## Team

- Daniel Jackson
- Poyao Tsui
- Ye Htut Maung
- Roshan Jahan

## Features

- **Story and ending:** an opening story, an on-screen objective, and a victory screen after the Usurper Dragon with Play Again.
- **Difficulty:** choose Easy, Normal or Hard at the start.
- **Combat:** sword combo, shield block, dash, and target lock-on.
- **Weapons:** the Great Blade waits beside the village well. Take it, then switch swords from the inventory.
- **Progression:** experience from kills; each level adds health and damage.
- **Enemies:** slimes, turtles, Liches, Beholders, Chest Monsters, a Rock Golem, dragons, King Zogratis and the Usurper Dragon. Two wave arenas, plus optional guardians in the side areas and on the Stagcrown mountain.
- **Survival:** healing well, herbs, supply boxes, healing orbs, checkpoints, and fish you can catch and eat.
- **World:** a connected route from Mossgate Shrine to the Autumn Ruins, with side loops, a ring route, the Stagcrown mountain, a day and night cycle, bells, a mill lever, guide stones, breakable crates and birds.
- **Interface:** health bar, compass, mini map and full map, controls guide with pictures, pause menu with audio settings, and a death message.

## Requirements

- **Unity 6000.6.0f1** (Unity 6) with the Universal Render Pipeline. Other versions may rewrite project files.
- **Git LFS**, because images and some large assets are stored with it. Run `git lfs install` once, before you clone.

## Getting started

1. Clone the repository and open the folder in Unity Hub with the version above.
2. Let Unity import the project. The first import takes a while.
3. Open `Assets/Scenes/MossgateShrine.unity` and press **Play**.

The other scenes load next to Mossgate while you play, so always start from `MossgateShrine`. All scenes used in the game are in the build scene list (`File > Build Profiles`).

## The route

| Area | Scene | What's there |
|---|---|---|
| Mossgate Shrine | `MossgateShrine` | Start area, shrine, a bell to ring, spring waterfall and pool (`SpawnScenery` is added behind it) |
| Brookmill Village | `BrookmillVillage` | Village, mill, brook |
| East loop | `BrookmillEast` | Side loop east of the village, with a hidden bell |
| West loop | `BrookmillWest` | Spring, footbridge, lookout, stone circle, enemies |
| Autumn Ruins | `AutumnRuins` | Final arena and the Usurper Dragon |
| Stagcrown Heights | `StagcrownHeights` | Mountain trail north of the east loop, with a chest at the top |
| Ring route, wider Mossgate | `RingRoute`, `MossgateWider` | Extra trails and meadows |

Side areas and extra scenery are separate scenes that load when their neighbour loads. To play without one, remove it from the build scene list.

## Controls

| Input | Action |
|---|---|
| **W A S D** | Move |
| **Mouse** | Look |
| **Left Shift** | Sprint |
| **Space** | Jump |
| **F** | Dash |
| **Left mouse button** | Sword attack (click again for a combo) |
| **Right mouse button** (hold) | Block with the shield |
| **Tab** or **middle mouse button** | Lock on to an enemy |
| **R** | Switch the locked target (**Z** goes back) |
| **E** | Shield charge when there is nothing to use: a short rush forward that bumps the first enemy for 1.5x a normal attack (8 second cooldown) |
| **Q** | Spin attack: spin for 5 seconds, hitting nearby enemies for 1.2x a normal attack each turn (10 second cooldown) |
| **E** | Use, read, take, fish; equip or eat in the inventory |
| **Q** | Stop fishing (inside the fishing spot) |
| **T** | Open the inventory |
| **N** | Full map |
| **Shift + T** | Skip to the next time of day |
| **Esc** or **P** | Pause menu (controls, audio, quit) |
| **M** | Mute or unmute the music |

The same controls are shown in the game with pictures, at the start and under Esc > Controls.

## Project layout

| Folder | Contents |
|---|---|
| `Assets/Scenes/` | The scenes in the playable route |
| `Assets/Game/` | Player, enemies, UI, audio and shared game code |
| `Assets/MossgateShrine/`, `Assets/SpawnScenery/` | Mossgate Shrine, its atmosphere and the spawn scenery |
| `Assets/BrookmillVillage/`, `Assets/BrookmillEast/`, `Assets/BrookmillWest/` | Village and side areas, with their terrain and navigation data |
| `Assets/AutumnRuins/` | The ruins arena |
| `Assets/ANGRY MESH/` | The Meadow environment asset pack |
| `Assets/AutumnVisualTests/`, `Assets/CharacterAnimationTest/`, `Assets/MeadowCharacterComparison/` | Test scenes |
| `AgentScripts/` | Editor scripts used to set things up |

More notes on enemy visuals: [Slime](Slime_URP_Setup.md), [Turtle Shell](Turtle_URP_Setup.md), [Corrupted Knight](CorruptedKnight_URP_Setup.md).

## Working on the project

- Make a branch for each piece of work, and open a pull request into `main`.
- Terrain, navigation and scene files are mostly binary and Git cannot merge them. Before you change one, check that nobody else is working in the same scene.
- Do not commit local setup files such as `.vscode/settings.json` or changes in `Packages/` that only add your own tools.
- Do not change the `guid` lines in `.meta` files. Scenes use those IDs to find their assets.
- After changing level geometry, check that the enemy navigation still covers where enemies should walk.

## Credits

- **Meadow Environment - Stylized Pack** by ANGRY MESH (paid asset pack: check its license before sharing the repository publicly)
- Models and textures from KayKit, Kenney, Quaternius, FertileSoil and Polyart (RPG Tiny Hero Duo, RPG Monster DUO)
