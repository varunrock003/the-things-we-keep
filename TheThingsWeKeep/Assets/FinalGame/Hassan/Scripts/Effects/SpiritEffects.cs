using UnityEngine;

/// <summary>
/// The Spirit's look, on PF_SpiritEffects: a pulsing cyan core, soft particles, a trail, a light,
/// and a burst, tether and sparkle when it possesses or releases something.
/// Put the prefab under the Spirit. It only listens to the PossessionController, so movement
/// and possession stay untouched.
/// </summary>
public class SpiritEffects : MonoBehaviour
{
    static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");
    static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

    [Header("Spirit")]
    [Tooltip("The Spirit's PossessionController. Found in the parents if empty.")]
    [SerializeField] private PossessionController possession;
    [Tooltip("Old Spirit visuals to hide while this is on, like the placeholder sphere.")]
    [SerializeField] private Renderer[] hideRenderers;

    [Header("Core")]
    [SerializeField] private Transform core;
    [SerializeField] private Renderer coreRenderer;
    [ColorUsage(false, true)]
    [SerializeField] private Color glowColor = new Color(0.45f, 1.6f, 2.2f, 1f);
    [SerializeField] private Light glowLight;
    [Tooltip("Pulses per second.")]
    [SerializeField] private float pulseRate = 0.8f;
    [Range(0f, 0.5f)]
    [SerializeField] private float pulseScale = 0.08f;
    [Range(0f, 1f)]
    [SerializeField] private float pulseGlow = 0.3f;
    [Tooltip("How high it bobs, in metres.")]
    [SerializeField] private float bobHeight = 0.06f;
    [Tooltip("Core size while it's inside an object.")]
    [Range(0.1f, 1f)]
    [SerializeField] private float possessedScale = 0.55f;

    [Header("Particles")]
    [SerializeField] private ParticleSystem aura;
    [SerializeField] private ParticleSystem halo;
    [SerializeField] private TrailRenderer trail;
    [SerializeField] private ParticleSystem possessBurst;
    [SerializeField] private ParticleSystem releaseBurst;
    [Tooltip("Sparkle that sits on the possessed object.")]
    [SerializeField] private ParticleSystem objectAura;
    [Tooltip("Quick line from the Spirit to the object when it possesses.")]
    [SerializeField] private LineRenderer tether;
    [Min(0.05f)]
    [SerializeField] private float tetherTime = 0.45f;

    [Header("Audio")]
    [SerializeField] private AudioSource sfxSource;
    [SerializeField] private AudioClip possessClip;
    [SerializeField] private AudioClip releaseClip;

    private MaterialPropertyBlock block;
    private Vector3 coreRestScale, coreRestPos;
    private float baseLightIntensity;
    private float possessWeight;
    private float tetherTimer;
    private Transform possessedTarget;
    private bool subscribed;

    private void Awake()
    {
        if (possession == null)
            possession = GetComponentInParent<PossessionController>();
        if (core != null)
        {
            coreRestScale = core.localScale;
            coreRestPos = core.localPosition;
        }
        if (glowLight != null)
            baseLightIntensity = glowLight.intensity;
        if (tether != null)
            tether.enabled = false;
        if (objectAura != null)
            objectAura.transform.SetParent(null, true); // so it can follow the possessed object
    }

    private void OnEnable()
    {
        if (possession != null && !subscribed)
        {
            if (possession.onPossessed == null) possession.onPossessed = new UnityEngine.Events.UnityEvent();
            if (possession.onReleased == null) possession.onReleased = new UnityEngine.Events.UnityEvent();
            possession.onPossessed.AddListener(PlayPossess);
            possession.onReleased.AddListener(PlayRelease);
            subscribed = true;
        }
        SetHidden(true);
    }

    private void OnDisable()
    {
        if (possession != null && subscribed)
        {
            possession.onPossessed.RemoveListener(PlayPossess);
            possession.onReleased.RemoveListener(PlayRelease);
            subscribed = false;
        }
        SetHidden(false);
        if (objectAura != null)
            objectAura.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
    }

    private void OnDestroy()
    {
        if (objectAura != null)
            Destroy(objectAura.gameObject);
    }

    private void SetHidden(bool hidden)
    {
        if (hideRenderers == null) return;
        foreach (var r in hideRenderers)
            if (r != null) r.enabled = !hidden;
    }

    private void LateUpdate()
    {
        float target = possessedTarget != null ? 1f : 0f;
        possessWeight = Mathf.MoveTowards(possessWeight, target, Time.deltaTime * 4f);

        float wave = Mathf.Sin(Time.time * pulseRate * Mathf.PI * 2f);
        float pulse = 1f + wave * pulseScale;
        float glow = 1f + wave * pulseGlow;
        float sizeMul = Mathf.Lerp(1f, possessedScale, possessWeight);

        if (core != null)
        {
            core.localScale = coreRestScale * pulse * sizeMul;
            core.localPosition = coreRestPos + Vector3.up * Mathf.Sin(Time.time * 1.7f) * bobHeight;
        }
        if (coreRenderer != null)
        {
            if (block == null) block = new MaterialPropertyBlock();
            coreRenderer.GetPropertyBlock(block);
            Color e = glowColor * glow * Mathf.Lerp(1f, 0.6f, possessWeight);
            block.SetColor(EmissionId, e);
            coreRenderer.SetPropertyBlock(block);
        }
        if (glowLight != null)
            glowLight.intensity = baseLightIntensity * glow * Mathf.Lerp(1f, 0.5f, possessWeight);

        if (objectAura != null && possessedTarget != null)
            objectAura.transform.position = possessedTarget.position;

        if (tether != null && tetherTimer > 0f)
        {
            tetherTimer -= Time.deltaTime;
            float a = Mathf.Clamp01(tetherTimer / tetherTime);
            Vector3 from = core != null ? core.position : transform.position;
            Vector3 to = possessedTarget != null ? possessedTarget.position : from;
            tether.SetPosition(0, from);
            tether.SetPosition(1, Vector3.Lerp(from, to, Mathf.SmoothStep(0f, 1f, (1f - a) * 3f)));
            tether.widthMultiplier = 0.12f * a;
            tether.enabled = tetherTimer > 0f;
        }
    }

    /// <summary>Possess effect. Hooked to onPossessed.</summary>
    public void PlayPossess()
    {
        possessedTarget = possession != null && possession.CurrentObject != null
            ? possession.CurrentObject.transform
            : null;

        if (possessBurst != null) possessBurst.Play(true);
        if (sfxSource != null && possessClip != null) sfxSource.PlayOneShot(possessClip);

        if (possessedTarget != null)
        {
            if (tether != null)
            {
                tetherTimer = tetherTime;
                tether.positionCount = 2;
                tether.enabled = true;
            }
            if (objectAura != null)
            {
                objectAura.transform.position = possessedTarget.position;
                var shape = objectAura.shape;
                shape.radius = EstimateRadius(possessedTarget);
                objectAura.Play(true);
            }
        }
        if (aura != null)
        {
            var em = aura.emission;
            em.rateOverTimeMultiplier = 0.35f;
        }
        if (trail != null) trail.emitting = false;
    }

    /// <summary>Release effect. Hooked to onReleased.</summary>
    public void PlayRelease()
    {
        if (releaseBurst != null) releaseBurst.Play(true);
        if (sfxSource != null && releaseClip != null) sfxSource.PlayOneShot(releaseClip);
        if (objectAura != null) objectAura.Stop(true, ParticleSystemStopBehavior.StopEmitting);
        possessedTarget = null;
        tetherTimer = 0f;
        if (tether != null) tether.enabled = false;
        if (aura != null)
        {
            var em = aura.emission;
            em.rateOverTimeMultiplier = 1f;
        }
        if (trail != null)
        {
            trail.Clear();
            trail.emitting = true;
        }
    }

    private static float EstimateRadius(Transform target)
    {
        var renderers = target.GetComponentsInChildren<Renderer>();
        if (renderers.Length == 0) return 0.25f;
        Bounds b = renderers[0].bounds;
        foreach (var r in renderers)
            if (!(r is ParticleSystemRenderer)) b.Encapsulate(r.bounds);
        return Mathf.Clamp(b.extents.magnitude * 0.6f, 0.12f, 0.8f);
    }
}
