
using UnityEngine;
using UnityEngine.Events;

public class LivingRoomMemoryPuzzle : MonoBehaviour
{
    public UnityEvent onPuzzleCompleted;

    private bool clueRevealed = false;
    private bool puzzleCompleted = false;
    private int currentStep = 0;

    public void RevealClue()
    {
        clueRevealed = true;

        ShowFeedback(
            "Arrange the memories: Childhood, Wedding, Family.",
            true
        );
    }

    public void SelectChildhood()
    {
        SelectMemory(0, "Childhood");
    }

    public void SelectWedding()
    {
        SelectMemory(1, "Wedding");
    }

    public void SelectFamily()
    {
        SelectMemory(2, "Family");
    }

    private void SelectMemory(int memory, string memoryName)
    {
        if (puzzleCompleted)
            return;

        if (!clueRevealed)
        {
            ShowFeedback("Find the clue first.");
            return;
        }

        if (memory == currentStep)
        {
            currentStep++;

            ShowFeedback(
                memoryName + " memory placed correctly."
            );

            if (currentStep == 3)
            {
                puzzleCompleted = true;

                ShowFeedback(
                    "Family photograph recovered!"
                );

                onPuzzleCompleted?.Invoke();
            }
        }
        else
        {
            currentStep = 0;

            ShowFeedback(
                "Incorrect order. Try again."
            );
        }
    }

    private void ShowFeedback(
        string message, bool recordClue = false)
    {
        Debug.Log("[Living Room] " + message);

        InteractionUIController.ShowPuzzleHint(
            message, recordClue
        );
    }

    public void ResetPuzzle()
    {
        clueRevealed = false;
        puzzleCompleted = false;
        currentStep = 0;
    }
}
