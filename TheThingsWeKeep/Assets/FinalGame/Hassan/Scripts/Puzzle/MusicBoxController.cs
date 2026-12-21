using UnityEngine;

/// <summary>
/// Input, visuals and sound for the music box. While it's possessed, A/D or the arrow keys
/// turn the dial and Space presses the symbol showing. The actual combination logic is in
/// <see cref="MusicBoxPuzzle"/>. This just reacts to its events, animates the box and
/// plays the melody once it's solved.
/// </summary>
[RequireComponent(typeof(MusicBoxPuzzle))]
public class MusicBoxController : BedroomVerbBase
{
    static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    static readonly int BaseMapId = Shader.PropertyToID("_BaseMap");

    [Header("Symbols")]
    [Tooltip("One icon per symbol, in enum order: Moon, Star, Sun, Heart, Cloud.")]
    [SerializeField] private Texture2D[] symbolIcons = new Texture2D[5];
    [Tooltip("Shown in an empty slot.")]
    [SerializeField] private Texture2D emptySlotIcon;
    [Tooltip("The three slots on the front that show what's been pressed.")]
    [SerializeField] private Renderer[] slotRenderers = new Renderer[3];
    [Tooltip("Shows the symbol the dial is on.")]
    [SerializeField] private Renderer dialRenderer;
    [Tooltip("Turns when the dial changes.")]
    [SerializeField] private Transform dialKnob;

    [Header("Slot Colours (HDR)")]
    [ColorUsage(true, true)] [SerializeField] private Color slotEmpty = new Color(0.25f, 0.2f, 0.15f, 0.35f);
    [ColorUsage(true, true)] [SerializeField] private Color slotFilled = new Color(0.9f, 1.6f, 1.9f, 1f);
    [ColorUsage(true, true)] [SerializeField] private Color slotWrong = new Color(2.2f, 0.35f, 0.3f, 1f);
    [ColorUsage(true, true)] [SerializeField] private Color slotSolved = new Color(2.4f, 1.8f, 0.6f, 1f);
    [ColorUsage(true, true)] [SerializeField] private Color dialColor = new Color(1.4f, 1.3f, 1.1f, 1f);

    [Header("Mechanism")]
    [Tooltip("Lid hinge. Swings open when solved.")]
    [SerializeField] private Transform lidHinge;
    [SerializeField] private Vector3 lidOpenEuler = new Vector3(105f, 0f, 0f);
    [Min(0.05f)]
    [SerializeField] private float lidOpenTime = 1.4f;
    [Tooltip("Spins while the melody plays.")]
    [SerializeField] private Transform cylinder;
    [SerializeField] private Vector3 cylinderAxis = Vector3.right;
    [Tooltip("Key on the side. Turns while the melody plays.")]
    [SerializeField] private Transform windKey;
    [SerializeField] private Vector3 windKeyAxis = Vector3.right;
    [Tooltip("Optional little dancer that rises and spins while the melody plays.")]
    [SerializeField] private Transform dancer;
    [SerializeField] private float dancerRise = 0.06f;
    [Tooltip("Shakes on a wrong combination. Uses the first child if empty.")]
    [SerializeField] private Transform shakeTarget;

    [Header("Audio")]
    [Tooltip("Plays the melody.")]
    [SerializeField] private AudioSource melodySource;
    [SerializeField] private AudioClip melodyClip;
    [SerializeField] private AudioClip turnClip;
    [SerializeField] private AudioClip pressClip;
    [SerializeField] private AudioClip wrongClip;
    [SerializeField] private AudioClip solvedClip;
    [Tooltip("How far the background music drops while the melody plays.")]
    [Range(0f, 1f)]
    [SerializeField] private float musicDuck = 0.2f;

    [Header("Reward")]
    [Tooltip("PF_MemoryRecoveryFX, played when it's solved.")]
    [SerializeField] private MemoryRecoveryFX memoryFx;
    [Tooltip("Where the effect shows up. Uses this object if empty.")]
    [SerializeField] private Transform fxAnchor;

    private MusicBoxPuzzle puzzle;
    private MaterialPropertyBlock block;
    private Quaternion lidClosed, knobRest;
    private Vector3 dancerRest;
    private Vector3 shakeRest;
    private float lidT;
    private float shakeTimer;
    private float wrongFlashTimer;
    private float solvedGlowTimer;
    private float dialTurn, dialTurnTarget;
    private bool playing;
    private SpiritMovement pausedMovement;
    private float playStartedAt;

    /// <summary>The puzzle logic for this box.</summary>
    public MusicBoxPuzzle Puzzle => puzzle;
    /// <summary>Icon for a symbol, or null.</summary>
    public Texture2D GetIcon(BedroomSymbol s)
    {
        int i = (int)s;
        return symbolIcons != null && i >= 0 && i < symbolIcons.Length ? symbolIcons[i] : null;
    }
    /// <summary>True while the melody is playing.</summary>
    public bool IsPlayingMelody => playing;

    public override string ControlsHint =>
        puzzle != null && puzzle.IsSolved
            ? "Space: Play the melody   ·   E: Release"
            : "A / D: Turn dial   ·   Space: Press symbol   ·   E: Release";

    protected override void Awake()
    {
        base.Awake();
        puzzle = GetComponent<MusicBoxPuzzle>();
        if (shakeTarget == null && transform.childCount > 0)
            shakeTarget = transform.GetChild(0);
        if (shakeTarget != null) shakeRest = shakeTarget.localPosition;
        if (lidHinge != null) lidClosed = lidHinge.localRotation;
        if (dialKnob != null) knobRest = dialKnob.localRotation;
        if (dancer != null) dancerRest = dancer.localPosition;
        if (fxAnchor == null) fxAnchor = transform;

        puzzle.OnSymbolSelected.AddListener(HandleSelected);
        puzzle.OnSymbolEntered.AddListener(HandleEntered);
        puzzle.OnIncorrectCombination.AddListener(HandleWrong);
        puzzle.OnEntryCleared.AddListener(RefreshSlots);
        puzzle.OnPuzzleCompleted.AddListener(HandleSolved);
        puzzle.OnPuzzleReset.AddListener(HandleReset);
    }

    protected override void OnDestroy()
    {
        base.OnDestroy();
        if (puzzle == null) return;
        puzzle.OnSymbolSelected.RemoveListener(HandleSelected);
        puzzle.OnSymbolEntered.RemoveListener(HandleEntered);
        puzzle.OnIncorrectCombination.RemoveListener(HandleWrong);
        puzzle.OnEntryCleared.RemoveListener(RefreshSlots);
        puzzle.OnPuzzleCompleted.RemoveListener(HandleSolved);
        puzzle.OnPuzzleReset.RemoveListener(HandleReset);
    }

    private void Start()
    {
        RefreshSlots();
        RefreshDial();
    }

    protected override void Update()
    {
        base.Update();

        if (IsPossessed && !puzzle.IsSolved)
        {
            if (Input.GetKeyDown(KeyCode.A) || Input.GetKeyDown(KeyCode.LeftArrow))
                puzzle.TurnDial(-1);
            if (Input.GetKeyDown(KeyCode.D) || Input.GetKeyDown(KeyCode.RightArrow))
                puzzle.TurnDial(1);
        }

        AnimateMechanism();
        AnimateFeedback();
    }

    protected override void OnVerb()
    {
        if (puzzle.IsSolved)
        {
            if (playing) StopMelody();
            else PlayMelody();
            return;
        }
        if (!puzzle.EnterSelected())
            PlayClip(turnClip, 0.4f);
    }

    protected override void OnPossessed()
    {
        base.OnPossessed();
        RefreshDial();

        // A/D turn the dial here, so stop them from also moving the Spirit.
        var movement = Possession != null ? Possession.GetComponent<SpiritMovement>() : null;
        if (movement != null && movement.enabled)
        {
            movement.enabled = false;
            pausedMovement = movement;
        }
    }


    protected override void OnReleased()
    {
        base.OnReleased();

        StopMelody();

        if (pausedMovement != null)
        {
            pausedMovement.enabled = true;
            pausedMovement = null;
        }
    }


    private void HandleSelected(BedroomSymbol symbol)
    {
        PlayClip(turnClip, 0.8f);
        dialTurnTarget += 72f;
        RefreshDial();
    }

    private void HandleEntered(BedroomSymbol symbol, int slot)
    {
        PlayClip(pressClip);
        RefreshSlots();
    }

    private void HandleWrong()
    {
        PlayClip(wrongClip);
        shakeTimer = 0.5f;
        wrongFlashTimer = 1.2f;
        RefreshSlots();
    }

    private void HandleSolved()
    {
        PlayClip(solvedClip);
        solvedGlowTimer = 1.5f;
        RefreshSlots();
        PlayMelody();
        if (memoryFx != null)
            memoryFx.PlayAt(fxAnchor);
    }

    private void HandleReset()
    {
        StopMelody();
        lidT = 0f;
        shakeTimer = wrongFlashTimer = solvedGlowTimer = 0f;
        if (lidHinge != null) lidHinge.localRotation = lidClosed;
        if (dancer != null) dancer.localPosition = dancerRest;
        RefreshSlots();
        RefreshDial();
    }

    /// <summary>Plays the melody and drops the background music while it plays.</summary>
    public void PlayMelody()
    {
        if (melodySource == null || melodyClip == null)
            return;
        melodySource.clip = melodyClip;
        melodySource.loop = false;
        melodySource.Play();
        playing = true;
        playStartedAt = Time.time;
        if (HouseAudioController.Instance != null)
            HouseAudioController.Instance.Duck(musicDuck, melodyClip.length + 0.5f);
    }

    /// <summary>Stops the melody.</summary>
    public void StopMelody()
    {
        if (melodySource != null)
            melodySource.Stop();
        if (playing && HouseAudioController.Instance != null)
            HouseAudioController.Instance.Duck(1f, 0f);
        playing = false;
    }

    /// <inheritdoc cref="BedroomVerbBase.ResetState"/>
    public override void ResetState()
    {
        puzzle.ResetPuzzle();
        RearmPossessMessage();
    }

    private void AnimateMechanism()
    {
        // A compressed clip can take a moment to report isPlaying, so give it half a second.
        if (playing && melodySource != null && !melodySource.isPlaying && Time.time - playStartedAt > 0.5f)
            playing = false;

        float lidTarget = puzzle.IsSolved ? 1f : 0f;
        lidT = Mathf.MoveTowards(lidT, lidTarget, Time.deltaTime / lidOpenTime);
        if (lidHinge != null)
        {
            float eased = 1f - Mathf.Pow(1f - lidT, 3f);
            lidHinge.localRotation = lidClosed * Quaternion.Euler(lidOpenEuler * eased);
        }

        if (playing)
        {
            if (cylinder != null) cylinder.Rotate(cylinderAxis, 40f * Time.deltaTime, Space.Self);
            if (windKey != null) windKey.Rotate(windKeyAxis, -25f * Time.deltaTime, Space.Self);
        }
        if (dancer != null)
        {
            float rise = lidT;
            dancer.localPosition = dancerRest + Vector3.up * dancerRise * rise;
            if (playing) dancer.Rotate(Vector3.up, 60f * Time.deltaTime, Space.Self);
        }

        if (dialKnob != null)
        {
            dialTurn = Mathf.Lerp(dialTurn, dialTurnTarget, 1f - Mathf.Exp(-14f * Time.deltaTime));
            dialKnob.localRotation = knobRest * Quaternion.Euler(0f, 0f, -dialTurn);
        }
    }

    private void AnimateFeedback()
    {
        if (shakeTarget != null)
        {
            if (shakeTimer > 0f)
            {
                shakeTimer -= Time.deltaTime;
                float s = Mathf.Sin(Time.time * 70f) * 0.012f * Mathf.Clamp01(shakeTimer / 0.5f);
                shakeTarget.localPosition = shakeRest + new Vector3(s, 0f, 0f);
            }
            else
            {
                shakeTarget.localPosition = shakeRest;
            }
        }

        if (wrongFlashTimer > 0f || solvedGlowTimer > 0f)
        {
            wrongFlashTimer = Mathf.Max(0f, wrongFlashTimer - Time.deltaTime);
            solvedGlowTimer = Mathf.Max(0f, solvedGlowTimer - Time.deltaTime);
            RefreshSlots();
        }
    }

    private void RefreshSlots()
    {
        if (slotRenderers == null)
            return;
        var entered = puzzle.IsSolved ? puzzle.Solution : puzzle.Entered;
        for (int i = 0; i < slotRenderers.Length; i++)
        {
            Renderer r = slotRenderers[i];
            if (r == null)
                continue;
            bool filled = i < entered.Count;
            Color c = slotEmpty;
            if (filled)
            {
                if (puzzle.IsSolved)
                    c = Color.Lerp(slotSolved, slotSolved * 2.2f, solvedGlowTimer / 1.5f);
                else if (puzzle.IsShowingWrongAttempt)
                    c = Color.Lerp(slotFilled, slotWrong, Mathf.PingPong(wrongFlashTimer * 6f, 1f) * 0.5f + 0.5f);
                else
                    c = slotFilled;
            }
            Texture2D icon = filled ? GetIcon(entered[i]) : null;
            SetQuad(r, icon, c, filled);
        }
    }

    private void RefreshDial()
    {
        if (dialRenderer == null)
            return;
        SetQuad(dialRenderer, GetIcon(puzzle.SelectedSymbol), puzzle.IsSolved ? slotSolved : dialColor, true);
    }

    private void SetQuad(Renderer r, Texture2D icon, Color color, bool visible)
    {
        if (block == null)
            block = new MaterialPropertyBlock();
        r.GetPropertyBlock(block);
        if (icon == null)
            icon = emptySlotIcon != null ? emptySlotIcon : Texture2D.whiteTexture;
        block.SetTexture(BaseMapId, icon);
        if (!visible)
            color.a *= 0.35f;
        block.SetColor(BaseColorId, color);
        r.SetPropertyBlock(block);
    }
}
