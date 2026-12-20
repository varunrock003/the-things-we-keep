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

        Debug.Log("[Living Room] Arrange the memories: Childhood, Wedding, Family.");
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
            Debug.Log("[Living Room] Find the clue first.");
            return;
        }

        if (memory == currentStep)
        {
            currentStep++;

            Debug.Log("[Living Room] " + memoryName + " memory placed correctly.");

            if (currentStep == 3)
            {
                puzzleCompleted = true;

                Debug.Log("[Living Room] Puzzle completed! Family photograph recovered.");

                onPuzzleCompleted?.Invoke();
            }
        }
        else
        {
            currentStep = 0;

            Debug.Log("[Living Room] Incorrect order. Try again.");
        }
    }

    public void ResetPuzzle()
    {
        clueRevealed = false;
        puzzleCompleted = false;
        currentStep = 0;
    }
}