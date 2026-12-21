
using System.Collections.Generic;
using UnityEngine;
using TMPro;

public class AbdullahFinalMemoryPuzzle : MonoBehaviour
{
    public GameObject puzzlePanel;
    public TMP_Text statusText;
    public TMP_Text sequenceText;

    public GameObject closedLid;
    public GameObject openLid;
    public GameObject grandmotherLetter;

    public AbdullahDialogueManager dialogueManager;

    public bool testMode = true;

    private bool recipeRecovered;
    private bool photographRecovered;
    private bool melodyRecovered;
    private bool completed;

    private List<string> selected = new List<string>();

    private void Start()
    {
        puzzlePanel.SetActive(false);
        closedLid.SetActive(true);
        openLid.SetActive(false);
        grandmotherLetter.SetActive(false);
    }

    public void MarkRecipeRecovered()
    {
        recipeRecovered = true;
    }

    public void MarkPhotographRecovered()
    {
        photographRecovered = true;
    }

    public void MarkMelodyRecovered()
    {
        melodyRecovered = true;
    }

    private bool HasAllMemories()
    {
        return testMode ||
            (recipeRecovered &&
             photographRecovered &&
             melodyRecovered);
    }

    public void OpenPuzzle()
    {
        if (completed) return;

        puzzlePanel.SetActive(true);
        ClearSelection();
    }

    public void SelectMemory(string memory)
    {
        if (completed || !puzzlePanel.activeSelf)
            return;

        if (!HasAllMemories())
        {
            statusText.text = "Recover all three memories first.";
            return;
        }

        if (selected.Contains(memory))
            return;

        selected.Add(memory);

        sequenceText.text =
            "Selected: " + string.Join(" > ", selected);

        if (selected.Count == 3)
        {
            if (selected[0] == "Recipe" &&
                selected[1] == "Photograph" &&
                selected[2] == "Melody")
            {
                CompletePuzzle();
            }
            else
            {
                selected.Clear();
                sequenceText.text = "Selected: ---";
                statusText.text = "Incorrect order. Try again!";
            }
        }
    }

    public void ClearSelection()
    {
        selected.Clear();
        sequenceText.text = "Selected: ---";

        statusText.text = HasAllMemories()
            ? "Follow grandmother's note."
            : "Recover all three memories first.";
    }

    public void ClosePuzzle()
    {
        puzzlePanel.SetActive(false);
    }

    private void CompletePuzzle()
    {
        completed = true;

        closedLid.SetActive(false);
        openLid.SetActive(true);
        grandmotherLetter.SetActive(true);

        puzzlePanel.SetActive(false);

        Debug.Log("Final memory recovered!");

        dialogueManager.ShowEnding();
    }
    public void ResetPuzzle()
    {
        recipeRecovered = false;
        photographRecovered = false;
        melodyRecovered = false;
        completed = false;

        selected.Clear();

        if (puzzlePanel != null)
            puzzlePanel.SetActive(false);

        if (closedLid != null)
            closedLid.SetActive(true);

        if (openLid != null)
            openLid.SetActive(false);

        if (grandmotherLetter != null)
            grandmotherLetter.SetActive(false);

        ClearSelection();
    }
}
