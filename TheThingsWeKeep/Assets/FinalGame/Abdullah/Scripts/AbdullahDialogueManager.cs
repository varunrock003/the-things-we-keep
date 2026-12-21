
using UnityEngine;
using TMPro;
using UnityEngine.Events;

public class AbdullahDialogueManager : MonoBehaviour
{
    public GameObject dialoguePanel;
    public TMP_Text speakerText;
    public TMP_Text dialogueText;

    public UnityEvent onDialogueFinished;
    public UnityEvent onEndingFinished;

    private string[] speakers;
    private string[] lines;
    private int currentLine;
    private bool showingEnding;

    private void Awake()
    {
        ResetDialogue();
    }

    public void ShowOpening()
    {
        BeginDialogue(
            new string[] { "Leena", "Leena", "Narrator" },
            new string[]
            {
                "It's been so long since I came back here.",
                "Everything feels familiar, but somehow the memories are slipping away.",
                "Some memories never truly disappear. Explore the house and recover Leena's forgotten memories."
            }
        );
    }

    public void ShowDeskClue()
    {
        BeginDialogue(
            new string[] { "Grandmother's Note" },
            new string[]
            {
                "Remember what we made together, then the moments we captured, and finally the song that carried you to sleep."
            }
        );
    }

    public void ShowRecipeMemory()
    {
        BeginDialogue(
            new string[] { "Leena", "Leena" },
            new string[]
            {
                "Grandma used to make this every Sunday.",
                "I can almost remember the smell of her cooking."
            }
        );
    }

    public void ShowPhotographMemory()
    {
        BeginDialogue(
            new string[] { "Leena", "Leena" },
            new string[]
            {
                "I remember this photograph.",
                "I never realized how much those little moments would mean."
            }
        );
    }

    public void ShowMelodyMemory()
    {
        BeginDialogue(
            new string[] { "Leena", "Leena" },
            new string[]
            {
                "She played this melody whenever I couldn't sleep.",
                "I thought I had forgotten it."
            }
        );
    }

    public void ShowEnding()
    {
        BeginDialogue(
            new string[]
            {
                "Grandmother's Letter",
                "Grandmother's Letter",
                "Leena",
                "Leena",
                "Narrator"
            },
            new string[]
            {
                "My dearest Leena, remember that love isn't something we leave behind.",
                "It stays in the meals we share, the moments we capture, and the songs we carry with us.",
                "I thought coming back here would remind me of everything I lost.",
                "Instead, it reminded me of everything I still have.",
                "Some things are never truly lost."
            },
            true
        );
    }

    private void BeginDialogue(
        string[] newSpeakers,
        string[] newLines,
        bool ending = false)
    {
        speakers = newSpeakers;
        lines = newLines;
        currentLine = 0;
        showingEnding = ending;

        dialoguePanel.SetActive(true);
        DisplayLine();
    }

    private void DisplayLine()
    {
        speakerText.text = speakers[currentLine];
        dialogueText.text = lines[currentLine];
    }

    public void NextLine()
    {
        if (lines == null || !dialoguePanel.activeSelf)
            return;

        currentLine++;

        if (currentLine >= lines.Length)
        {
            dialoguePanel.SetActive(false);

            bool wasEnding = showingEnding;
            showingEnding = false;

            onDialogueFinished?.Invoke();

            if (wasEnding)
                onEndingFinished?.Invoke();

            return;
        }

        DisplayLine();
    }

    public void ResetDialogue()
    {
        currentLine = 0;
        showingEnding = false;
        lines = null;
        dialoguePanel.SetActive(false);
    }
}
