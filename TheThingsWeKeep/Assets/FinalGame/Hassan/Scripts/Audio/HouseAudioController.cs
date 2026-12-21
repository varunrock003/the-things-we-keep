using UnityEngine;

/// <summary>
/// Background music and room ambience for the house, lives on PF_HouseAudio.
/// Both loop quietly and fade in on start. Call <see cref="Duck"/> to drop the
/// music for a bit, like while the music box melody plays.
/// </summary>
public class HouseAudioController : MonoBehaviour
{
    /// <summary>The first enabled controller in the scene, or null.</summary>
    public static HouseAudioController Instance { get; private set; }

    [Header("Sources")]
    [SerializeField] private AudioSource musicSource;
    [SerializeField] private AudioSource ambienceSource;

    [Header("Clips")]
    [SerializeField] private AudioClip musicClip;
    [SerializeField] private AudioClip ambienceClip;

    [Header("Levels")]
    [Tooltip("Kept low so interaction sounds stay clear.")]
    [Range(0f, 1f)]
    [SerializeField] private float musicVolume = 0.22f;
    [Range(0f, 1f)]
    [SerializeField] private float ambienceVolume = 0.16f;
    [Min(0f)]
    [SerializeField] private float fadeInTime = 3f;
    [Tooltip("How fast the music ducks and comes back, in volume per second.")]
    [Min(0.1f)]
    [SerializeField] private float duckSpeed = 1.5f;
    [SerializeField] private bool playOnStart = true;

    private float fade;
    private float duck = 1f;
    private float duckTarget = 1f;
    private float duckTimer;

    /// <summary>Music volume before the fade and duck are applied.</summary>
    public float MusicVolume { get => musicVolume; set => musicVolume = Mathf.Clamp01(value); }
    /// <summary>Ambience volume before the fade is applied.</summary>
    public float AmbienceVolume { get => ambienceVolume; set => ambienceVolume = Mathf.Clamp01(value); }

    private void OnEnable()
    {
        if (Instance == null) Instance = this;
    }

    private void OnDisable()
    {
        if (Instance == this) Instance = null;
    }

    private void Start()
    {
        if (playOnStart) Play();
    }

    /// <summary>Starts both loops and fades them in.</summary>
    public void Play()
    {
        fade = 0f;
        StartLoop(musicSource, musicClip);
        StartLoop(ambienceSource, ambienceClip);
        Apply();
    }

    /// <summary>Stops both loops.</summary>
    public void Stop()
    {
        if (musicSource != null) musicSource.Stop();
        if (ambienceSource != null) ambienceSource.Stop();
    }

    /// <summary>Switches to another music loop.</summary>
    public void PlayMusic(AudioClip clip)
    {
        musicClip = clip;
        StartLoop(musicSource, musicClip);
    }

    /// <summary>
    /// Drops the music to <paramref name="fraction"/> of its volume for <paramref name="seconds"/>.
    /// Duck(1, 0) brings it straight back.
    /// </summary>
    public void Duck(float fraction, float seconds)
    {
        duckTarget = Mathf.Clamp01(fraction);
        duckTimer = seconds;
        if (seconds <= 0f) duckTarget = 1f;
    }

    private void Update()
    {
        if (fadeInTime > 0f) fade = Mathf.MoveTowards(fade, 1f, Time.unscaledDeltaTime / fadeInTime);
        else fade = 1f;

        if (duckTimer > 0f)
        {
            duckTimer -= Time.unscaledDeltaTime;
            if (duckTimer <= 0f) duckTarget = 1f;
        }
        duck = Mathf.MoveTowards(duck, duckTarget, Time.unscaledDeltaTime * duckSpeed);
        Apply();
    }

    private void Apply()
    {
        if (musicSource != null) musicSource.volume = musicVolume * fade * duck;
        if (ambienceSource != null) ambienceSource.volume = ambienceVolume * fade;
    }

    private static void StartLoop(AudioSource source, AudioClip clip)
    {
        if (source == null || clip == null) return;
        source.clip = clip;
        source.loop = true;
        source.spatialBlend = 0f;
        source.Play();
    }
}
