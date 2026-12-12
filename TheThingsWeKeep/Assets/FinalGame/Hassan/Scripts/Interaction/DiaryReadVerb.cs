using UnityEngine;
using UnityEngine.Events;

/// <summary>
/// Read verb for Leena's diary. Space turns the page and closes it after the last one.
/// Releasing with E closes it too. The diary hints at where the symbols are and what order
/// they go in, without just giving the answer away.
/// </summary>
public class DiaryReadVerb : BedroomVerbBase
{
    /// <summary>One page of the diary.</summary>
    [System.Serializable]
    public class Page
    {
        public string heading;
        [TextArea(3, 8)]
        public string body;
    }

    [Header("Diary")]
    [Tooltip("Shown at the top of every page.")]
    [SerializeField] private string diaryTitle = "Leena's Diary";
    [SerializeField] private Page[] pages =
    {
        new Page { heading = "Page 1", body = "Placeholder diary text." }
    };

    [Header("Visuals")]
    [Tooltip("Optional glow that stays on until the diary has been read.")]
    [SerializeField] private GameObject unreadGlow;
    [Tooltip("Model used while the diary is closed.")]
    [SerializeField] private GameObject closedVisual;
    [Tooltip("Model used while it's being read.")]
    [SerializeField] private GameObject openVisual;

    [Header("Diary Events")]
    [Tooltip("Fires the first time the diary is opened.")]
    public UnityEvent onFirstOpened = new UnityEvent();
    [Tooltip("Fires the first time the last page is reached.")]
    public UnityEvent onFinishedReading = new UnityEvent();

    private int pageIndex = -1;
    private bool opened;

    /// <summary>True while a page is on screen.</summary>
    public bool IsOpen => pageIndex >= 0;
    /// <summary>True once the diary has been opened at least once.</summary>
    public bool HasBeenOpened => opened;
    /// <summary>True once every page has been read.</summary>
    public bool HasBeenRead { get; private set; }
    /// <summary>Number of pages.</summary>
    public int PageCount => pages.Length;

    public override string ControlsHint =>
        IsOpen
            ? (pageIndex < pages.Length - 1 ? "Space: Next page   ·   E: Close" : "Space: Close diary   ·   E: Close")
            : "Space: Read   ·   E: Release";

    protected override void Awake()
    {
        base.Awake();
        SetVisual(false);
    }

    private void SetVisual(bool open)
    {
        if (closedVisual != null) closedVisual.SetActive(!open);
        if (openVisual != null) openVisual.SetActive(open);
    }

    protected override void OnVerb()
    {
        if (pages.Length == 0)
            return;

        pageIndex++;
        if (pageIndex >= pages.Length)
        {
            Close();
            return;
        }

        SetVisual(true);
        if (!opened)
        {
            opened = true;
            onFirstOpened.Invoke();
        }
        ShowPage();

        if (pageIndex == pages.Length - 1 && !HasBeenRead)
        {
            HasBeenRead = true;
            if (unreadGlow != null)
                unreadGlow.SetActive(false);
            onFinishedReading.Invoke();
        }
    }

    protected override void OnReleased()
    {
        base.OnReleased();
        if (IsOpen)
            Close();
    }

    private void ShowPage()
    {
        if (Hud == null)
            return;
        Page page = pages[pageIndex];
        string footer = "Page " + (pageIndex + 1) + " of " + pages.Length;
        Hud.ShowDiary(diaryTitle + (string.IsNullOrEmpty(page.heading) ? "" : ": " + page.heading), page.body, footer);
    }

    /// <summary>Closes the diary panel.</summary>
    public void Close()
    {
        pageIndex = -1;
        SetVisual(false);
        if (Hud != null)
            Hud.HideDiary();
    }

    /// <summary>Closes the diary and marks it as unread again.</summary>
    public override void ResetState()
    {
        Close();
        opened = false;
        HasBeenRead = false;
        if (unreadGlow != null)
            unreadGlow.SetActive(true);
        RearmPossessMessage();
    }
}
