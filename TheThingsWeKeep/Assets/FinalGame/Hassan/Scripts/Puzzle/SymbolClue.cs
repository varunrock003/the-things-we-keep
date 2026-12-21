using System;
using UnityEngine;
using UnityEngine.Events;

/// <summary>
/// One of the hidden symbols: the moon behind the lamp, the star behind the painting
/// and the sun under the elephant. <see cref="Discover"/> fades it in with a soft glow
/// and lets <see cref="BedroomObjectives"/> know.
/// </summary>
/// <remarks>
/// The colour goes through a MaterialPropertyBlock so the shared material never changes.
/// Call <see cref="Discover"/> from whatever uncovers it, like <c>LampRevealVerb.onRevealed</c>.
/// </remarks>
public class SymbolClue : MonoBehaviour
{
    static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

    [Header("Symbol")]
    [SerializeField] private BedroomSymbol symbol = BedroomSymbol.Moon;
    [Tooltip("Shown on the HUD when the symbol is found.")]
    [TextArea(1, 3)]
    [SerializeField] private string discoveryMessage = "A symbol appears.";

    [Header("Decal")]
    [Tooltip("The symbol decal. It gets switched on when found.")]
    [SerializeField] private Renderer decal;
    [Tooltip("Colour once it's fully visible. Anything above 1 glows with bloom.")]
    [ColorUsage(true, true)]
    [SerializeField] private Color glowColor = new Color(1.6f, 1.4f, 0.9f, 1f);
    [Min(0.01f)]
    [SerializeField] private float fadeTime = 0.9f;
    [Tooltip("How much the glow pulses. 0 means a steady glow.")]
    [Range(0f, 1f)]
    [SerializeField] private float pulseStrength = 0.2f;
    [Tooltip("Wait this long after Discover before fading in.")]
    [Min(0f)]
    [SerializeField] private float revealDelay = 0f;

    [Header("Audio")]
    [SerializeField] private AudioSource sfxSource;
    [SerializeField] private AudioClip revealClip;

    [Header("Events")]
    public UnityEvent onDiscovered = new UnityEvent();

    /// <summary>Raised by <see cref="Discover"/>. <see cref="BedroomObjectives"/> listens to it.</summary>
    public event Action<SymbolClue> Discovered;

    private MaterialPropertyBlock block;
    private float visibleTime;
    private float revealTimer;

    /// <summary>The symbol this clue shows.</summary>
    public BedroomSymbol Symbol => symbol;
    /// <summary>True once it's been found.</summary>
    public bool IsDiscovered { get; private set; }
    /// <summary>HUD message for this discovery.</summary>
    public string DiscoveryMessage => discoveryMessage;

    private void Awake()
    {
        HideClue();
    }

    private void Update()
    {
        if (!IsDiscovered || decal == null)
            return;

        if (revealTimer > 0f)
        {
            revealTimer -= Time.deltaTime;
            return;
        }

        if (!decal.gameObject.activeSelf)
            decal.gameObject.SetActive(true);

        visibleTime += Time.deltaTime;
        float alpha = Mathf.SmoothStep(0f, 1f, visibleTime / fadeTime);
        float pulse = 1f - pulseStrength * 0.5f * (1f + Mathf.Sin(visibleTime * 2.2f));
        // Quick flash when it first shows up, then it settles.
        float flash = 1f + 0.8f * Mathf.Exp(-visibleTime * 3f) * alpha;
        ApplyColor(alpha, pulse * flash);
    }

    /// <summary>
    /// Reveals the symbol. Does nothing if it's already found, so it's safe to call more than once.
    /// </summary>
    public void Discover()
    {
        if (IsDiscovered)
            return;

        IsDiscovered = true;
        visibleTime = 0f;
        revealTimer = revealDelay;
        if (decal != null && revealDelay <= 0f)
        {
            decal.gameObject.SetActive(true);
            ApplyColor(0f, 1f);
        }
        if (sfxSource != null && revealClip != null)
            sfxSource.PlayOneShot(revealClip);

        Debug.Log("Symbol discovered: " + symbol);
        Discovered?.Invoke(this);
        onDiscovered.Invoke();
    }

    /// <summary>Hides the symbol again so the room can be replayed.</summary>
    [ContextMenu("Hide Clue")]
    public void HideClue()
    {
        IsDiscovered = false;
        visibleTime = 0f;
        revealTimer = 0f;
        if (decal != null)
        {
            ApplyColor(0f, 1f);
            decal.gameObject.SetActive(false);
        }
    }

    private void ApplyColor(float alpha, float intensity)
    {
        if (decal == null)
            return;
        if (block == null)
            block = new MaterialPropertyBlock();
        Color c = glowColor * intensity;
        c.a = alpha;
        block.SetColor(BaseColorId, c);
        decal.SetPropertyBlock(block);
    }
}
