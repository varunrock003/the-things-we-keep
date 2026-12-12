# Bedroom, Effects and Audio (Hassan)

This is my part of the final project for *The Things We Keep*. It covers Leena's bedroom, the music box puzzle that unlocks the **melody** memory, the Spirit's visual effects, the memory recovery effect, and the house audio.

Everything I made lives in `Assets/FinalGame/Hassan/`. I didn't change any shared gameplay scripts or the main integration scene. The bedroom has its own test scene, `Bedroom_Hassan.unity`, so it can be played and checked on its own before it goes into the house.

## Contents

- [Quick start](#quick-start)
- [How the puzzle works](#how-the-puzzle-works)
- [What's in the folder](#whats-in-the-folder)
- [Prefabs](#prefabs)
- [Putting it in the house](#putting-it-in-the-house)
- [Rebuilding](#rebuilding)
- [Testing](#testing)
- [Performance](#performance)
- [Credits and licences](#credits-and-licences)
- [Hours](#hours)

## Quick start

1. Open `Assets/FinalGame/Hassan/Scenes/Bedroom_Hassan.unity`.
2. Press Play.
3. Walk the Spirit through the door on the left into the bedroom.

| Key | What it does |
|---|---|
| W A S D or arrow keys | Move the Spirit |
| E | Possess the closest object, or release it |
| Space | Use the possessed object (read, reveal, tilt, nudge, press symbol) |
| A / D while on the music box | Turn the symbol dial |
| F9 | Reset the whole room (testing only) |

The HUD always shows what you can do with the object you're near, so you don't need to remember any of this.

## How the puzzle works

The music box on the dresser is locked by a dial with five symbols: Moon, Star, Sun, Heart and Cloud. Three of them are hidden around the room, and the diary tells you where they are and what order they go in. Heart and Cloud are decoys.

1. **Read the diary** on the bed. It says the box only opens if you tell it about "one whole night, from beginning to end", and that the night is hidden in three places: where the lamp keeps watch, behind the painting by the window, and under the wooden elephant.
2. **Possess the bedside lamp and reveal it.** A glowing moon shows up on the wall behind it.
3. **Possess the painting and tilt it.** It swings on its nail and shows a star drawn on the wall.
4. **Possess the wooden elephant and nudge it.** It shuffles over and there's a sun carved into the floor underneath.
5. **Enter the symbols on the music box.** The second diary page gives the order without saying it outright: the one that rises when Grandma turns the light down (moon), then the tiny ones you wish on once it's dark (stars), and last the one that says the night is over (sun).

The answer is **Moon, Star, Sun**.

A few things worth pointing out:

- **Wrong answers.** If the order is wrong, the slots flash red, the box shakes, a sound plays and a message suggests rereading the diary. The slots clear after a second and you can try again straight away. There's no limit on tries.
- **Getting it right.** The lid opens, the slots glow gold, the melody plays, the little dancer comes up and spins, and the memory recovery effect goes off with a "Memory Recovered" banner.
- **No double rewards.** The reward only fires once. After that, Space just plays or stops the melody. Only a room reset re-arms it.
- **Stuck players.** If nothing happens for 90 seconds, a hint pops up for whatever they haven't done yet.

All the objective, hint and diary text is temporary. It's on the components as plain fields, so whoever finalises the narrative can just change it in the Inspector.

## What's in the folder

| Folder | What's in it |
|---|---|
| `Scripts/Puzzle` | `MusicBoxPuzzle` (the logic), `MusicBoxController` (input, visuals, sound), `SymbolClue`, `BedroomObjectives`, `BedroomRoomController`, `BedroomSymbol` |
| `Scripts/Interaction` | The verbs: `DiaryReadVerb`, `PaintingTiltVerb`, `ToyNudgeVerb`, plus `BedroomDoor` and the `BedroomVerbBase` they share |
| `Scripts/Effects` | `SpiritEffects`, `MemoryRecoveryFX` |
| `Scripts/Audio` | `HouseAudioController`, `SfxPlayer`, `KettleSteamAudio` |
| `Scripts/UI` | `BedroomHUD`, the temporary UI |
| `Scripts/Testing` | `BedroomAutoTest`, the automated play-through |
| `Scripts/Editor` | `BedroomBuilder`, which builds the prefabs and the scene |
| `Prefabs` | The six prefabs below |
| `Scenes` | `Bedroom_Hassan.unity` |
| `Models` | The furniture and props, with their textures |
| `Textures` | Floor, wall and fabric textures, the symbol icons, particle sprites and the paintings |
| `Audio` | All the bedroom, Spirit and memory sounds |
| `Materials` | URP materials. `Generated` holds the ones made for the models |
| `Settings` | Post-processing profile and lighting settings for the test scene |

The `Source~` folders hold the Python scripts that made the audio and textures. Unity ignores folders ending in `~`, so they never end up in a build.

## Prefabs

| Prefab | What it is |
|---|---|
| `PF_BedroomRoom` | The whole furnished bedroom with the puzzle, about 6 m by 5 m at 1 unit per metre. Every piece of furniture has a collider. It has `PF_MusicBox` and `PF_MemoryRecoveryFX` inside it. |
| `PF_MusicBox` | The music box on its own: dial, three slots, lid, cylinder, winding key and dancer, with the puzzle on it. |
| `PF_SpiritEffects` | Cyan glowing core with a slow pulse, soft particles, a trail, a light, and a burst plus a line to the object when it possesses or releases something. It only listens to the PossessionController, so it's completely separate from the movement and possession logic. |
| `PF_MemoryRecoveryFX` | Golden flash, ring, sparks, floating particles, a warm light and a chime. It fades out on its own and any room can reuse it. Call `Play()`, `PlayAt(transform)` or `PlayForMemory(id)` from a UnityEvent. |
| `PF_HouseAudio` | Background music and room ambience loops, plus `SfxPlayer` with the shared possess, release, interact, wrong, success, memory and door sounds. The music ducks itself while the music box plays. |
| `PF_BedroomHUD` | The temporary UI. It builds its own Canvas when the game starts, so there's nothing to wire up. |

## Putting it in the house

These steps are for the house scene on Varun's architecture branch. `HouseGameManager` already has everything this needs.

1. **Add the room.** Drag `PF_BedroomRoom` into the house and line its doorway up with the hallway. The doorway is on the room's left wall (local -x) and the front of the room is open, so add a wall there if the house camera needs one.
2. **Connect the memory.** Select `PF_BedroomRoom > Interactables > MusicBox`. On `MusicBoxPuzzle`, add a listener to **On Puzzle Completed** and point it at `HouseGameManager.AwardMelody`. The memory ID is `melody`.
3. **Connect the reset.** On `HouseGameManager`, add a listener to **On Reset Game** and point it at `BedroomRoomController.ResetRoom` on the room's root.
4. **Possessable objects.** You don't need to do anything here. `BedroomRoomController` adds the diary, lamp, painting, elephant and music box to the PossessionController's list on Start.
5. **Spirit effects.** Drag `PF_SpiritEffects` onto the Spirit as a child at (0, 0, 0). Put the old placeholder sphere's renderer in **Hide Renderers** so only the new look shows.
6. **Audio.** Put one `PF_HouseAudio` in the house scene. If the house already has music, just turn off **Play On Start**.
7. **Kettle steam.** If you want the hiss on the kettle, add `KettleSteamAudio` next to `KettleSteamVerb` and give it `Audio/kettle_steam_loop.wav`. It only listens to the verb's events, so `KettleSteamVerb` stays as it is.
8. **UI.** `PF_BedroomHUD` is only a stand-in. The final UI can drop it and listen to `BedroomObjectives.onObjectiveChanged` and `onMessage` instead.
9. **Before the final build,** untick **Debug Reset Key** on `BedroomRoomController` so F9 doesn't reset the room.

## Rebuilding

I built the prefabs and the scene from code with `Scripts/Editor/BedroomBuilder.cs`. Run it from **Tools > Hassan > Build Bedroom (All)**. It redoes the import settings, materials, prefabs and the scene in one go, but it overwrites them, so any hand edits to those get lost. Make layout changes in the builder, or only edit by hand once the layout is final.

To remake the sounds or textures, run the Python scripts (they need numpy):

```bash
python3 Assets/FinalGame/Hassan/Audio/Source~/generate_audio.py Assets/FinalGame/Hassan/Audio
```

```bash
python3 Assets/FinalGame/Hassan/Textures/Source~/generate_textures.py Assets/FinalGame/Hassan/Textures
```

## Testing

### Automated play-through

`BedroomAutoTest` plays the whole room by itself. It calls the same methods the keys do, takes screenshots, measures frame times and writes a results file. There are two ways to run it:

- **In the Editor:** select the `BedroomAutoTest` object in the test scene, tick **Run In Play Mode** and press Play. The results go to `Application.persistentDataPath/BedroomAutoTest`.
- **In a build:** start the build with `-bedroomAutoTest -bedroomAutoTestOut <folder>`. It quits when it's done, with exit code 0 if everything passed and 1 if anything failed.

Last run: **31 passed, 0 failed**.

| Area | Checks | Result |
|---|---|---|
| Room setup | Every part is in the scene and wired up | Pass |
| Entering | The door opens when the Spirit walks up, and the objective appears | Pass |
| Wrong attempt before clues | Rejected, slots clear, can try again | Pass |
| Diary | Reads to the last page, closes, objective moves on | Pass |
| Lamp | Reveal shows the moon | Pass |
| Painting | Tilt shows the star | Pass |
| Elephant | Nudge shows the sun | Pass |
| Right symbols, wrong order | Rejected, no reward | Pass |
| Right order | Box opens, OnPuzzleCompleted fires once, melody plays | Pass |
| After solving | Extra presses are ignored, reward still only given once | Pass |
| Reset | Puzzle, symbols, diary, painting, elephant, lamp and door all go back | Pass |
| Replay | Can be solved again after a reset | Pass |

### Manual checklist

These are the things I check by hand in the test scene:

- [ ] The door swings open as the Spirit walks up to it.
- [ ] Every object in the room has a collider and nothing floats or clips.
- [ ] The prompt at the bottom names the closest object and its controls.
- [ ] The diary is easy to read and Space goes through both pages.
- [ ] The moon, star and sun are easy to see once revealed, and each one fills its slot in the "Symbols Found" tray.
- [ ] Turning the dial clicks and the dial on the box turns with it.
- [ ] A wrong order flashes red, shakes the box and plays the wrong sound, and you can try again.
- [ ] The right order opens the lid, plays the melody and shows the golden effect and the banner.
- [ ] The background music drops while the melody plays and comes back after.
- [ ] Possessing and releasing shows the cyan burst and plays its sound.
- [ ] F9 puts the whole room back and it can be solved again.

## Performance

I measured these with the automated test in a release build of the test scene. Each number is the average over a few hundred frames.

**Machine:** 12th Gen Intel Core i7-12700H (20 threads), 16 GB RAM, Intel Iris Xe integrated graphics (Mesa, OpenGL Core), Linux. 1600 x 900 window, PC quality level, VSync off.

| Situation | Avg frame time | Avg FPS | 95th percentile | Worst frame |
|---|---|---|---|---|
| Spirit idle in the hallway | 6.94 ms | 144 | 8.22 ms | 17.14 ms |
| Spirit idle in the bedroom (effects, lights, ambience) | 6.97 ms | 143 | 8.09 ms | 14.39 ms |
| Memory recovery effect and melody playing | 10.91 ms | 92 | 12.19 ms | 19.60 ms |

This is on integrated graphics, so a dedicated GPU should do a lot better. The numbers move around a bit between runs on this laptop. In some runs the averages were closer to 12 ms (around 80 FPS), but it never dropped anywhere near unplayable. The memory effect is the most expensive moment because of the extra light and particles, and it only lasts a few seconds.

What keeps it cheap:

- No lightmaps. There's one evening sun with shadows, a warm fill light, and the bedside lamp. The lamp's shadow only turns on when it's lit.
- Small particle counts. The biggest burst is 60 sparks.
- 1k textures on every model.
- The walls and floor share a handful of materials, and the symbols and slots change colour through MaterialPropertyBlocks, so no extra materials get made at runtime.

## Credits and licences

### Models and textures

All the furniture, props and surface textures come from [Poly Haven](https://polyhaven.com) and are **CC0** (public domain). I used them at 1k resolution and converted the normal maps from EXR to PNG.

| Asset | Used for | Author(s) |
|---|---|---|
| ClassicNightstand_01 | Nightstand | Kirill Sannikov |
| painted_wooden_cabinet | Dresser | Kirill Sannikov |
| painted_wooden_shelves | Bookshelf | Kirill Sannikov |
| book_encyclopedia_set_01 | Books | John Malcolm |
| hanging_picture_frame_01 | Grandmother's painting, small picture | James Ray Cock |
| standing_picture_frame_01 | Family photo | James Ray Cock |
| ornate_mirror_01 | Mirror | James Ray Cock |
| vintage_wooden_drawer_01 | Chest of drawers | James Ray Cock |
| alarm_clock_01 | Alarm clock | Yann Kervran, James Ray Cock |
| throw_pillows_01 | Pillows | Serhii Khromov |
| carved_wooden_elephant | Leena's wooden elephant | Greg Zaal |
| wicker_basket_02 | Basket | Kuutti Siitonen |
| Rockingchair_01 | Rocking chair | Jorge Camacho |
| binder_notebook | Leena's diary | DaDrood |
| wood_floor | Floor, music box wood | Dimitrios Savva |
| plastered_wall_04 | Walls | Rob Tuytel |
| fabric_pattern_07 | Bedding, curtains, rug, lampshade | Rob Tuytel |

### Made for this project

These were all made for this project with the Python scripts in the `Source~` folders, so there's no outside licence to worry about:

- **Audio:** the music box melody, background music, room ambience, possess and release, interact, dial, wrong, success, memory recovered, door, diary page, toy, painting and kettle steam sounds.
- **Images:** the five symbol icons, the empty slot, the particle sprites, the evening sky in the window, Grandmother's sea painting, the meadow picture and the family photo. The picture frame models only came with a placeholder poster, so I replaced it with these.
- **Models:** the bed, lamp, music box, door, window, curtains, rug and toy blocks are built from Unity primitives by `BedroomBuilder`.

### Reused from milestone 3

The lamp uses my `LampRevealVerb` and its sounds from milestone 3. Their licences are in `Docs/milestone-3-hassan-effects.md`:

| File | Source | Licence |
|---|---|---|
| `Assets/Audio/lamp_switch_on.wav`, `lamp_switch_off.wav` | "Lamp String On-Off" by FocusBay, on Pixabay | Pixabay Content License |
| `Assets/Audio/lamp_buzz_loop.wav` | "Lamp Buzz" by an_tony, on Pixabay | Pixabay Content License |

## Hours

| Date | Task | Hours |
|---|---|---|
| | | |
| | | |
| | | |
| **Total** | | |
