using UnityEngine;
using UnityEngine.Events;

/// <summary>
/// Bedroom door that swings open when the Spirit gets close, or when <see cref="Open"/> is called.
/// I used a distance check instead of a trigger so it works even if the Spirit has no collider.
/// </summary>
public class BedroomDoor : MonoBehaviour
{
    [Tooltip("Hinge of the door leaf. Rotates on its local Y axis.")]
    [SerializeField] private Transform hinge;
    [SerializeField] private float openAngle = -100f;
    [Min(0.05f)]
    [SerializeField] private float openTime = 1.1f;

    [Header("Auto Open")]
    [Tooltip("The door opens when this gets in range. Uses the PossessionController's object if empty.")]
    [SerializeField] private Transform player;
    [SerializeField] private bool openOnApproach = true;
    [Min(0f)]
    [SerializeField] private float approachDistance = 1.8f;

    [Header("Audio")]
    [SerializeField] private AudioSource sfxSource;
    [SerializeField] private AudioClip openClip;

    public UnityEvent onOpened = new UnityEvent();

    private Quaternion closedRotation;
    private float t;
    private bool searchedPlayer;

    /// <summary>True once the door has been opened.</summary>
    public bool IsOpen { get; private set; }

    private void Awake()
    {
        if (hinge == null) hinge = transform;
        closedRotation = hinge.localRotation;
    }

    private void Update()
    {
        if (!IsOpen && openOnApproach)
        {
            if (player == null && !searchedPlayer)
            {
                searchedPlayer = true;
                var possession = FindAnyObjectByType<PossessionController>();
                if (possession != null) player = possession.transform;
            }
            if (player != null)
            {
                Vector3 d = player.position - hinge.position;
                d.y = 0f;
                if (d.magnitude <= approachDistance)
                    Open();
            }
        }

        float target = IsOpen ? 1f : 0f;
        if (t != target)
        {
            t = Mathf.MoveTowards(t, target, Time.deltaTime / openTime);
            float eased = Mathf.SmoothStep(0f, 1f, t);
            hinge.localRotation = closedRotation * Quaternion.Euler(0f, openAngle * eased, 0f);
        }
    }

    /// <summary>Opens the door. Does nothing if it's already open.</summary>
    public void Open()
    {
        if (IsOpen) return;
        IsOpen = true;
        if (sfxSource != null && openClip != null)
            sfxSource.PlayOneShot(openClip);
        onOpened.Invoke();
    }

    /// <summary>Snaps the door shut so the room can be replayed.</summary>
    public void ResetDoor()
    {
        IsOpen = false;
        t = 0f;
        if (hinge != null) hinge.localRotation = closedRotation;
    }
}
