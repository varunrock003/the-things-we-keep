using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;

/// <summary>
/// Plays through the whole bedroom on its own so I can test it and measure performance.
/// It does nothing unless the build is started with <c>-bedroomAutoTest</c>
/// (and optionally <c>-bedroomAutoTestOut &lt;folder&gt;</c>), or <see cref="runInPlayMode"/> is ticked.
/// </summary>
/// <remarks>
/// It calls the same methods the keys do (TryPossess, UseVerb, TurnDial, ReleaseObject),
/// checks every puzzle requirement, takes screenshots, measures frame times and writes
/// <c>bedroom_autotest_results.txt</c>. In a build it quits when it's done.
/// </remarks>
public class BedroomAutoTest : MonoBehaviour
{
    [Tooltip("Run the test when you hit Play in the Editor.")]
    [SerializeField] private bool runInPlayMode;
    [Tooltip("Height the Spirit sits at when it's moved next to objects.")]
    [SerializeField] private float spiritHeight = 1.1f;

    private readonly StringBuilder report = new StringBuilder();
    private int passed, failed;
    private int completedEvents;
    private string outDir;
    private PossessionController spirit;
    private int shot;

    private void Start()
    {
        string[] args = System.Environment.GetCommandLineArgs();
        bool fromArgs = System.Array.IndexOf(args, "-bedroomAutoTest") >= 0;
        if (!fromArgs && !(Application.isEditor && runInPlayMode))
            return;

        int outIndex = System.Array.IndexOf(args, "-bedroomAutoTestOut");
        outDir = outIndex >= 0 && outIndex + 1 < args.Length
            ? args[outIndex + 1]
            : Path.Combine(Application.persistentDataPath, "BedroomAutoTest");
        Directory.CreateDirectory(outDir);
        StartCoroutine(Run());
    }

    private IEnumerator Run()
    {
        Log("Bedroom auto test, " + System.DateTime.Now.ToString("yyyy-MM-dd HH:mm"));
        Log("Device: " + SystemInfo.deviceModel + " | OS: " + SystemInfo.operatingSystem);
        Log("CPU: " + SystemInfo.processorType + " (" + SystemInfo.processorCount + " threads) | RAM: " + SystemInfo.systemMemorySize + " MB");
        Log("GPU: " + SystemInfo.graphicsDeviceName + " | API: " + SystemInfo.graphicsDeviceType + " | VRAM: " + SystemInfo.graphicsMemorySize + " MB");
        Log("Resolution: " + Screen.width + "x" + Screen.height + " | Quality: " + QualitySettings.names[QualitySettings.GetQualityLevel()] +
            " | VSync: " + QualitySettings.vSyncCount + " | Target FPS: " + Application.targetFrameRate);
        Log("");

        spirit = FindAnyObjectByType<PossessionController>();
        var diary = FindAnyObjectByType<DiaryReadVerb>();
        var painting = FindAnyObjectByType<PaintingTiltVerb>();
        var toy = FindAnyObjectByType<ToyNudgeVerb>();
        var lamp = FindAnyObjectByType<LampRevealVerb>();
        var box = FindAnyObjectByType<MusicBoxController>();
        var objectives = FindAnyObjectByType<BedroomObjectives>();
        var room = FindAnyObjectByType<BedroomRoomController>();
        var door = FindAnyObjectByType<BedroomDoor>();
        var effects = FindAnyObjectByType<SpiritEffects>();
        var memoryFx = FindAnyObjectByType<MemoryRecoveryFX>();
        var clues = FindObjectsByType<SymbolClue>(FindObjectsSortMode.None);

        Check(spirit != null && diary != null && painting != null && toy != null && lamp != null && box != null &&
              objectives != null && room != null && door != null && effects != null && memoryFx != null && clues.Length == 3,
            "All bedroom components present (3 symbol clues)");
        if (failed > 0) { Finish(); yield break; }

        MusicBoxPuzzle puzzle = box.Puzzle;
        puzzle.OnPuzzleCompleted.AddListener(() => completedEvents++);

        yield return new WaitForSeconds(2f);
        yield return Measure("Idle, Spirit in hallway", 300);
        yield return Shot("hallway_start");

        // 1. Enter the room through the doorway.
        MoveSpirit(new Vector3(-4.2f, spiritHeight, -1.4f));
        yield return new WaitForSeconds(0.6f);
        MoveSpirit(new Vector3(-1.2f, spiritHeight, -0.9f));
        yield return new WaitForSeconds(1.5f);
        Check(door.IsOpen, "Door opened when the Spirit approached");
        Check(objectives.CurrentStage == BedroomObjectives.Stage.Investigate, "Objective set on entering: " + objectives.CurrentObjective);
        yield return Shot("entered_room");
        yield return Measure("Idle in bedroom (Spirit effects, lights, ambience)", 300);

        // 2. Music box before any clues. Should reject it and let you try again.
        yield return Possess(box.Possessable, "music box");
        yield return Shot("possess_effect");
        yield return EnterCombo(puzzle, BedroomSymbol.Sun, BedroomSymbol.Moon, BedroomSymbol.Star);
        Check(!puzzle.IsSolved && puzzle.FailedAttempts == 1, "Wrong combination (Sun, Moon, Star) rejected");
        yield return new WaitForSeconds(0.3f);
        yield return Shot("wrong_combination_feedback");
        yield return new WaitForSeconds(1.5f);
        Check(puzzle.Entered.Count == 0 && !puzzle.IsShowingWrongAttempt, "Slots cleared after wrong attempt; can try again");
        Release();
        yield return new WaitForSeconds(0.5f);

        // 3. Diary.
        yield return Possess(diary.Possessable, "diary");
        for (int i = 0; i < diary.PageCount; i++)
        {
            diary.Possessable.UseVerb();
            yield return new WaitForSeconds(0.6f);
            yield return Shot("diary_page_" + (i + 1));
        }
        Check(diary.HasBeenRead, "Diary read to the last page");
        diary.Possessable.UseVerb(); // close
        Check(!diary.IsOpen, "Diary closes after the last page");
        Release();
        Check(objectives.CurrentStage == BedroomObjectives.Stage.FindSymbols, "Objective after diary: " + objectives.CurrentObjective);

        // 4. Lamp -> Moon.
        yield return Possess(lamp.GetComponent<PossessableObject>(), "lamp");
        lamp.GetComponent<PossessableObject>().UseVerb();
        yield return new WaitForSeconds(1.6f);
        Check(ClueFound(clues, BedroomSymbol.Moon), "Lamp Reveal uncovered the Moon");
        yield return Shot("lamp_moon");
        Release();

        // 5. Painting -> Star.
        yield return Possess(painting.Possessable, "painting");
        painting.Possessable.UseVerb();
        yield return new WaitForSeconds(1.8f);
        Check(ClueFound(clues, BedroomSymbol.Star), "Tilting the painting uncovered the Star");
        yield return Shot("painting_star");
        Release();

        // 6. Toy -> Sun.
        yield return Possess(toy.Possessable, "toy");
        toy.Possessable.UseVerb();
        yield return new WaitForSeconds(1.8f);
        Check(ClueFound(clues, BedroomSymbol.Sun), "Nudging the toy uncovered the Sun");
        yield return Shot("toy_sun");
        Release();
        Check(objectives.CurrentStage == BedroomObjectives.Stage.EnterCombination, "Objective after all symbols: " + objectives.CurrentObjective);
        MoveSpirit(new Vector3(0f, spiritHeight, 0f));
        yield return new WaitForSeconds(0.8f);
        yield return Shot("room_all_symbols");

        // 7. Right symbols, wrong order.
        yield return Possess(box.Possessable, "music box");
        yield return EnterCombo(puzzle, BedroomSymbol.Sun, BedroomSymbol.Star, BedroomSymbol.Moon);
        Check(!puzzle.IsSolved && puzzle.FailedAttempts == 2, "Right symbols in the wrong order rejected");
        Check(completedEvents == 0, "No reward before the correct combination");
        yield return new WaitForSeconds(1.8f);

        // 8. Correct order, using the dial like a player.
        yield return DialCombo(puzzle, BedroomSymbol.Moon, BedroomSymbol.Star, BedroomSymbol.Sun);
        Check(puzzle.IsSolved, "Correct combination (Moon, Star, Sun) opens the music box");
        Check(completedEvents == 1, "OnPuzzleCompleted fired once");
        Check(box.IsPlayingMelody, "Melody playing");
        yield return new WaitForSeconds(0.35f);
        yield return Shot("memory_fx_burst");
        yield return Measure("Memory recovery effect + melody", 120);
        yield return Shot("memory_fx_motes");
        Check(objectives.CurrentStage == BedroomObjectives.Stage.Complete, "Objective complete: " + objectives.CurrentObjective);

        // 9. Pressing more shouldn't give the reward again.
        box.Possessable.UseVerb();
        yield return null;
        box.Possessable.UseVerb();
        Check(!puzzle.EnterSymbol(BedroomSymbol.Moon), "Input ignored once solved");
        Check(completedEvents == 1 && puzzle.RewardGiven, "Reward still given only once after repeated presses");
        yield return new WaitForSeconds(2.5f);
        Release();
        yield return new WaitForSeconds(0.15f);
        yield return Shot("release_effect");
        yield return new WaitForSeconds(2f);
        yield return Shot("room_solved");

        // 10. Reset and replay.
        room.ResetRoom();
        yield return null;
        Check(!puzzle.IsSolved && !puzzle.RewardGiven && puzzle.FailedAttempts == 0, "ResetRoom resets the puzzle");
        Check(!ClueFound(clues, BedroomSymbol.Moon) && !ClueFound(clues, BedroomSymbol.Star) && !ClueFound(clues, BedroomSymbol.Sun), "ResetRoom hides the symbols");
        Check(!diary.HasBeenRead && !painting.IsTilted && !toy.HasMoved && !lamp.HasRevealed, "ResetRoom resets diary, painting, toy and lamp");
        yield return new WaitForSeconds(0.5f);
        yield return Possess(box.Possessable, "music box (replay)");
        yield return DialCombo(puzzle, BedroomSymbol.Moon, BedroomSymbol.Star, BedroomSymbol.Sun);
        Check(puzzle.IsSolved && completedEvents == 2, "Replay after reset can be completed (reward re-armed by reset)");
        Release();
        yield return new WaitForSeconds(4f);

        Finish();
    }

    private void MoveSpirit(Vector3 position)
    {
        var cc = spirit.GetComponent<CharacterController>();
        if (cc != null) cc.enabled = false;
        spirit.transform.position = position;
        if (cc != null) cc.enabled = true;
    }

    private IEnumerator Possess(PossessableObject target, string label)
    {
        if (spirit.CurrentObject != null) spirit.ReleaseObject();
        Vector3 p = target.transform.position;
        MoveSpirit(new Vector3(p.x, spiritHeight, p.z) + Vector3.back * 0.25f);
        yield return null;
        spirit.TryPossess();
        yield return null;
        Check(spirit.CurrentObject == target, "Possessed the " + label);
        yield return new WaitForSeconds(0.4f);
    }

    private void Release()
    {
        spirit.ReleaseObject();
    }

    private IEnumerator EnterCombo(MusicBoxPuzzle puzzle, params BedroomSymbol[] symbols)
    {
        foreach (var s in symbols)
        {
            puzzle.SelectSymbol(s);
            yield return new WaitForSeconds(0.25f);
            puzzle.EnterSelected();
            yield return new WaitForSeconds(0.35f);
        }
        Log("       entered: " + string.Join(", ", symbols) + " (dial attempts so far: " + puzzle.FailedAttempts + ")");
    }

    private IEnumerator DialCombo(MusicBoxPuzzle puzzle, params BedroomSymbol[] symbols)
    {
        foreach (var s in symbols)
        {
            int guard = 0;
            while (puzzle.SelectedSymbol != s && guard++ < 10)
            {
                puzzle.TurnDial(1);
                yield return new WaitForSeconds(0.15f);
            }
            spirit.CurrentObject.UseVerb(); // Space
            yield return new WaitForSeconds(0.35f);
        }
    }

    private static bool ClueFound(SymbolClue[] clues, BedroomSymbol symbol)
    {
        foreach (var c in clues)
            if (c.Symbol == symbol) return c.IsDiscovered;
        return false;
    }

    private IEnumerator Measure(string label, int frames)
    {
        var times = new List<float>(frames);
        for (int i = 0; i < frames; i++)
        {
            yield return null;
            times.Add(Time.unscaledDeltaTime * 1000f);
        }
        times.Sort();
        float sum = 0f;
        foreach (var t in times) sum += t;
        float avg = sum / times.Count;
        float p95 = times[Mathf.Min(times.Count - 1, Mathf.CeilToInt(times.Count * 0.95f) - 1)];
        float max = times[times.Count - 1];
        Log(string.Format("PERF | {0} | {1} frames | avg {2:F2} ms ({3:F0} FPS) | 95th pct {4:F2} ms | worst {5:F2} ms",
            label, frames, avg, 1000f / avg, p95, max));
    }

    private IEnumerator Shot(string name)
    {
        yield return new WaitForEndOfFrame();
        shot++;
        string path = Path.Combine(outDir, string.Format("{0:00}_{1}.png", shot, name));
        ScreenCapture.CaptureScreenshot(path);
        yield return null;
    }

    private void Check(bool ok, string label)
    {
        if (ok) passed++; else failed++;
        Log((ok ? "PASS | " : "FAIL | ") + label);
    }

    private void Log(string line)
    {
        report.AppendLine(line);
        Debug.Log("[BedroomAutoTest] " + line);
    }

    private void Finish()
    {
        Log("");
        Log("Result: " + passed + " passed, " + failed + " failed.");
        File.WriteAllText(Path.Combine(outDir, "bedroom_autotest_results.txt"), report.ToString());
        if (!Application.isEditor)
            Application.Quit(failed == 0 ? 0 : 1);
    }
}
