using UnityEngine;

/// <summary>Follows the Spirit with a fixed-angle orthographic camera.</summary>
public class HouseCameraFollow : MonoBehaviour
{
    public Transform target;
    public Vector3 offset = new Vector3(0f, 10f, -8f);
    [Min(0.01f)] public float smoothTime = 0.18f;
    private Vector3 velocity;
    private void Start() { SnapToTarget(); }
    private void LateUpdate()
    {
        if (target == null) return;
        transform.position = Vector3.SmoothDamp(transform.position, target.position + offset,
            ref velocity, smoothTime, Mathf.Infinity, Time.unscaledDeltaTime);
        transform.rotation = Quaternion.LookRotation(-offset, Vector3.up);
    }
    public void SnapToTarget()
    {
        if (target == null) return;
        velocity = Vector3.zero;
        transform.position = target.position + offset;
        transform.rotation = Quaternion.LookRotation(-offset, Vector3.up);
    }
}
