using UnityEngine;
using UnityEngine.Events;

/// <summary>
/// Base class for the bedroom's verbs: diary, painting, toy and music box.
/// It listens to the <see cref="PossessableObject"/> on the same object, so possessing it with E
/// and pressing Space calls <see cref="OnVerb"/>. The shared possession scripts aren't changed.
/// </summary>
[RequireComponent(typeof(PossessableObject))]
public abstract class BedroomVerbBase : MonoBehaviour
{
    [Header("Prompt")]
    [Tooltip("Controls shown while possessed. Leave empty for \"Space: <verb>  ·  E: Release\".")]
    [SerializeField] protected string controlsHint;
    [Tooltip("Short line shown the first time the object is possessed.")]
    [TextArea(1, 3)]
    [SerializeField] protected string possessMessage;

    [Header("References")]
    [Tooltip("The Spirit's PossessionController. Found automatically if empty.")]
    [SerializeField] protected PossessionController possession;
    [Tooltip("The temporary HUD. Found automatically if empty.")]
    [SerializeField] protected BedroomHUD hud;

    [Header("Audio")]
    [SerializeField] protected AudioSource sfxSource;
    [Tooltip("Plays every time the verb is used.")]
    [SerializeField] protected AudioClip useClip;

    [Header("Events")]
    [Tooltip("Fires every time the verb is used.")]
    public UnityEvent onUsed = new UnityEvent();

    private bool searchedPossession;
    private bool searchedHud;
    private bool wasPossessed;
    private bool shownPossessMessage;

    /// <summary>The PossessableObject this verb belongs to.</summary>
    public PossessableObject Possessable { get; private set; }

    /// <summary>Controls the HUD shows while this object is possessed.</summary>
    public virtual string ControlsHint =>
        string.IsNullOrEmpty(controlsHint)
            ? "Space: " + Possessable.verbName + "   ·   E: Release"
            : controlsHint;

    /// <summary>True while the Spirit is possessing this object.</summary>
    public bool IsPossessed => Possession != null && Possession.CurrentObject == Possessable;

    /// <summary>The Spirit's PossessionController, or null.</summary>
    protected PossessionController Possession
    {
        get
        {
            if (possession == null && !searchedPossession)
            {
                searchedPossession = true;
                possession = FindAnyObjectByType<PossessionController>();
            }
            return possession;
        }
    }

    /// <summary>The temporary HUD, or null.</summary>
    protected BedroomHUD Hud
    {
        get
        {
            if (hud == null && !searchedHud)
            {
                searchedHud = true;
                hud = FindAnyObjectByType<BedroomHUD>();
            }
            return hud;
        }
    }

    protected virtual void Awake()
    {
        Possessable = GetComponent<PossessableObject>();
        if (Possessable.onVerbUsed == null)
            Possessable.onVerbUsed = new UnityEvent();
        Possessable.onVerbUsed.AddListener(HandleVerb);
    }

    protected virtual void OnDestroy()
    {
        if (Possessable != null && Possessable.onVerbUsed != null)
            Possessable.onVerbUsed.RemoveListener(HandleVerb);
    }

    protected virtual void Update()
    {
        bool possessed = IsPossessed;
        if (possessed != wasPossessed)
        {
            wasPossessed = possessed;
            if (possessed) OnPossessed();
            else OnReleased();
        }
    }

    private void HandleVerb()
    {
        PlayClip(useClip);
        onUsed.Invoke();
        OnVerb();
    }

    /// <summary>Called when Space is pressed while this object is possessed.</summary>
    protected abstract void OnVerb();

    /// <summary>Puts the object back how it started for a replay.</summary>
    public abstract void ResetState();

    /// <summary>Called when the Spirit possesses this object.</summary>
    protected virtual void OnPossessed()
    {
        if (!shownPossessMessage && !string.IsNullOrEmpty(possessMessage))
        {
            shownPossessMessage = true;
            ShowMessage(possessMessage);
        }
    }

    /// <summary>Called when the Spirit releases this object.</summary>
    protected virtual void OnReleased() { }

    /// <summary>Lets the first-possession message show again after a reset.</summary>
    protected void RearmPossessMessage() { shownPossessMessage = false; }

    /// <summary>Plays a clip once on <see cref="sfxSource"/> if both are set.</summary>
    protected void PlayClip(AudioClip clip, float volume = 1f)
    {
        if (sfxSource != null && clip != null)
            sfxSource.PlayOneShot(clip, volume);
    }

    /// <summary>Shows a short message on the HUD if there is one.</summary>
    protected void ShowMessage(string message)
    {
        if (Hud != null && !string.IsNullOrEmpty(message))
            Hud.ShowToast(message);
    }
}
