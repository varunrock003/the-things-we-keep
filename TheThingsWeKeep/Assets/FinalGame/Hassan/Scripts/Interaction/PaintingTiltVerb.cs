using UnityEngine;
using UnityEngine.Events;

/// <summary>
/// Tilt verb for the painting. The first Space swings it on its nail and uncovers the star
/// drawn on the wall behind it. Pressing again just gives it a little wobble.
/// </summary>
public class PaintingTiltVerb : BedroomVerbBase
{
    [Header("Painting")]
    [Tooltip("What swings. Put its pivot at the nail.")]
    [SerializeField] private Transform swingPivot;
    [Tooltip("Local axis it swings around, usually pointing out of the wall.")]
    [SerializeField] private Vector3 swingAxis = Vector3.forward;
    [Tooltip("Angle it settles at once tilted, in degrees.")]
    [SerializeField] private float tiltAngle = 32f;
    [Tooltip("How springy the swing is.")]
    [Min(1f)]
    [SerializeField] private float stiffness = 40f;
    [Tooltip("Higher settles faster.")]
    [Min(0f)]
    [SerializeField] private float damping = 4.5f;
    [Tooltip("Kick from pressing again, in degrees per second.")]
    [SerializeField] private float nudgeKick = 90f;

    [Header("Clue")]
    [SerializeField] private SymbolClue clue;
    [Tooltip("Wait this long after the first tilt before revealing the star.")]
    [Min(0f)]
    [SerializeField] private float clueDelay = 0.5f;

    [Header("Painting Events")]
    public UnityEvent onTilted = new UnityEvent();

    private Quaternion restRotation;
    private float angle;
    private float velocity;
    private float target;
    private float clueTimer = -1f;

    /// <summary>True once the painting has been tilted.</summary>
    public bool IsTilted { get; private set; }

    protected override void Awake()
    {
        base.Awake();
        if (swingPivot == null)
            swingPivot = transform;
        restRotation = swingPivot.localRotation;
    }

    protected override void Update()
    {
        base.Update();

        // Simple damped spring so the swing wobbles and settles.
        float accel = stiffness * (target - angle) - damping * velocity;
        velocity += accel * Time.deltaTime;
        angle += velocity * Time.deltaTime;
        swingPivot.localRotation = restRotation * Quaternion.AngleAxis(angle, swingAxis);

        if (clueTimer >= 0f)
        {
            clueTimer -= Time.deltaTime;
            if (clueTimer < 0f && clue != null)
                clue.Discover();
        }
    }

    protected override void OnVerb()
    {
        if (!IsTilted)
        {
            IsTilted = true;
            target = tiltAngle;
            velocity = Mathf.Sign(tiltAngle) * 120f;
            clueTimer = clueDelay;
            onTilted.Invoke();
        }
        else
        {
            velocity += nudgeKick * (Random.value < 0.5f ? -1f : 1f);
        }
    }

    /// <summary>Straightens the painting and hides the star.</summary>
    public override void ResetState()
    {
        IsTilted = false;
        target = 0f;
        angle = 0f;
        velocity = 0f;
        clueTimer = -1f;
        if (swingPivot != null)
            swingPivot.localRotation = restRotation;
        if (clue != null)
            clue.HideClue();
        RearmPossessMessage();
    }
}
