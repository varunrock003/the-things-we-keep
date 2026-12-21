using UnityEngine;

/// <summary>
/// Adds a steam hiss to the kettle without touching <see cref="KettleSteamVerb"/>.
/// It listens to the verb's start and stop events and fades a loop in and out.
/// Put it on the kettle next to the verb.
/// </summary>
[RequireComponent(typeof(AudioSource))]
public class KettleSteamAudio : MonoBehaviour
{
    [SerializeField] private KettleSteamVerb steamVerb;
    [SerializeField] private AudioClip steamLoop;
    [Range(0f, 1f)]
    [SerializeField] private float volume = 0.45f;
    [Min(0.01f)]
    [SerializeField] private float fadeIn = 0.25f;
    [Min(0.01f)]
    [SerializeField] private float fadeOut = 1.2f;

    private AudioSource source;
    private float level;
    private bool steaming;

    private void Awake()
    {
        source = GetComponent<AudioSource>();
        source.playOnAwake = false;
        source.loop = true;
        source.clip = steamLoop;
        source.volume = 0f;
        if (steamVerb == null) steamVerb = GetComponent<KettleSteamVerb>();
        if (steamVerb != null)
        {
            steamVerb.onSteamStarted.AddListener(HandleStart);
            steamVerb.onSteamStopped.AddListener(HandleStop);
        }
    }

    private void OnDestroy()
    {
        if (steamVerb != null)
        {
            steamVerb.onSteamStarted.RemoveListener(HandleStart);
            steamVerb.onSteamStopped.RemoveListener(HandleStop);
        }
    }

    private void HandleStart()
    {
        steaming = true;
        if (!source.isPlaying && source.clip != null) source.Play();
    }

    private void HandleStop() { steaming = false; }

    private void Update()
    {
        float target = steaming ? 1f : 0f;
        level = Mathf.MoveTowards(level, target, Time.deltaTime / (steaming ? fadeIn : fadeOut));
        source.volume = level * volume;
        if (!steaming && level <= 0f && source.isPlaying) source.Stop();
    }
}
