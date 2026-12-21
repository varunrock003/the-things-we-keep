
using UnityEngine;

[RequireComponent(typeof(Camera))]
public class HouseCameraFollow : MonoBehaviour
{
    [Header("Gameplay Camera")]
    public Transform target;
    public Vector3 offset = new Vector3(0f, 10f, -8f);

    [Min(0.01f)]
    public float smoothTime = 0.18f;

    [Header("Cinematic Opening")]
    public bool enableCinematic = true;

    public Vector3 overviewCenter =
        new Vector3(5f, 0f, -4.9f);

    public Vector3 overviewOffset =
        new Vector3(7f, 24f, -16f);

    public float overviewSize = 10.5f;
    public float holdDuration = 3f;
    public float transitionDuration = 5f;

    public KeyCode skipKey = KeyCode.K;

    private Camera gameCamera;
    private float gameplaySize;
    private Vector3 velocity;
    private float introTimer;

    public bool IsIntroPlaying { get; private set; }

    private void Awake()
    {
        gameCamera = GetComponent<Camera>();
        gameplaySize = gameCamera.orthographicSize;
    }

    private void Start()
    {
        if (!IsIntroPlaying)
            SnapToTarget();
    }

    public void BeginIntro()
    {
        if (!enableCinematic || target == null)
        {
            SnapToTarget();
            return;
        }

        introTimer = 0f;
        velocity = Vector3.zero;
        IsIntroPlaying = true;

        transform.position =
            overviewCenter + overviewOffset;

        transform.rotation = Quaternion.LookRotation(
            -overviewOffset, Vector3.up);

        gameCamera.orthographicSize = overviewSize;
    }

    private void LateUpdate()
    {
        if (target == null)
            return;

        if (IsIntroPlaying)
        {
            UpdateCinematic();
            return;
        }

        transform.position = Vector3.SmoothDamp(
            transform.position,
            target.position + offset,
            ref velocity,
            smoothTime,
            Mathf.Infinity,
            Time.unscaledDeltaTime
        );

        transform.rotation =
            Quaternion.LookRotation(-offset, Vector3.up);
    }

    private void UpdateCinematic()
    {
        if (Input.GetKeyDown(skipKey))
        {
            SnapToTarget();
            return;
        }

        introTimer += Time.unscaledDeltaTime;

        float t = Mathf.Clamp01(
            (introTimer - holdDuration) /
            Mathf.Max(0.01f, transitionDuration)
        );

        t = Mathf.SmoothStep(0f, 1f, t);

        Vector3 startPosition =
            overviewCenter + overviewOffset;

        Vector3 endPosition =
            target.position + offset;

        Quaternion startRotation =
            Quaternion.LookRotation(
                -overviewOffset, Vector3.up);

        Quaternion endRotation =
            Quaternion.LookRotation(
                -offset, Vector3.up);

        transform.position = Vector3.Lerp(
            startPosition, endPosition, t);

        transform.rotation = Quaternion.Slerp(
            startRotation, endRotation, t);

        gameCamera.orthographicSize = Mathf.Lerp(
            overviewSize, gameplaySize, t);

        if (introTimer >=
            holdDuration + transitionDuration)
        {
            SnapToTarget();
        }
    }

    public void SnapToTarget()
    {
        IsIntroPlaying = false;
        velocity = Vector3.zero;

        if (gameCamera != null)
            gameCamera.orthographicSize = gameplaySize;

        if (target == null)
            return;

        transform.position = target.position + offset;

        transform.rotation =
            Quaternion.LookRotation(-offset, Vector3.up);
    }

    private void OnGUI()
    {
        if (!IsIntroPlaying)
            return;

        GUIStyle style = new GUIStyle(GUI.skin.label);
        style.alignment = TextAnchor.MiddleCenter;
        style.fontSize = Mathf.Max(16, Screen.height / 60);
        style.normal.textColor = Color.white;

        GUI.Label(
            new Rect(0, 10, Screen.width, 40),
            "Press " + skipKey + " to skip opening",
            style
        );
    }
}
