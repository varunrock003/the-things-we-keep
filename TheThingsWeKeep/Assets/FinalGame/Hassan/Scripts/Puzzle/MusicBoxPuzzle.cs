using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

/// <summary>
/// The music box combination. The player turns a dial and presses three symbols.
/// Once all three are in, the order gets checked. A wrong order shows for a moment,
/// then the slots clear so they can try again. The right order solves it.
/// </summary>
/// <remarks>
/// This script is just the logic. <see cref="MusicBoxController"/> handles input, visuals and sound.
/// The reward events only fire once until <see cref="ResetPuzzle"/> is called, so the memory
/// can't be awarded twice.
///
/// To hook it into the house, connect <see cref="OnPuzzleCompleted"/> to
/// <c>HouseGameManager.AwardMelody</c> and the manager's reset to
/// <see cref="BedroomRoomController.ResetRoom"/>.
/// </remarks>
[DisallowMultipleComponent]
public class MusicBoxPuzzle : MonoBehaviour
{
    /// <summary>Memory ID this room gives to the house progression.</summary>
    public const string MelodyMemoryId = "melody";

    [Header("Combination")]
    [Tooltip("The right symbols, in order.")]
    [SerializeField] private BedroomSymbol[] solution =
        { BedroomSymbol.Moon, BedroomSymbol.Star, BedroomSymbol.Sun };
    [Tooltip("Symbols on the dial, in the order it turns through them.")]
    [SerializeField] private BedroomSymbol[] dialSymbols =
        { BedroomSymbol.Moon, BedroomSymbol.Star, BedroomSymbol.Sun, BedroomSymbol.Heart, BedroomSymbol.Cloud };

    [Header("Progression")]
    [Tooltip("Memory ID sent with OnMemoryRecovered.")]
    [SerializeField] private string memoryId = MelodyMemoryId;
    [Tooltip("How long a wrong combination stays up before the slots clear.")]
    [Min(0f)]
    [SerializeField] private float wrongFeedbackTime = 1.2f;

    [Header("Events")]
    [Tooltip("Fires once when the right combination goes in. Hook the house progression up here.")]
    public UnityEvent OnPuzzleCompleted = new UnityEvent();
    [Tooltip("Fires once with the memory ID (\"melody\") when the puzzle is solved.")]
    public UnityEvent<string> OnMemoryRecovered = new UnityEvent<string>();
    [Tooltip("Fires when the dial turns to a new symbol.")]
    public UnityEvent<BedroomSymbol> OnSymbolSelected = new UnityEvent<BedroomSymbol>();
    [Tooltip("Fires when a symbol is pressed. The int is the slot it went into (0 to 2).")]
    public UnityEvent<BedroomSymbol, int> OnSymbolEntered = new UnityEvent<BedroomSymbol, int>();
    [Tooltip("Fires when all three slots are filled but the order is wrong.")]
    public UnityEvent OnIncorrectCombination = new UnityEvent();
    [Tooltip("Fires when the slots are cleared after a wrong attempt.")]
    public UnityEvent OnEntryCleared = new UnityEvent();
    [Tooltip("Fires when the puzzle goes back to its starting state.")]
    public UnityEvent OnPuzzleReset = new UnityEvent();

    private readonly List<BedroomSymbol> entered = new List<BedroomSymbol>();
    private int selectedIndex;
    private float lockedUntil = float.NegativeInfinity;
    private bool clearPending;

    /// <summary>Symbols entered so far in the current attempt.</summary>
    public IReadOnlyList<BedroomSymbol> Entered => entered;
    /// <summary>The right combination.</summary>
    public IReadOnlyList<BedroomSymbol> Solution => solution;
    /// <summary>Symbols available on the dial.</summary>
    public IReadOnlyList<BedroomSymbol> DialSymbols => dialSymbols;
    /// <summary>Number of symbols in a full combination.</summary>
    public int SolutionLength => solution.Length;
    /// <summary>The symbol the dial currently points at.</summary>
    public BedroomSymbol SelectedSymbol => dialSymbols[selectedIndex];
    /// <summary>Index of <see cref="SelectedSymbol"/> in <see cref="DialSymbols"/>.</summary>
    public int SelectedIndex => selectedIndex;
    /// <summary>True once the right combination has gone in.</summary>
    public bool IsSolved { get; private set; }
    /// <summary>True once the reward has fired. Only <see cref="ResetPuzzle"/> clears it.</summary>
    public bool RewardGiven { get; private set; }
    /// <summary>Wrong combinations since the last reset.</summary>
    public int FailedAttempts { get; private set; }
    /// <summary>True while a wrong combination is showing. Input is ignored during this.</summary>
    public bool IsShowingWrongAttempt => clearPending;
    /// <summary>Memory ID awarded by this puzzle.</summary>
    public string MemoryId => memoryId;

    private void OnValidate()
    {
        if (dialSymbols == null || dialSymbols.Length == 0)
            dialSymbols = new[] { BedroomSymbol.Moon };
        if (solution == null || solution.Length == 0)
            solution = new[] { BedroomSymbol.Moon };
    }

    private void Update()
    {
        if (clearPending && Time.time >= lockedUntil)
            ClearEntry();
    }

    /// <summary>Turns the dial by <paramref name="steps"/>. Negative turns it back. Wraps around.</summary>
    public void TurnDial(int steps)
    {
        if (IsSolved || dialSymbols.Length == 0)
            return;
        int count = dialSymbols.Length;
        selectedIndex = ((selectedIndex + steps) % count + count) % count;
        OnSymbolSelected.Invoke(SelectedSymbol);
    }

    /// <summary>Turns the dial forward one symbol.</summary>
    public void TurnDialForward() { TurnDial(1); }

    /// <summary>Turns the dial back one symbol.</summary>
    public void TurnDialBack() { TurnDial(-1); }

    /// <summary>Jumps the dial straight to <paramref name="symbol"/> if it's on the dial.</summary>
    public void SelectSymbol(BedroomSymbol symbol)
    {
        int index = System.Array.IndexOf(dialSymbols, symbol);
        if (index < 0 || IsSolved)
            return;
        selectedIndex = index;
        OnSymbolSelected.Invoke(SelectedSymbol);
    }

    /// <summary>Presses the selected symbol. Returns false if the input was ignored.</summary>
    public bool EnterSelected()
    {
        return EnterSymbol(SelectedSymbol);
    }

    /// <summary>
    /// Adds <paramref name="symbol"/> to the current attempt and checks it once all slots are full.
    /// Ignored after it's solved or while a wrong attempt is showing. Returns true if it was accepted.
    /// </summary>
    public bool EnterSymbol(BedroomSymbol symbol)
    {
        if (clearPending && Time.time >= lockedUntil)
            ClearEntry();
        if (IsSolved || clearPending)
            return false;

        entered.Add(symbol);
        OnSymbolEntered.Invoke(symbol, entered.Count - 1);

        if (entered.Count >= solution.Length)
            Validate();
        return true;
    }

    /// <summary>True if what's been entered matches the solution.</summary>
    public bool IsCurrentEntryCorrect()
    {
        if (entered.Count != solution.Length)
            return false;
        for (int i = 0; i < solution.Length; i++)
            if (entered[i] != solution[i])
                return false;
        return true;
    }

    private void Validate()
    {
        if (IsCurrentEntryCorrect())
        {
            Complete();
            return;
        }

        FailedAttempts++;
        clearPending = true;
        lockedUntil = Time.time + wrongFeedbackTime;
        Debug.Log("Music box: wrong combination (" + string.Join(", ", entered) + ").");
        OnIncorrectCombination.Invoke();
        if (wrongFeedbackTime <= 0f)
            ClearEntry();
    }

    private void Complete()
    {
        IsSolved = true;
        Debug.Log("Music box: correct combination.");
        if (RewardGiven)
            return;

        RewardGiven = true;
        Debug.Log("Memory recovered: " + memoryId);
        OnPuzzleCompleted.Invoke();
        OnMemoryRecovered.Invoke(memoryId);
    }

    /// <summary>Clears the current attempt without counting it as wrong.</summary>
    public void ClearEntry()
    {
        bool hadEntry = entered.Count > 0 || clearPending;
        clearPending = false;
        entered.Clear();
        if (hadEntry && !IsSolved)
            OnEntryCleared.Invoke();
    }

    /// <summary>
    /// Puts the puzzle back to the start and re-arms the reward for a new playthrough.
    /// You can also run it from the component's context menu.
    /// </summary>
    [ContextMenu("Reset Puzzle")]
    public void ResetPuzzle()
    {
        entered.Clear();
        clearPending = false;
        lockedUntil = float.NegativeInfinity;
        selectedIndex = 0;
        IsSolved = false;
        RewardGiven = false;
        FailedAttempts = 0;
        OnPuzzleReset.Invoke();
    }
}
