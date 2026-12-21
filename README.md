# The Things We Keep

**Paper Comet Studio | GAME 03 | COMP-3770 Game Architecture & Design | Fall 2026**

*Some things are never truly lost.*

## About the game

The Things We Keep is a single-player 3D narrative puzzle game set in a family home. You play as a small glowing spirit that possesses everyday objects, discovers clues and recovers memories of the family. The story emphasizes that memories become meaningful through attention, care and sharing, rather than through objects alone.

Explore a connected, dollhouse-style home from a top-down camera view. Recover three core memories to unlock the study and discover Grandmother's final keepsake.

## Gameplay

| Room | Puzzle | Memory |
| --- | --- | --- |
| Kitchen | Investigate clues and prepare a recipe | Recipe |
| Living room | Reconstruct the family photograph timeline | Photograph |
| Bedroom | Discover symbols and solve the music box | Melody |
| Study | Use the recovered memories to unlock the keepsake chest | Final letter |

The final game includes object possession, room-specific interactions, visual and audio feedback, a memory journal, an objective tracker, opening and ending dialogue, character animation, and a gated final puzzle.

### Controls

| Input | Action |
| --- | --- |
| WASD / arrow keys | Move the spirit |
| E | Possess or release an object |
| Space | Use the possessed object's ability |
| Tab | Open the memory journal |
| Esc | Pause / resume (during gameplay) |
| Mouse | Select menu options and dialogue or puzzle UI controls |

## Play the Windows build

The packaged game is intended for Windows PCs. Obtain the final Windows build ZIP from the studio's SharePoint or the repository's Releases page once it has been published.

1. Download the complete build ZIP.
2. Extract all files into a single folder.
3. Run `TheThingsWeKeep.exe` from the extracted folder.

Keep the executable, its data directory, DLLs and all other generated build files together. Unity is not required to run the packaged game.

## Build from source

**Engine:** Unity 6.3 LTS (6000.3.25f1), Universal Render Pipeline (URP)  
**Target:** Windows standalone

1. Clone this repository, including its Git LFS assets. If using Git on the command line, install Git LFS and run `git lfs pull` after cloning.
2. In Unity Hub, install Unity **6000.3.25f1** with the Windows build support needed for your target.
3. Add the existing project folder `TheThingsWeKeep/` (not the legacy `unity/` setup-notes folder) to Unity Hub.
4. Open the project and allow packages and assets to import.
5. Open `Assets/Scenes/FinalHouse.unity`.
6. Press Play to test in the editor.
7. Open File > Build Profiles, select the Windows target and verify that `Assets/Scenes/FinalHouse.unity` is enabled in the scene list.
8. Build to a separate output folder. Package the entire output directory as a ZIP for distribution.

## Technical architecture

- **SpiritMovement / PossessionController:** player input, movement, collision-aware navigation and object interactions.
- **PossessableObject:** reusable object-specific actions and event-driven interactions.
- **HouseGameManager:** shared progression, memory tracking, the study gate, reset events and input coordination.
- **HouseCameraFollow:** camera tracking through the connected house.
- **Room puzzle systems:** independent kitchen, living room, bedroom and study puzzle logic connected to shared progression.
- **Final UI and narrative systems:** objective display, menus, memory journal, dialogue and ending flow.
- **Audio and visual effects:** feedback for possession, clues, memory recovery and environmental atmosphere.

The room systems and UI communicate through Unity events so that gameplay progression does not depend directly on individual room UI implementations.

## Repository layout

| Path | Purpose |
| --- | --- |
| `TheThingsWeKeep/Assets/Scenes/FinalHouse.unity` | Integrated final game scene |
| `TheThingsWeKeep/Assets/FinalGame/` | Team integration assets, scripts, prefabs and materials |
| `TheThingsWeKeep/Assets/Scripts/` | Shared core gameplay scripts |
| `TheThingsWeKeep/Packages/` | Unity package dependencies |
| `TheThingsWeKeep/ProjectSettings/` | Unity project configuration |
| `CodeDocumentation/` | Repository code documentation |
| `Docs/` | Project planning and design records |
| `unity/` | Historical Unity setup notes |

Generated Unity cache folders and standalone build output are excluded from the source project.

## Paper Comet Studio

- **Varunteja Katakam** — core programming, game architecture, Git integration, character integration and final build.
- **Venkat Preetham Gogineni** — kitchen and living room puzzle design, implementation and room staging.
- **Shruti Bharat Dadhania** — visual design, user interface and menu integration.
- **Hassan Hamadi** — bedroom puzzle systems, audio and visual effects.
- **Abdullah** — study puzzle, keepsake chest and narrative integration.

These are primary areas of responsibility rather than an exhaustive contribution record. The milestone task tables and Git history document individual contributions.

## Milestone 5 — Final submission

The final integrated game is on the `main` branch. The final GDD, TDD, milestone analyses, task distributions, individual learning summaries and marketing website are maintained on the studio's SharePoint. The release tag identifies the submitted code version; the playable binary is distributed separately from the Unity source project.

This project was developed for COMP-3770 at the University of Windsor. Third-party assets remain subject to their respective licenses.
