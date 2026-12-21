using UnityEngine;

/// <summary>Moves the Spirit using legacy bounds or a collision-aware house controller.</summary>
public class SpiritMovement : MonoBehaviour
{
    [Min(0f)] public float moveSpeed = 3f;
    public float minX = -4f, maxX = 4f, minZ = -4f, maxZ = 4f;
    [Header("Final house (optional)")]
    public CharacterController houseController;
    public HouseGameManager gameManager;
    private bool canMove = true;
    private Vector3 startingPosition;

    private void Awake() { startingPosition = transform.position; }

    private void Update()
    {
        if (!canMove || (gameManager != null && !gameManager.CanAcceptGameplayInput)) return;
        float x = 0f, z = 0f;
        if (Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.LeftArrow)) x--;
        if (Input.GetKey(KeyCode.D) || Input.GetKey(KeyCode.RightArrow)) x++;
        if (Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.UpArrow)) z++;
        if (Input.GetKey(KeyCode.S) || Input.GetKey(KeyCode.DownArrow)) z--;
        Vector3 next = transform.position + new Vector3(x, 0f, z).normalized * moveSpeed * Time.deltaTime;
        next.x = Mathf.Clamp(next.x, minX, maxX);
        next.z = Mathf.Clamp(next.z, minZ, maxZ);
        if (houseController != null && houseController.enabled)
            houseController.Move(next - transform.position);
        else transform.position = next;
    }

    /// <summary>Controls movement independently of the menu input gate.</summary>
    public void SetMovementEnabled(bool enabled) { canMove = enabled; }

    /// <summary>Returns to the initial spawn without colliding during teleportation.</summary>
    public void ResetMovement()
    {
        bool wasEnabled = houseController != null && houseController.enabled;
        if (wasEnabled) houseController.enabled = false;
        transform.position = startingPosition;
        if (wasEnabled) houseController.enabled = true;
        canMove = true;
    }
}
