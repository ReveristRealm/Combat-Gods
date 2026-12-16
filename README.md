# Combat Gods

A single-player, third-person hack and slash game built in Unity, made as a team project for the Final Game Design and Development course. In "The Bells of Mossgate", Ser Corwin, last of the Bellwardens, has silenced the valley's bells, and a year that cannot end has begun to rot. You are the Bellbearer: ring the bells, fight through the Corrupted Knight and the Terror Bringer, climb Frostveil Pass to the Winter Gate, and defeat the Usurper Dragon to turn the year again.

How we responded to playtesting: [Playtest feedback and response](PlaytestFeedback.md).

## Play the game (Windows, no Unity needed)

**[Download Combat Gods for Windows](https://drive.google.com/drive/folders/1ZZBVd2I_lRxXijruvndDKtUKAT7W4puU?usp=sharing)**

1. Download the Windows zip from the folder above, then unzip the **whole folder**.
2. Open it and double-click `Combat Gods.exe`. Keep the other files next to it.
3. If Windows says "Windows protected your PC", click **More info > Run anyway** (the game is not signed).
4. Follow the start screens to choose a difficulty and see the controls.
5. Press **Esc** for the pause menu, where you can quit.

## Team

- Daniel Jackson
- Poyao Tsui
- Ye Htut Maung
- Roshan Jahan

## Features

- **Story and ending:** "The Bells of Mossgate" told in story cards (opening, bells, Brookmill, the rune, Corwin's reveal, each new area, the Usurper and the ending), an on-screen objective, and a victory screen after the Usurper Dragon with Play Again.
- **Difficulty:** choose Easy, Normal or Hard at the start. It changes how much damage you take and deal.
- **Combat:** sword combo, shield block, dash, and target lock-on.
- **Weapons:** the Great Blade waits beside the village well, and the Oblivion keyblade at the Stagcrown summit. Take them, then switch weapons from the inventory.
- **Progression:** experience from kills; each level adds health and damage.
- **Characters:** Tam at the start tells the story of saving Lira, and a captive girl at the Winter Gate is freed when the Usurper Dragon falls.
- **Enemies and bosses:** slimes, turtles, Liches, Beholders, Soul Eaters, Nightmares, Chest Monsters and a Rock Golem. The Corrupted Knight guards the shrine, the Terror Bringer guards the Stone Door in the ruins, and the Usurper Dragon is the final boss after three waves at the Winter Gate. Optional: the Mire King (a giant slime) at Stillmere Lake and guardians on Stagcrown.
- **Blessings:** ring the island bell at Stillmere Lake at night for the Fox's blessing, and the Day Bell on Stagcrown Heights for the Stag's blessing.
- **Abilities:** Q spin attack and E shield charge.
- **Survival:** healing well, herbs, supply boxes, healing orbs, apples to pick, fish to catch and eat, and checkpoints (a new one after each arena you win).
- **World:** a connected route from Mossgate Shrine through Brookmill and the Autumn Ruins to Frostveil Pass, with side loops, Stillmere Lake, the Stagcrown mountain, a 12 minute day and night cycle, bells, a mill lever, guide stones, breakable crates and birds. The arenas must be won to open the way on.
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
| Mossgate Shrine | `MossgateShrine` | Start area, shrine, a bell to ring, spring waterfall and pool, and the Corrupted Knight's arena (`SpawnScenery` is added behind it) |
| Brookmill Village | `BrookmillVillage` | Village, mill, brook, healing well, Great Blade |
| East loop | `BrookmillEast` | Side loop east of the village, with a hidden bell |
| West loop | `BrookmillWest` | Spring, footbridge, lookout, stone circle, enemies |
| Stillmere Lake | `StillmereLake` | Dock fishing, the Fox shrine island and bell, the Mire King |
| Stagcrown Heights | `StagcrownHeights` | Guarded mountain north-east of Brookmill: the Day Bell and beacon (Stag's blessing) and the Oblivion keyblade at the summit |
| Autumn Ruins | `AutumnRuins` | The Terror Bringer and the Stone Door |
| Frostveil Pass | `FrostveilPass` | Snowy climb behind the Stone Door to the Winter Gate arena: three waves, then the Usurper Dragon |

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
| **E** | Shield charge when there is nothing to use: a short rush forward that bumps the first enemy for 4x a normal attack (8 second cooldown) |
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
| `Assets/AutumnRuins/`, `Assets/FrostveilPass/`, `Assets/StillmereLake/`, `Assets/StagcrownHeights/` | The ruins, Frostveil Pass, Stillmere Lake and Stagcrown Heights |
| `Assets/NewAreas/`, `Assets/Arenas/` | Area setup, progression gates, the Frostveil arena and the story cards (`MossgateStory.cs`) |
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
