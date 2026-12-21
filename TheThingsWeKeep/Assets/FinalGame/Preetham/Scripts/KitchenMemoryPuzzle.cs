using UnityEngine;
using UnityEngine.Events;
using TMPro;

/// <summary>
/// Controls the kitchen memory puzzle and ingredient sequence.
/// </summary>
public class KitchenMemoryPuzzle : MonoBehaviour
{
    [Header("Clues")]
    public GameObject windowClue;
    public GameObject lampClue;

    [Header("Blue Tin")]
    public GameObject tinLid;
    public GameObject recipeCard;

    [Header("UI Feedback")]
    public TMP_Text statusText;

    [Header("Events")]
    public UnityEvent onPuzzleCompleted;
    public UnityEvent onClueDiscovered;
    public UnityEvent onFeedback;

    private bool steamClueFound;
    private bool lampClueFound;
    private bool recipeFound;
    private int ingredientStep;

    private void Start()
    {
        ResetPuzzle();
    }

    public void RevealSteamClue()
    {
        bool firstDiscovery = !steamClueFound;
        steamClueFound = true;

        if (windowClue != null)
            windowClue.SetActive(true);

        ShowFeedback(
            "Tea must be prepared before honey."
        );

        if (firstDiscovery)
            onClueDiscovered?.Invoke();
    }

    public void RevealLampClue()
    {
        bool firstDiscovery = !lampClueFound;
        lampClueFound = true;

        if (lampClue != null)
            lampClue.SetActive(true);

        ShowFeedback(
            "Lemon must be added last."
        );

        if (firstDiscovery)
            onClueDiscovered?.Invoke();
    }

    public void SelectTea()
    {
        SelectIngredient(0);
    }

    public void SelectHoney()
    {
        SelectIngredient(1);
    }

    public void SelectLemon()
    {
        SelectIngredient(2);
    }

    private void SelectIngredient(int index)
    {
        if (recipeFound)
        {
            ShowFeedback(
                "The recipe has already been recovered."
            );
            return;
        }

        if (!steamClueFound && !lampClueFound)
        {
            ShowFeedback(
                "Activate the kettle and lamp first."
            );
            return;
        }

        if (!steamClueFound)
        {
            ShowFeedback(
                "Discover the kettle steam clue first."
            );
            return;
        }

        if (!lampClueFound)
        {
            ShowFeedback(
                "Discover the lamp clue first."
            );
            return;
        }

        if (ingredientStep >= 3)
        {
            ShowFeedback(
                "Recipe complete! Open the blue tin."
            );
            return;
        }

        // Wrong ingredients no longer reset progress.
        if (index != ingredientStep)
        {
            ShowFeedback(
                "Wrong ingredient. " + GetNextStep()
            );
            return;
        }

        ingredientStep++;

        switch (ingredientStep)
        {
            case 1:
                ShowFeedback(
                    "Tea prepared. Add honey next."
                );
                break;

            case 2:
                ShowFeedback(
                    "Honey added. Add lemon next."
                );
                break;

            case 3:
                ShowFeedback(
                    "Correct recipe! Open the blue tin."
                );
                break;
        }
    }

    private string GetNextStep()
    {
        switch (ingredientStep)
        {
            case 0:
                return "Prepare tea first.";

            case 1:
                return "Add honey next.";

            case 2:
                return "Add lemon next.";

            case 3:
                return "Open the blue tin.";

            default:
                return "Prepare tea first.";
        }
    }

    public void OpenTin()
    {
        if (recipeFound)
        {
            ShowFeedback(
                "Grandmother's recipe is already recovered."
            );
            return;
        }

        if (!steamClueFound || !lampClueFound)
        {
            ShowFeedback(
                "Discover the kettle and lamp clues first."
            );
            return;
        }

        if (ingredientStep != 3)
        {
            ShowFeedback(GetNextStep());
            return;
        }

        recipeFound = true;

        if (tinLid != null)
            tinLid.SetActive(false);

        if (recipeCard != null)
            recipeCard.SetActive(true);

        ShowFeedback(
            "Grandmother's recipe recovered!"
        );

        onPuzzleCompleted?.Invoke();
    }

    public void ResetPuzzle()
    {
        steamClueFound = false;
        lampClueFound = false;
        recipeFound = false;
        ingredientStep = 0;

        if (windowClue != null)
            windowClue.SetActive(false);

        if (lampClue != null)
            lampClue.SetActive(false);

        if (tinLid != null)
            tinLid.SetActive(true);

        if (recipeCard != null)
            recipeCard.SetActive(false);

        ShowFeedback(
            "Explore the kitchen and discover the clues."
        );
    }

    private void ShowFeedback(string message)
    {
        Debug.Log("[Kitchen Puzzle] " + message);

        if (statusText != null)
            statusText.text = message;

        bool isResetMessage =
            message == "Explore the kitchen and discover the clues.";

        bool isDiscoveredClue =
            message == "Tea must be prepared before honey." ||
            message == "Lemon must be added last.";

        if (!isResetMessage)
        {
            InteractionUIController.ShowPuzzleHint(
                message, isDiscoveredClue);
        }

        onFeedback?.Invoke();
    }
}