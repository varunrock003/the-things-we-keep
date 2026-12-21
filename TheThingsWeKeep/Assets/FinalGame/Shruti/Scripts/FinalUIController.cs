
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Events;
using TMPro;

/// <summary>
/// Controls menus, objectives, memory collection,
/// journal content, settings and game completion.
/// </summary>
public class FinalUIController : MonoBehaviour
{
    [Header("Main Panels")]
    public GameObject mainMenuPanel;
    public GameObject controlsPanel;
    public GameObject pausePanel;
    public GameObject settingsPanel;
    public GameObject gameplayHUD;
    public GameObject memoryJournalPanel;
    public GameObject memoryRewardPanel;
    public GameObject gameEndingPanel;

    [Header("HUD")]
    public TMP_Text objectiveText;
    public TMP_Text memoryCounterText;
    public TMP_Text rewardMemoryText;

    [Header("Journal")]
    public TMP_Text recipeDescription;
    public TMP_Text photographDescription;
    public TMP_Text melodyDescription;
    public TMP_Text letterDescription;
    public TMP_Text clueLogText;

    [Header("Audio Settings")]
    public Slider volumeSlider;
    public TMP_Text volumeValueText;

    [Header("Game Events")]
    public UnityEvent onPlayRequested;
    public UnityEvent onRestartRequested;
    public UnityEvent onMainMenuRequested;
    public UnityEvent<bool> onGameplayInputChanged;

    [Header("Independent Testing")]
    public bool previewMode = true;

    private enum ScreenState
    {
        MainMenu,
        Controls,
        Gameplay,
        Pause,
        Settings,
        Journal,
        Ending
    }

    private ScreenState currentScreen;
    private ScreenState settingsReturnScreen;

    private bool externalModal;
    private float rewardTimer;

    private readonly HashSet<string> memories =
        new HashSet<string>();

    private readonly List<string> clues =
        new List<string>();

    private const string VolumeKey = "TTWK_MasterVolume";

    private void Start()
    {
        float savedVolume =
            PlayerPrefs.GetFloat(VolumeKey, 0.8f);

        volumeSlider.SetValueWithoutNotify(savedVolume);
        SetVolume(savedVolume);

        ResetProgressUI();
        ShowMainMenu();
    }

    private void Update()
    {
        if (memoryRewardPanel.activeSelf)
        {
            rewardTimer -= Time.unscaledDeltaTime;

            if (rewardTimer <= 0f)
                memoryRewardPanel.SetActive(false);
        }

        if (externalModal)
            return;

        if (Input.GetKeyDown(KeyCode.Escape))
        {
            switch (currentScreen)
            {
                case ScreenState.Gameplay:
                    OpenPause();
                    break;

                case ScreenState.Pause:
                    ResumeGame();
                    break;

                case ScreenState.Journal:
                    CloseJournal();
                    break;

                case ScreenState.Settings:
                    CloseSettings();
                    break;

                case ScreenState.Controls:
                    ShowMainMenu();
                    break;
            }
        }

        if (Input.GetKeyDown(KeyCode.Tab))
        {
            if (currentScreen == ScreenState.Gameplay)
                OpenJournal();
            else if (currentScreen == ScreenState.Journal)
                CloseJournal();
        }
    }

    private void HideAllPanels()
    {
        mainMenuPanel.SetActive(false);
        controlsPanel.SetActive(false);
        pausePanel.SetActive(false);
        settingsPanel.SetActive(false);
        gameplayHUD.SetActive(false);
        memoryJournalPanel.SetActive(false);
        memoryRewardPanel.SetActive(false);
        gameEndingPanel.SetActive(false);
    }

    private void ShowScreen(ScreenState screen)
    {
        HideAllPanels();

        currentScreen = screen;

        switch (screen)
        {
            case ScreenState.MainMenu:
                mainMenuPanel.SetActive(true);
                break;

            case ScreenState.Controls:
                controlsPanel.SetActive(true);
                break;

            case ScreenState.Gameplay:
                gameplayHUD.SetActive(true);
                break;

            case ScreenState.Pause:
                pausePanel.SetActive(true);
                break;

            case ScreenState.Settings:
                settingsPanel.SetActive(true);
                break;

            case ScreenState.Journal:
                memoryJournalPanel.SetActive(true);
                break;

            case ScreenState.Ending:
                gameEndingPanel.SetActive(true);
                break;
        }

        UpdateGameplayInput();
    }

    private void UpdateGameplayInput()
    {
        bool allowGameplay =
            currentScreen == ScreenState.Gameplay
            && !externalModal;

        onGameplayInputChanged?.Invoke(allowGameplay);
    }

    /// <summary>
    /// Prevents UI hotkeys and gameplay input while
    /// a separate narrative or puzzle modal is open.
    /// </summary>
    public void SetExternalModal(bool isOpen)
    {
        externalModal = isOpen;
        UpdateGameplayInput();
    }

    public void ShowMainMenu()
    {
        ShowScreen(ScreenState.MainMenu);
    }

    public void StartGame()
    {
        externalModal = false;

        ResetProgressUI();
        ShowScreen(ScreenState.Gameplay);

        onPlayRequested?.Invoke();
    }

    public void ShowControls()
    {
        ShowScreen(ScreenState.Controls);
    }

    public void OpenPause()
    {
        if (externalModal)
            return;

        ShowScreen(ScreenState.Pause);
    }

    public void ResumeGame()
    {
        ShowScreen(ScreenState.Gameplay);
    }

    public void RestartGame()
    {
        externalModal = false;

        ResetProgressUI();
        ShowScreen(ScreenState.Gameplay);

        onRestartRequested?.Invoke();
    }

    public void ReturnToMainMenu()
    {
        externalModal = false;

        ResetProgressUI();
        ShowMainMenu();

        onMainMenuRequested?.Invoke();
    }

    public void QuitGame()
    {
#if UNITY_EDITOR
        Debug.Log("Quit requested.");
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    public void OpenSettings()
    {
        settingsReturnScreen = currentScreen;
        ShowScreen(ScreenState.Settings);
    }

    public void CloseSettings()
    {
        ShowScreen(settingsReturnScreen);
    }

    public void SetVolume(float value)
    {
        value = Mathf.Clamp01(value);

        AudioListener.volume = value;

        volumeValueText.text =
            Mathf.RoundToInt(value * 100f) + "%";

        PlayerPrefs.SetFloat(VolumeKey, value);
    }

    public void OpenJournal()
    {
        if (externalModal)
            return;

        ShowScreen(ScreenState.Journal);
        RefreshJournal();
    }

    public void CloseJournal()
    {
        ShowScreen(ScreenState.Gameplay);
    }

    /// <summary>
    /// Updates the displayed player objective.
    /// </summary>
    public void SetObjective(string objective)
    {
        objectiveText.text = objective;
    }

    /// <summary>
    /// Displays a newly recovered memory.
    /// Duplicate rewards are ignored.
    /// </summary>
    public void UnlockMemory(string memoryId)
    {
        if (memoryId != "recipe" &&
            memoryId != "photograph" &&
            memoryId != "melody" &&
            memoryId != "letter")
            return;

        if (!memories.Add(memoryId))
            return;

        RefreshJournal();

        if (currentScreen == ScreenState.Gameplay)
        {
            rewardMemoryText.text =
                MemoryName(memoryId);

            memoryRewardPanel.SetActive(true);
            rewardTimer = 3f;
        }
    }

    private string MemoryName(string id)
    {
        switch (id)
        {
            case "recipe":
                return "Grandmother's Recipe";

            case "photograph":
                return "Family Photograph";

            case "melody":
                return "Childhood Melody";

            case "letter":
                return "Grandmother's Letter";

            default:
                return "Unknown Memory";
        }
    }

    /// <summary>
    /// Records an already discovered clue.
    /// </summary>
    public void AddClue(string clue)
    {
        if (string.IsNullOrWhiteSpace(clue))
            return;

        if (!clues.Contains(clue))
            clues.Add(clue);

        RefreshJournal();
    }

    private void RefreshJournal()
    {
        int count = 0;

        if (memories.Contains("recipe")) count++;
        if (memories.Contains("photograph")) count++;
        if (memories.Contains("melody")) count++;

        memoryCounterText.text =
            "Memories: " + count + "/3";

        recipeDescription.text =
            memories.Contains("recipe")
            ? "The meals we shared every Sunday."
            : "Not yet recovered";

        photographDescription.text =
            memories.Contains("photograph")
            ? "A moment when everyone was together."
            : "Not yet recovered";

        melodyDescription.text =
            memories.Contains("melody")
            ? "The song that carried Leena to sleep."
            : "Not yet recovered";

        letterDescription.text =
            memories.Contains("letter")
            ? "A final reminder that love remains."
            : "Not yet recovered";

        clueLogText.text =
            clues.Count == 0
            ? "No clues discovered yet."
            : string.Join("\n\n", clues);
    }

    public void ResetProgressUI()
    {
        memories.Clear();
        clues.Clear();

        SetObjective(
            "Explore the house and recover the forgotten memories."
        );

        RefreshJournal();

        memoryRewardPanel.SetActive(false);
        rewardTimer = 0f;
    }

    public void ShowEnding()
    {
        externalModal = false;
        ShowScreen(ScreenState.Ending);
    }

    // Methods used only by the independent UI test scene.

    public void TestRecipe()
    {
        if (!previewMode) return;

        UnlockMemory("recipe");
        SetObjective("Investigate the living room.");
        AddClue("The family recipe has been recovered.");
    }

    public void TestPhotograph()
    {
        if (!previewMode) return;

        UnlockMemory("photograph");
        SetObjective("Investigate the bedroom.");
        AddClue("The family photograph has been recovered.");
    }

    public void TestMelody()
    {
        if (!previewMode) return;

        UnlockMemory("melody");
        SetObjective("Explore the final study.");
        AddClue("All three memories have been recovered.");
    }

    public void TestEnding()
    {
        if (!previewMode) return;

        UnlockMemory("letter");
        ShowEnding();
    }
}
