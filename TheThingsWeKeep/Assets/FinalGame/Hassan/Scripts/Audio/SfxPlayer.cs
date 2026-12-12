using UnityEngine;

/// <summary>
/// Shared one-shot sounds for the house, lives on PF_HouseAudio.
/// Every method can be hooked up to a UnityEvent in the Inspector, so other rooms
/// can reuse these sounds without writing any code.
/// </summary>
[RequireComponent(typeof(AudioSource))]
public class SfxPlayer : MonoBehaviour
{
    [SerializeField] private AudioClip possessClip;
    [SerializeField] private AudioClip releaseClip;
    [SerializeField] private AudioClip interactClip;
    [SerializeField] private AudioClip incorrectClip;
    [SerializeField] private AudioClip successClip;
    [SerializeField] private AudioClip memoryClip;
    [SerializeField] private AudioClip doorClip;
    [Tooltip("Small random pitch change so repeated sounds don't sound robotic.")]
    [Range(0f, 0.2f)]
    [SerializeField] private float pitchVariation = 0.04f;

    private AudioSource source;

    private void Awake()
    {
        source = GetComponent<AudioSource>();
        source.playOnAwake = false;
    }

    /// <summary>Plays any clip once.</summary>
    public void Play(AudioClip clip)
    {
        if (clip == null) return;
        if (source == null) source = GetComponent<AudioSource>();
        source.pitch = 1f + Random.Range(-pitchVariation, pitchVariation);
        source.PlayOneShot(clip);
    }

    public void PlayPossess() { Play(possessClip); }
    public void PlayRelease() { Play(releaseClip); }
    public void PlayInteract() { Play(interactClip); }
    public void PlayIncorrect() { Play(incorrectClip); }
    public void PlaySuccess() { Play(successClip); }
    public void PlayMemoryRecovered() { Play(memoryClip); }
    public void PlayDoor() { Play(doorClip); }
}
