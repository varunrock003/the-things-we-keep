# Shruti's UI Integration Guide

Branch: final/shruti-ui-polish
Test scene: Assets/FinalGame/Shruti/Scenes/FinalUI_Shruti.unity
Script: Assets/FinalGame/Shruti/Scripts/FinalUIController.cs

## Prefabs (Assets/FinalGame/Shruti/Prefabs)
| Prefab | Purpose |
|---|---|
| PF_FinalGameUI | Main menu, controls, pause, settings, HUD, journal, reward popup and ending screen. Has FinalUIController attached. |
| PF_InteractionUI_Final | Restyled copy of PF_InteractionUI. Assign it to SpiritUIBridge in place of the original. |
| PF_DialoguePanel | Styled dialogue box for Abdullah's DialogueManager. |

Do not include UITestCanvas, DialogueStylePreview, test buttons, the EventSystem or the Main Camera from the test scene.

## Methods to call on FinalUIController
| Gameplay event | UI method |
|---|---|
| Change current objective | SetObjective(string) |
| Kitchen memory recovered | UnlockMemory("recipe") |
| Living room memory recovered | UnlockMemory("photograph") |
| Bedroom memory recovered | UnlockMemory("melody") |
| Final letter recovered | UnlockMemory("letter") |
| Player discovers a clue | AddClue(string) |
| Final dialogue completed | ShowEnding() |
| New game | ResetProgressUI() |

Duplicate memories are ignored. The HUD counter counts recipe, photograph and melody (X/3). The letter is tracked separately in the journal.

## Events to connect (currently empty)
| Event | Required integration |
|---|---|
| onPlayRequested | Start a new game and opening narrative |
| onRestartRequested | Reset all puzzles, player position and progress |
| onMainMenuRequested | Return to the main-menu state |
| onGameplayInputChanged(bool) | Enable or disable movement and possession |

## Integration notes
- Untick Preview Mode on the production prefab.
- When Abdullah's dialogue or a puzzle panel opens, call SetExternalModal(true). Call SetExternalModal(false) when all of them close.
- PF_DialoguePanel: put it under NarrativeCanvas, connect SpeakerName and DialogueText to DialogueManager, and connect ContinueButton to NextLine().
- Remove or suppress the old controller's duplicate debug prompts.
- Esc pauses and Tab opens the journal. These use the old Input class.
- The UI does not freeze gameplay by itself. The GameManager must respond to onGameplayInputChanged.
- The independent tests do not prove that gameplay restart and pause work. They need integration testing.
- The project now includes Assets/TextMesh Pro (TMP Essentials). Keep one copy when merging.

## Credits
Fonts, icons and licences are listed in AssetCredits.md.