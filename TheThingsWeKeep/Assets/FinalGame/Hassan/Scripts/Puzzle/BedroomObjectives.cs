using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

/// <summary>
/// Tracks how far the player is in the bedroom and turns it into objective text, messages and hints.
/// It only listens to the other scripts, so the final UI can replace it without breaking the puzzle.
/// </summary>
public class BedroomObjectives : MonoBehaviour
{
    /// <summary>The bedroom's stages, in order.</summary>
    public enum Stage { NotEntered, Investigate, FindSymbols, EnterCombination, Complete }

    [Header("References")]
    [SerializeField] private DiaryReadVerb diary;
    [SerializeField] private SymbolClue[] clues;
    [SerializeField] private MusicBoxPuzzle puzzle;
    [Tooltip("Temporary HUD. Found automatically if empty.")]
    [SerializeField] private BedroomHUD hud;
    [Tooltip("Used to tell when the Spirit walks in. Uses the PossessionController's object if empty.")]
    [SerializeField] private Transform player;

    [Header("Room Entry")]
    [Tooltip("The inside of the room, in local space. The objective starts once the Spirit is in here.")]
    [SerializeField] private Bounds roomBounds = new Bounds(Vector3.zero, new Vector3(6f, 4f, 5f));

    [Header("Text (temporary until the narrative wording is final)")]
    [SerializeField] private string objectiveInvestigate = "Investigate the forgotten melody.";
    [SerializeField] private string objectiveFindSymbols = "Find the three symbols Leena wrote about ({0}/3).";
    [SerializeField] private string objectiveEnterCombination = "Enter the symbols on the music box, in the order from the diary.";
    [SerializeField] private string objectiveComplete = "Memory recovered: Grandmother's melody.";
    [TextArea(1, 3)]
    [SerializeField] private string enterMessage = "A faint, broken tune hangs in the air of Leena's old bedroom...";
    [TextArea(1, 3)]
    [SerializeField] private string wrongNoDiaryMessage = "The tune stumbles. Maybe Leena wrote something about this box.";
    [TextArea(1, 3)]
    [SerializeField] private string wrongMessage = "The tune stumbles and the symbols fall away. Think about the order in the diary.";
    [TextArea(1, 3)]
    [SerializeField] private string allSymbolsMessage = "All three symbols found. Now, which comes first?";

    [Header("Idle Hints")]
    [Tooltip("Seconds with no progress before a hint shows. 0 turns hints off.")]
    [Min(0f)]
    [SerializeField] private float idleHintSeconds = 90f;
    [SerializeField] private string hintDiary = "Hint: Leena's diary is lying on her bed.";
    [SerializeField] private string hintMoon = "Hint: some things only show in lamplight. Try the bedside lamp.";
    [SerializeField] private string hintStar = "Hint: the painting by the window hangs a little crooked.";
    [SerializeField] private string hintSun = "Hint: Leena's wooden elephant is sitting on something.";
    [SerializeField] private string hintOrder = "Hint: the diary describes one whole night, from going to sleep to waking up.";

    [Header("Events")]
    [Tooltip("The objective changed. Hook the final UI up here.")]
    public UnityEvent<string> onObjectiveChanged = new UnityEvent<string>();
    [Tooltip("A short message or hint needs showing.")]
    public UnityEvent<string> onMessage = new UnityEvent<string>();
    [Tooltip("The Spirit walked into the bedroom for the first time.")]
    public UnityEvent onEnteredRoom = new UnityEvent();

    private readonly List<BedroomSymbol> found = new List<BedroomSymbol>();
    private float idleTimer;
    private bool searchedHud;

    /// <summary>Where the player is right now.</summary>
    public Stage CurrentStage { get; private set; } = Stage.NotEntered;
    /// <summary>Symbols found so far, in the order they were found.</summary>
    public IReadOnlyList<BedroomSymbol> FoundSymbols => found;
    /// <summary>Current objective text.</summary>
    public string CurrentObjective { get; private set; } = "";

    private BedroomHUD Hud
    {
        get
        {
            if (hud == null && !searchedHud)
            {
                searchedHud = true;
                hud = FindAnyObjectByType<BedroomHUD>();
            }
            return hud;
        }
    }

    private void Awake()
    {
        if (clues != null)
            foreach (var clue in clues)
                if (clue != null) clue.Discovered += HandleClue;
        if (diary != null)
            diary.onFinishedReading.AddListener(HandleDiaryRead);
        if (puzzle != null)
        {
            puzzle.OnIncorrectCombination.AddListener(HandleWrong);
            puzzle.OnPuzzleCompleted.AddListener(HandleSolved);
        }
    }

    private void OnDestroy()
    {
        if (clues != null)
            foreach (var clue in clues)
                if (clue != null) clue.Discovered -= HandleClue;
        if (diary != null)
            diary.onFinishedReading.RemoveListener(HandleDiaryRead);
        if (puzzle != null)
        {
            puzzle.OnIncorrectCombination.RemoveListener(HandleWrong);
            puzzle.OnPuzzleCompleted.RemoveListener(HandleSolved);
        }
    }

    private void Start()
    {
        if (player == null)
        {
            var possession = FindAnyObjectByType<PossessionController>();
            if (possession != null) player = possession.transform;
        }
        if (Hud != null)
            Hud.SetSymbolTray(found);
    }

    private void Update()
    {
        if (CurrentStage == Stage.NotEntered)
        {
            if (player != null && roomBounds.Contains(transform.InverseTransformPoint(player.position)))
                EnterRoom();
            return;
        }

        if (CurrentStage == Stage.Complete || idleHintSeconds <= 0f)
            return;
        idleTimer += Time.deltaTime;
        if (idleTimer >= idleHintSeconds)
        {
            idleTimer = 0f;
            Say(CurrentHint());
        }
    }

    /// <summary>Starts the bedroom objective. Runs on its own when the Spirit walks in.</summary>
    public void EnterRoom()
    {
        if (CurrentStage != Stage.NotEntered)
            return;
        Debug.Log("Entered the bedroom.");
        onEnteredRoom.Invoke();
        Say(enterMessage);
        Recalculate();
    }

    /// <summary>The hint that fits where the player is stuck.</summary>
    public string CurrentHint()
    {
        if (diary != null && !diary.HasBeenRead) return hintDiary;
        if (!found.Contains(BedroomSymbol.Moon)) return hintMoon;
        if (!found.Contains(BedroomSymbol.Star)) return hintStar;
        if (!found.Contains(BedroomSymbol.Sun)) return hintSun;
        return hintOrder;
    }

    private void HandleDiaryRead() { Progress(); }

    private void HandleClue(SymbolClue clue)
    {
        if (!found.Contains(clue.Symbol))
            found.Add(clue.Symbol);
        if (Hud != null)
            Hud.SetSymbolTray(found);
        Say(clue.DiscoveryMessage);
        if (AllSymbolsFound())
            Say(allSymbolsMessage);
        Progress();
    }

    private void HandleWrong()
    {
        Say(diary != null && !diary.HasBeenRead ? wrongNoDiaryMessage : wrongMessage);
    }

    private void HandleSolved() { Progress(); }

    private bool AllSymbolsFound()
    {
        if (clues == null) return true;
        foreach (var clue in clues)
            if (clue != null && !clue.IsDiscovered) return false;
        return true;
    }

    private void Progress()
    {
        idleTimer = 0f;
        if (CurrentStage != Stage.NotEntered)
            Recalculate();
    }

    private void Recalculate()
    {
        Stage stage;
        if (puzzle != null && puzzle.IsSolved) stage = Stage.Complete;
        else if (AllSymbolsFound() && (diary == null || diary.HasBeenRead)) stage = Stage.EnterCombination;
        else if (diary != null && diary.HasBeenRead || found.Count > 0) stage = Stage.FindSymbols;
        else stage = Stage.Investigate;
        CurrentStage = stage;

        string text;
        switch (stage)
        {
            case Stage.Complete: text = objectiveComplete; break;
            case Stage.EnterCombination: text = objectiveEnterCombination; break;
            case Stage.FindSymbols: text = string.Format(objectiveFindSymbols, found.Count); break;
            default: text = objectiveInvestigate; break;
        }
        SetObjective(text);
    }

    private void SetObjective(string text)
    {
        if (text == CurrentObjective)
            return;
        CurrentObjective = text;
        Debug.Log("Bedroom objective: " + text);
        if (Hud != null) Hud.SetObjective(text);
        onObjectiveChanged.Invoke(text);
    }

    private void Say(string message)
    {
        if (string.IsNullOrEmpty(message))
            return;
        if (Hud != null) Hud.ShowToast(message);
        onMessage.Invoke(message);
    }

    /// <summary>Puts the objectives back to the start for a replay.</summary>
    public void ResetObjectives()
    {
        found.Clear();
        idleTimer = 0f;
        CurrentStage = Stage.NotEntered;
        CurrentObjective = "";
        if (Hud != null)
        {
            Hud.SetObjective("");
            Hud.SetSymbolTray(found);
        }
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(0.3f, 0.9f, 1f, 0.6f);
        Gizmos.matrix = transform.localToWorldMatrix;
        Gizmos.DrawWireCube(roomBounds.center, roomBounds.size);
    }
}
