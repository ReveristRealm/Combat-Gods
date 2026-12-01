# Combat Gods

A single-player, third-person hack and slash game built in Unity, made as a team project for the Final Game Design and Development course. You start at the Mossgate Shrine, walk through Brookmill Village, and fight your way to the Autumn Ruins arena. Along the way you can explore side areas, fight enemies, and watch the day turn to night.

> Work in progress. Expect rough edges.

## Team

- Daniel Jackson
- Poyao Tsui
- Ye Htut Maung
- Roshan Jahan

## What works today

- **Combat:** sword attacks with a combo, and blocking with a shield.
- **Enemies:** Slime, Mini Slime, Turtle Shell and Corrupted Knight, each with their own abilities. A Spring Beholder and a Stone Circle Chest Monster guard the west loop.
- **Health bars** in the game world.
- **Pause menu**, background music, and footstep and damage sounds.
- **World:** a connected route from Mossgate Shrine to the Autumn Ruins, with side loops to the east and west, a spring waterfall behind the spawn point, and a day and night cycle.
- **Compass bar** at the top of the screen.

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
| Autumn Ruins | `AutumnRuins` | Arena at the end of the route |

Side areas and extra scenery are separate scenes that load when their neighbour loads. To play without one, remove it from the build scene list.

## Controls

| Input | Action |
|---|---|
| **W A S D** | Move |
| **Mouse** | Look |
| **Left Shift** | Sprint |
| **Space** | Jump |
| **Left mouse button** | Sword attack |
| **Right mouse button** | Block with the shield |
| **E** | Ring a bell when you are near one |
| **T** | Skip to the next time of day |
| **Esc** | Pause menu |
| **M** | Mute or unmute the music |

## Project layout

| Folder | Contents |
|---|---|
| `Assets/Scenes/` | The scenes in the playable route |
| `Assets/Game/` | Player, enemies, UI, audio and shared game code |
| `Assets/MossgateShrine/`, `Assets/SpawnScenery/` | Mossgate Shrine, its atmosphere and the spawn scenery |
| `Assets/BrookmillVillage/`, `Assets/BrookmillEast/`, `Assets/BrookmillWest/` | Village and side areas, with their terrain and navigation data |
| `Assets/AutumnRuins/` | The ruins arena |
| `Assets/ANGRY MESH/` | The Meadow environment asset pack |
| `Assets/AutumnVisualTests/`, `Assets/CharacterAnimationTest/`, `Assets/MeadowCharacterComparison/`, `Assets/LocalPlaytest/` | Test scenes and playtest helpers |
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
