using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Temporary UI for the bedroom: objective, prompt, messages, diary page, music box dial,
/// found symbols and the memory recovered banner. It builds its own Canvas at runtime so
/// there's nothing to wire up. The final UI can replace it by listening to
/// <see cref="BedroomObjectives"/> and <see cref="MusicBoxPuzzle"/> instead.
/// </summary>
public class BedroomHUD : MonoBehaviour
{
    [Header("References")]
    [Tooltip("The Spirit's PossessionController. Found automatically if empty.")]
    [SerializeField] private PossessionController possession;
    [Tooltip("Music box whose dial shows up while it's possessed.")]
    [SerializeField] private MusicBoxController musicBox;
    [Tooltip("One icon per symbol, in enum order.")]
    [SerializeField] private Texture2D[] symbolIcons = new Texture2D[5];

    [Header("Style")]
    [SerializeField] private TMP_FontAsset font;
    [SerializeField] private Color panelColor = new Color(0.08f, 0.07f, 0.1f, 0.72f);
    [SerializeField] private Color textColor = new Color(0.97f, 0.94f, 0.86f, 1f);
    [SerializeField] private Color accentColor = new Color(0.55f, 0.9f, 1f, 1f);
    [SerializeField] private Color goldColor = new Color(1f, 0.83f, 0.42f, 1f);
    [SerializeField] private Color paperColor = new Color(0.96f, 0.91f, 0.78f, 0.97f);
    [SerializeField] private Color inkColor = new Color(0.22f, 0.16f, 0.12f, 1f);
    [Min(0.5f)]
    [SerializeField] private float toastSeconds = 4.5f;
    [Min(0.5f)]
    [SerializeField] private float bannerSeconds = 6.5f;
    [Tooltip("Shown when nothing is in reach.")]
    [SerializeField] private string movePrompt = "WASD / Arrows: Move";

    private RectTransform root;
    private TMP_Text objectiveText;
    private GameObject objectivePanel;
    private TMP_Text promptText;
    private GameObject promptPanel;
    private TMP_Text toastText;
    private CanvasGroup toastGroup;
    private GameObject diaryPanel;
    private TMP_Text diaryTitle, diaryBody, diaryFooter;
    private GameObject dialPanel;
    private Image[] dialSlots;
    private Image dialSelected;
    private TMP_Text dialName;
    private TMP_Text dialStatus;
    private Image[] trayIcons;
    private GameObject trayPanel;
    private CanvasGroup bannerGroup;
    private TMP_Text bannerTitle, bannerBody;

    private readonly Queue<string> toastQueue = new Queue<string>();
    private float toastTimer;
    private float bannerTimer;
    private readonly Dictionary<Texture2D, Sprite> sprites = new Dictionary<Texture2D, Sprite>();
    private bool built;

    private void Awake()
    {
        Build();
    }

    private void Start()
    {
        if (possession == null)
            possession = FindAnyObjectByType<PossessionController>();
        if (musicBox == null)
            musicBox = FindAnyObjectByType<MusicBoxController>();
        if (musicBox != null)
        {
            musicBox.Puzzle.OnPuzzleCompleted.AddListener(HandleSolved);
        }
    }

    private void OnDestroy()
    {
        if (musicBox != null && musicBox.Puzzle != null)
            musicBox.Puzzle.OnPuzzleCompleted.RemoveListener(HandleSolved);
    }
    [SerializeField] private Transform bedroomRoot;
    private void Update()
    {
        bool visible = possession != null && possession.InputAllowed;

        if (visible && bedroomRoot != null)
        {
            Vector3 p = bedroomRoot.InverseTransformPoint(
                possession.transform.position);

            visible = Mathf.Abs(p.x) <= 3.4f &&
                      Mathf.Abs(p.z) <= 2.9f;
        }

        if (root != null)
            root.gameObject.SetActive(visible);

        if (!visible)
            return;
        UpdatePrompt();
        UpdateDial();
        UpdateToast();
        UpdateBanner();
    }

    /// <summary>Sets the objective. Empty hides it.</summary>
    public void SetObjective(string text)
    {
        if (!built) Build();
        objectivePanel.SetActive(!string.IsNullOrEmpty(text));
        objectiveText.text = text;
    }

    /// <summary>Shows a short message near the bottom of the screen.</summary>
    public void ShowToast(string message)
    {
        if (!built) Build();
        if (string.IsNullOrEmpty(message)) return;
        if (toastQueue.Contains(message) || (toastTimer > 0f && toastText.text == message)) return;
        // Only keep one message waiting so they never fall behind what's happening.
        while (toastQueue.Count >= 1) toastQueue.Dequeue();
        toastQueue.Enqueue(message);
        if (toastTimer <= 0f) NextToast();
        else toastTimer = Mathf.Min(toastTimer, 1.2f);
    }

    /// <summary>Shows a diary page.</summary>
    public void ShowDiary(string title, string body, string footer)
    {
        if (!built) Build();
        diaryTitle.text = title;
        diaryBody.text = body;
        diaryFooter.text = footer;
        diaryPanel.SetActive(true);
    }

    /// <summary>Hides the diary page.</summary>
    public void HideDiary()
    {
        if (!built) Build();
        diaryPanel.SetActive(false);
    }

    /// <summary>Fills the symbol tray. Anything not found yet shows as "?".</summary>
    public void SetSymbolTray(IReadOnlyList<BedroomSymbol> found)
    {
        if (!built) Build();
        for (int i = 0; i < trayIcons.Length; i++)
        {
            bool has = found != null && i < found.Count;
            trayIcons[i].sprite = has ? GetSprite(found[i]) : null;
            trayIcons[i].color = has ? goldColor : new Color(1f, 1f, 1f, 0.12f);
            trayIcons[i].transform.GetChild(0).gameObject.SetActive(!has);
        }
    }

    /// <summary>Shows the big memory recovered banner.</summary>
    public void ShowMemoryBanner(string title, string body)
    {
        if (!built) Build();
        bannerTitle.text = title;
        bannerBody.text = body;
        bannerTimer = bannerSeconds;
        ClearToasts();
    }

    /// <summary>Clears any waiting messages and hides the current one.</summary>
    public void ClearToasts()
    {
        if (!built) return;
        toastQueue.Clear();
        toastTimer = 0f;
        toastGroup.alpha = 0f;
    }

    private void HandleSolved()
    {
        ShowMemoryBanner("Memory Recovered",
            "Every night, Grandmother wound the little music box and hummed along\nuntil Leena fell asleep. The melody was never lost, it was only waiting.");
    }

    private void UpdatePrompt()
    {
        if (possession == null || diaryPanel.activeSelf)
        {
            promptPanel.SetActive(possession == null ? false : !diaryPanel.activeSelf);
            if (diaryPanel.activeSelf) return;
        }

        string text;
        PossessableObject current = possession != null ? possession.CurrentObject : null;
        if (current != null)
        {
            var verb = current.GetComponent<BedroomVerbBase>();
            string hint = verb != null ? verb.ControlsHint : "Space: " + current.verbName + "   ·   E: Release";
            text = "<color=#" + ColorUtility.ToHtmlStringRGB(accentColor) + ">" + current.objectName + "</color>     " + hint;
        }
        else
        {
            PossessableObject nearby = FindNearby();
            text = nearby != null
                ? "E: Possess <color=#" + ColorUtility.ToHtmlStringRGB(accentColor) + ">" + nearby.objectName + "</color>"
                : movePrompt;
        }
        promptPanel.SetActive(true);
        promptText.text = text;
    }

    /// <summary>Same rule TryPossess uses: the closest active object in range.</summary>
    private PossessableObject FindNearby()
    {
        if (possession == null || possession.objectsInRoom == null) return null;
        PossessableObject nearest = null;
        float best = possession.possessionRange;
        Vector3 p = possession.transform.position;
        foreach (var obj in possession.objectsInRoom)
        {
            if (obj == null || !obj.isActiveAndEnabled) continue;
            float d = Vector3.Distance(p, obj.transform.position);
            if (d <= best) { best = d; nearest = obj; }
        }
        return nearest;
    }

    private void UpdateDial()
    {
        bool show = musicBox != null && possession != null &&
                    possession.CurrentObject == musicBox.Possessable && !diaryPanel.activeSelf;
        dialPanel.SetActive(show);
        if (!show) return;

        MusicBoxPuzzle puzzle = musicBox.Puzzle;
        var entered = puzzle.IsSolved ? puzzle.Solution : puzzle.Entered;
        for (int i = 0; i < dialSlots.Length; i++)
        {
            bool filled = i < entered.Count;
            dialSlots[i].sprite = filled ? GetSprite(entered[i]) : null;
            Color c = filled ? accentColor : new Color(1f, 1f, 1f, 0.15f);
            if (puzzle.IsSolved) c = goldColor;
            else if (puzzle.IsShowingWrongAttempt) c = Color.Lerp(new Color(1f, 0.35f, 0.3f), accentColor, Mathf.PingPong(Time.time * 6f, 1f) * 0.3f);
            dialSlots[i].color = c;
        }
        dialSelected.sprite = GetSprite(puzzle.SelectedSymbol);
        dialSelected.color = puzzle.IsSolved ? goldColor : Color.white;
        dialName.text = puzzle.IsSolved ? "The box is open" : "<   " + puzzle.SelectedSymbol + "   >";
        if (puzzle.IsSolved)
            dialStatus.text = "<color=#" + ColorUtility.ToHtmlStringRGB(goldColor) + ">The melody plays.</color>";
        else if (puzzle.IsShowingWrongAttempt)
            dialStatus.text = "<color=#FF7766>That's not the right order...</color>";
        else
            dialStatus.text = "Symbols pressed: " + puzzle.Entered.Count + " / " + puzzle.SolutionLength;
    }

    private void UpdateToast()
    {
        if (toastTimer > 0f)
        {
            toastTimer -= Time.unscaledDeltaTime;
            float a = Mathf.Clamp01(toastTimer / 0.4f) * Mathf.Clamp01((toastSeconds - toastTimer) / 0.25f);
            toastGroup.alpha = a;
            if (toastTimer <= 0f)
                NextToast();
        }
    }

    private void NextToast()
    {
        if (toastQueue.Count == 0)
        {
            toastGroup.alpha = 0f;
            toastTimer = 0f;
            return;
        }
        toastText.text = toastQueue.Dequeue();
        toastTimer = toastSeconds;
    }

    private void UpdateBanner()
    {
        if (bannerTimer > 0f)
        {
            bannerTimer -= Time.unscaledDeltaTime;
            float elapsed = bannerSeconds - bannerTimer;
            bannerGroup.alpha = Mathf.Clamp01(elapsed / 0.8f) * Mathf.Clamp01(bannerTimer / 1.2f);
            bannerGroup.transform.localScale = Vector3.one * (0.96f + 0.04f * Mathf.Clamp01(elapsed / 0.8f));
        }
        else
        {
            bannerGroup.alpha = 0f;
        }
    }

    private Sprite GetSprite(BedroomSymbol symbol)
    {
        int i = (int)symbol;
        if (symbolIcons == null || i >= symbolIcons.Length || symbolIcons[i] == null) return null;
        Texture2D tex = symbolIcons[i];
        if (!sprites.TryGetValue(tex, out Sprite s))
        {
            s = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f));
            sprites[tex] = s;
        }
        return s;
    }

    private void Build()
    {
        if (built) return;
        built = true;
        if (font == null) font = TMP_Settings.defaultFontAsset;

        var canvasGo = new GameObject("BedroomHUD_Canvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
        canvasGo.transform.SetParent(transform, false);
        var canvas = canvasGo.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 50;
        var scaler = canvasGo.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 0.5f;
        root = (RectTransform)canvasGo.transform;

        // Top left, under the PossessionController's OnGUI label.
        objectivePanel = Panel("Objective", root, new Vector2(0, 1), new Vector2(0, 1), new Vector2(28, -155), new Vector2(620, 92), panelColor);
        Text("Label", objectivePanel.transform, "OBJECTIVE", 18, accentColor, TextAlignmentOptions.TopLeft, new Vector2(20, -12), new Vector2(580, 26), FontStyles.Bold);
        objectiveText = Text("Text", objectivePanel.transform, "", 26, textColor, TextAlignmentOptions.TopLeft, new Vector2(20, -38), new Vector2(580, 50));
        objectivePanel.SetActive(false);

        // Top right.
        trayPanel = Panel("Symbols", root, new Vector2(1, 1), new Vector2(1, 1), new Vector2(-28, -125), new Vector2(300, 112), panelColor);
        Text("Label", trayPanel.transform, "SYMBOLS FOUND", 18, accentColor, TextAlignmentOptions.Top, new Vector2(0, -10), new Vector2(300, 26), FontStyles.Bold, center: true);
        trayIcons = new Image[3];
        for (int i = 0; i < 3; i++)
        {
            var img = ImageAt("Icon" + i, trayPanel.transform, new Vector2(-80 + i * 80, -66), new Vector2(60, 60));
            trayIcons[i] = img;
            Text("Unknown", img.transform, "?", 34, new Color(1, 1, 1, 0.35f), TextAlignmentOptions.Center, Vector2.zero, new Vector2(60, 60), center: true, centerAnchor: true);
        }

        // Bottom centre.
        promptPanel = Panel("Prompt", root, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 100), new Vector2(1100, 64), panelColor);
        promptText = Text("Text", promptPanel.transform, "", 28, textColor, TextAlignmentOptions.Center, Vector2.zero, new Vector2(1080, 64), center: true, centerAnchor: true);

        // Just above the prompt.
        var toastPanel = Panel("Toast", root, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 184), new Vector2(1200, 70), new Color(0, 0, 0, 0));
        toastGroup = toastPanel.AddComponent<CanvasGroup>();
        toastGroup.alpha = 0f;
        toastText = Text("Text", toastPanel.transform, "", 30, textColor, TextAlignmentOptions.Center, Vector2.zero, new Vector2(1200, 70), FontStyles.Italic, center: true, centerAnchor: true);
        toastText.outlineWidth = 0.18f;
        toastText.outlineColor = new Color32(0, 0, 0, 200);

        // Above the messages.
        dialPanel = Panel("Dial", root, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 270), new Vector2(560, 250), panelColor);
        Text("Label", dialPanel.transform, "MUSIC BOX", 18, accentColor, TextAlignmentOptions.Top, new Vector2(0, -10), new Vector2(560, 26), FontStyles.Bold, center: true);
        dialSlots = new Image[3];
        for (int i = 0; i < 3; i++)
        {
            Panel("SlotBg" + i, dialPanel.transform, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(-110 + i * 110, -44), new Vector2(84, 84), new Color(1, 1, 1, 0.06f));
            dialSlots[i] = ImageAt("Slot" + i, dialPanel.transform, new Vector2(-110 + i * 110, -86), new Vector2(70, 70));
        }
        dialSelected = ImageAt("Selected", dialPanel.transform, new Vector2(0, -170), new Vector2(54, 54));
        dialName = Text("Name", dialPanel.transform, "", 26,
     textColor, TextAlignmentOptions.Center,
     new Vector2(0, -195), new Vector2(520, 30),
     center: true);
        dialStatus = Text("Status", dialPanel.transform, "", 20,
    new Color(textColor.r, textColor.g, textColor.b, 0.75f),
    TextAlignmentOptions.Center,
    new Vector2(0, -225), new Vector2(520, 24),
    center: true);
        dialPanel.SetActive(false);

        // Middle of the screen.
        diaryPanel = Panel("Diary", root, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 40), new Vector2(880, 560), paperColor);
        var spine = Panel("Spine", diaryPanel.transform, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(0, 0), new Vector2(18, 560), new Color(0.55f, 0.25f, 0.2f, 1f));
        spine.GetComponent<RectTransform>().pivot = new Vector2(0, 0.5f);
        diaryTitle = Text("Title", diaryPanel.transform, "", 32, inkColor, TextAlignmentOptions.Top, new Vector2(0, -28), new Vector2(780, 44), FontStyles.Bold | FontStyles.Italic, center: true);
        diaryBody = Text("Body", diaryPanel.transform, "", 29, inkColor, TextAlignmentOptions.TopLeft, new Vector2(0, -92), new Vector2(760, 390), FontStyles.Italic, center: true);
        diaryBody.lineSpacing = 12f;
        diaryFooter = Text("Footer", diaryPanel.transform, "", 20, new Color(inkColor.r, inkColor.g, inkColor.b, 0.7f), TextAlignmentOptions.Bottom, new Vector2(0, -510), new Vector2(780, 30), center: true);
        diaryPanel.SetActive(false);

        // Upper middle.
        var banner = Panel("MemoryBanner", root, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0, -200), new Vector2(1000, 190), new Color(0.1f, 0.07f, 0.02f, 0.78f));
        bannerGroup = banner.AddComponent<CanvasGroup>();
        bannerGroup.alpha = 0f;
        bannerGroup.blocksRaycasts = false;
        bannerTitle = Text("Title", banner.transform, "", 46, goldColor, TextAlignmentOptions.Top, new Vector2(0, -20), new Vector2(960, 60), FontStyles.Bold, center: true);
        bannerBody = Text("Body", banner.transform, "", 26, textColor, TextAlignmentOptions.Top, new Vector2(0, -88), new Vector2(960, 90), FontStyles.Italic, center: true);
    }

    private static GameObject Panel(string name, Transform parent, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 size, Color color)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image));
        go.transform.SetParent(parent, false);
        var rt = (RectTransform)go.transform;
        rt.anchorMin = rt.anchorMax = anchor;
        rt.pivot = pivot;
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;
        var img = go.GetComponent<Image>();
        img.color = color;
        img.raycastTarget = false;
        return go;
    }

    private static Image ImageAt(string name, Transform parent, Vector2 pos, Vector2 size)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image));
        go.transform.SetParent(parent, false);
        var rt = (RectTransform)go.transform;
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 1f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;
        var img = go.GetComponent<Image>();
        img.preserveAspect = true;
        img.raycastTarget = false;
        return img;
    }

    private TMP_Text Text(string name, Transform parent, string text, float size, Color color,
        TextAlignmentOptions align, Vector2 pos, Vector2 box, FontStyles style = FontStyles.Normal,
        bool center = false, bool centerAnchor = false)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        var rt = (RectTransform)go.transform;
        if (centerAnchor)
        {
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
        }
        else
        {
            rt.anchorMin = rt.anchorMax = new Vector2(center ? 0.5f : 0f, 1f);
            rt.pivot = new Vector2(center ? 0.5f : 0f, 1f);
        }
        rt.anchoredPosition = pos;
        rt.sizeDelta = box;
        var tmp = go.AddComponent<TextMeshProUGUI>();
        if (font != null) tmp.font = font;
        tmp.text = text;
        tmp.fontSize = size;
        tmp.color = color;
        tmp.alignment = align;
        tmp.fontStyle = style;
        tmp.textWrappingMode = TextWrappingModes.Normal;
        tmp.raycastTarget = false;
        return tmp;
    }
}
