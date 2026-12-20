using UnityEngine;

public class PreethamCameraFollow : MonoBehaviour
{
    public Transform spirit;
    public float followSpeed = 5f;

    private void LateUpdate()
    {
        if (spirit == null) return;

        Vector3 targetPosition = new Vector3(
            Mathf.Clamp(spirit.position.x, 0f, 10f),
            transform.position.y,
            transform.position.z
        );

        transform.position = Vector3.Lerp(
            transform.position,
            targetPosition,
            Time.deltaTime * followSpeed
        );
    }
}