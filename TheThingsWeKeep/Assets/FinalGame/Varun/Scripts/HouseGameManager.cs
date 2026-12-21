using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;

/// <summary>Owns progression and routes gameplay events without depending on room or UI classes.</summary>
public class HouseGameManager : MonoBehaviour
{
    [Header("Player and study")]
    public PossessionController possession;
    public HouseCameraFollow followCamera;
    public GameObject studyGate;
    [Header("UI panels (assign after integration)")]
    public GameObject[] externalModalPanels;
    public GameObject[] freezeWorldPanels;
    [Header("Events")]
    public UnityEvent<string> onObjectiveChanged = new UnityEvent<string>();
    public UnityEvent<string> onMemoryRecovered = new UnityEvent<string>();
    public UnityEvent onRecipe = new UnityEvent();
    public UnityEvent onPhotograph = new UnityEvent();
    public UnityEvent onMelody = new UnityEvent();
    public UnityEvent onLetter = new UnityEvent();
    public UnityEvent onResetGame = new UnityEvent();
    public UnityEvent onOpening = new UnityEvent();
    public UnityEvent<bool> onExternalModalChanged = new UnityEvent<bool>();
    [Header("Test scene only")]
    public bool startWithoutMenu;
    private readonly HashSet<string> memories = new HashSet<string>();
    private bool inputRequested;
    private bool lastModal;
    public bool HasAllCoreMemories => memories.Contains("recipe") && memories.Contains("photograph") && memories.Contains("melody");
    public bool CanAcceptGameplayInput =>
    inputRequested &&
    !AnyOpen(externalModalPanels) &&
    (followCamera == null ||
    !followCamera.IsIntroPlaying);

    private void Start()
    {
        RefreshProgress();
        if (startWithoutMenu) StartNewGame();
    }

    private static bool AnyOpen(GameObject[] panels)
    {
        if (panels == null) return false;
        foreach (var panel in panels) if (panel != null && panel.activeInHierarchy) return true;
        return false;
    }

    private void LateUpdate()
    {
        bool modal = AnyOpen(externalModalPanels);
        if (modal != lastModal)
        {
            lastModal = modal;
            onExternalModalChanged.Invoke(modal);
        }
        Time.timeScale = AnyOpen(freezeWorldPanels) ? 0f : 1f;
    }
    private void OnDisable() { Time.timeScale = 1f; }

    /// <summary>Receives the main UI's gameplay input permission.</summary>
    public void SetGameplayInputAllowed(bool allowed)
    {
        inputRequested = allowed;
        if (allowed && EventSystem.current != null)
            EventSystem.current.SetSelectedGameObject(null);
    }

    /// <summary>Resets all registered systems, opens the narrative, and begins play.</summary>
    [ContextMenu("Test Start New Game")]
    public void StartNewGame()
    {
        ResetRun();

        inputRequested = true;

        if (followCamera != null)
            followCamera.BeginIntro();

        onOpening.Invoke();
    }
    public void ReturnToMenu()
    {
        ResetRun();
        inputRequested = false;
    }

    private void ResetRun()
    {
        Time.timeScale = 1f;
        inputRequested = false;
        memories.Clear();
        if (possession != null) { possession.ResetPossession(); possession.RefreshObjects(); }
        onResetGame.Invoke();
        RefreshProgress();
        if (followCamera != null) followCamera.SnapToTarget();
        if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
    }

    public void AwardRecipe() { Award("recipe", onRecipe); }
    public void AwardPhotograph() { Award("photograph", onPhotograph); }
    public void AwardMelody() { Award("melody", onMelody); }
    public void AwardLetter() { if (HasAllCoreMemories) Award("letter", onLetter); }
    private void Award(string id, UnityEvent specificEvent)
    {
        if (!memories.Add(id)) return;
        RefreshProgress();
        onMemoryRecovered.Invoke(id);
        specificEvent.Invoke();
    }
    private void RefreshProgress()
    {
        if (studyGate != null) studyGate.SetActive(!HasAllCoreMemories);
        string objective;
        if (memories.Contains("letter")) objective = "Read Grandmother's final letter.";
        else if (HasAllCoreMemories) objective = "Explore the study and unlock Grandmother's keepsake.";
        else
        {
            var remaining = new List<string>();
            if (!memories.Contains("recipe")) remaining.Add("kitchen");
            if (!memories.Contains("photograph")) remaining.Add("living room");
            if (!memories.Contains("melody")) remaining.Add("bedroom");
            objective = "Recover memories: " + string.Join(", ", remaining) + ".";
        }
        onObjectiveChanged.Invoke(objective);
        Debug.Log(objective);
    }
}
