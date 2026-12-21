using System.Collections;
using UnityEngine;
using UnityEngine.Events;

/// <summary>
/// The memory recovered effect on PF_MemoryRecoveryFX: a golden flash, a ring, sparks,
/// floating motes, a warm light and a chime. It all fades out on its own.
/// </summary>
/// <remarks>
/// Any room can use it. Drop the prefab in and call <see cref="Play"/>, <see cref="PlayAt(Transform)"/>
/// or <see cref="PlayForMemory(string)"/> from a UnityEvent like <c>MusicBoxPuzzle.OnPuzzleCompleted</c>.
/// </remarks>
public class MemoryRecoveryFX : MonoBehaviour
{
    [Header("Parts")]
    [SerializeField] private ParticleSystem flash;
    [SerializeField] private ParticleSystem ring;
    [SerializeField] private ParticleSystem sparks;
    [SerializeField] private ParticleSystem motes;
    [SerializeField] private Light glowLight;
    [SerializeField] private AudioSource audioSource;
    [SerializeField] private AudioClip recoveredClip;

    [Header("Timing")]
    [Tooltip("How long the floating motes keep spawning.")]
    [Min(0.1f)]
    [SerializeField] private float moteDuration = 2.6f;
    [Tooltip("Brightest the light gets.")]
    [Min(0f)]
    [SerializeField] private float lightPeak = 6f;
    [Tooltip("Light brightness over the effect, multiplied by Light Peak.")]
    [SerializeField] private AnimationCurve lightCurve = new AnimationCurve(
        new Keyframe(0f, 0f), new Keyframe(0.08f, 1f), new Keyframe(0.35f, 0.55f), new Keyframe(1f, 0f));
    [Min(0.1f)]
    [SerializeField] private float lightDuration = 3f;
    [Tooltip("Offset from the target when using PlayAt.")]
    [SerializeField] private Vector3 offset = new Vector3(0f, 0.35f, 0f);
    [Tooltip("Play once as soon as the object is enabled.")]
    [SerializeField] private bool playOnEnable;

    [Header("Events")]
    [Tooltip("Fires once everything has faded out.")]
    public UnityEvent onFinished = new UnityEvent();

    private Coroutine routine;

    /// <summary>True while the effect is running.</summary>
    public bool IsPlaying => routine != null;

    private void Awake()
    {
        if (glowLight != null)
        {
            glowLight.intensity = 0f;
            glowLight.enabled = false;
        }
    }

    private void OnEnable()
    {
        if (playOnEnable) Play();
    }

    /// <summary>Plays the effect where it is.</summary>
    public void Play()
    {
        if (routine != null) StopCoroutine(routine);
        routine = StartCoroutine(Run());
    }

    /// <summary>Moves to <paramref name="target"/> plus the offset and plays.</summary>
    public void PlayAt(Transform target)
    {
        if (target != null)
            transform.position = target.position + offset;
        Play();
    }

    /// <summary>Moves to a world position and plays.</summary>
    public void PlayAtPosition(Vector3 position)
    {
        transform.position = position;
        Play();
    }

    /// <summary>For memory events that pass a string. The ID only gets logged.</summary>
    public void PlayForMemory(string memoryId)
    {
        Debug.Log("Memory recovery effect: " + memoryId);
        Play();
    }

    /// <summary>Stops emitting and fades out early.</summary>
    public void Stop()
    {
        if (routine != null) StopCoroutine(routine);
        routine = null;
        foreach (var ps in new[] { flash, ring, sparks, motes })
            if (ps != null) ps.Stop(true, ParticleSystemStopBehavior.StopEmitting);
        if (glowLight != null) { glowLight.intensity = 0f; glowLight.enabled = false; }
    }

    private IEnumerator Run()
    {
        foreach (var ps in new[] { flash, ring, sparks, motes })
            if (ps != null) ps.Play(true);
        if (audioSource != null && recoveredClip != null)
            audioSource.PlayOneShot(recoveredClip);

        float t = 0f;
        if (glowLight != null) glowLight.enabled = true;
        bool motesStopped = false;
        float total = Mathf.Max(lightDuration, moteDuration);
        while (t < total)
        {
            t += Time.deltaTime;
            if (glowLight != null)
                glowLight.intensity = lightPeak * lightCurve.Evaluate(Mathf.Clamp01(t / lightDuration));
            if (!motesStopped && t >= moteDuration && motes != null)
            {
                motes.Stop(true, ParticleSystemStopBehavior.StopEmitting);
                motesStopped = true;
            }
            yield return null;
        }
        if (glowLight != null) { glowLight.intensity = 0f; glowLight.enabled = false; }

        // Wait for the last particles to die before calling it finished.
        while (AnyAlive())
            yield return null;

        routine = null;
        onFinished.Invoke();
    }

    private bool AnyAlive()
    {
        foreach (var ps in new[] { flash, ring, sparks, motes })
            if (ps != null && ps.IsAlive(true)) return true;
        return false;
    }
}
