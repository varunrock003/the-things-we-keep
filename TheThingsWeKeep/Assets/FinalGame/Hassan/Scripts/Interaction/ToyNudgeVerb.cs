using UnityEngine;
using UnityEngine.Events;

/// <summary>
/// Nudge verb for Leena's wooden elephant. The first Space makes it rock and shuffle aside,
/// which uncovers the sun under it. Pressing again just rocks it in place.
/// </summary>
public class ToyNudgeVerb : BedroomVerbBase
{
    [Header("Toy")]
    [Tooltip("What moves and rocks. Uses this object if empty.")]
    [SerializeField] private Transform toyVisual;
    [Tooltip("How far it shuffles on the first nudge, in its parent's local space.")]
    [SerializeField] private Vector3 moveOffset = new Vector3(0.6f, 0f, 0f);
    [Tooltip("How long the shuffle takes.")]
    [Min(0.05f)]
    [SerializeField] private float moveTime = 0.9f;
    [Tooltip("Rocking angle in degrees.")]
    [SerializeField] private float rockAngle = 12f;
    [Tooltip("Rocking speed.")]
    [SerializeField] private float rockSpeed = 16f;

    [Header("Clue")]
    [SerializeField] private SymbolClue clue;

    [Header("Toy Events")]
    public UnityEvent onMoved = new UnityEvent();

    private Vector3 startPosition;
    private Quaternion startRotation;
    private float moveTimer = -1f;
    private float rockTimer;

    /// <summary>True once the toy has been moved aside.</summary>
    public bool HasMoved { get; private set; }

    protected override void Awake()
    {
        base.Awake();
        if (toyVisual == null)
            toyVisual = transform;
        startPosition = toyVisual.localPosition;
        startRotation = toyVisual.localRotation;
    }

    protected override void Update()
    {
        base.Update();

        if (moveTimer >= 0f)
        {
            moveTimer += Time.deltaTime;
            float t = Mathf.Clamp01(moveTimer / moveTime);
            // Little hops on the way so it looks like it's waddling over.
            float eased = Mathf.SmoothStep(0f, 1f, t);
            float hop = Mathf.Abs(Mathf.Sin(t * Mathf.PI * 4f)) * 0.03f * (1f - t);
            toyVisual.localPosition = startPosition + moveOffset * eased + Vector3.up * hop;
            if (t >= 1f)
            {
                moveTimer = -1f;
                if (clue != null)
                    clue.Discover();
            }
        }

        float rock = 0f;
        if (rockTimer > 0f)
        {
            rockTimer -= Time.deltaTime;
            rock = Mathf.Sin(rockTimer * rockSpeed) * rockAngle * Mathf.Clamp01(rockTimer);
        }
        toyVisual.localRotation = startRotation * Quaternion.Euler(rock, 0f, rock * 0.5f);
    }

    protected override void OnVerb()
    {
        rockTimer = 1f;
        if (HasMoved)
            return;
        HasMoved = true;
        moveTimer = 0f;
        onMoved.Invoke();
    }

    /// <summary>Puts the toy back over the sun and hides it.</summary>
    public override void ResetState()
    {
        HasMoved = false;
        moveTimer = -1f;
        rockTimer = 0f;
        if (toyVisual != null)
        {
            toyVisual.localPosition = startPosition;
            toyVisual.localRotation = startRotation;
        }
        if (clue != null)
            clue.HideClue();
        RearmPossessMessage();
    }
}
