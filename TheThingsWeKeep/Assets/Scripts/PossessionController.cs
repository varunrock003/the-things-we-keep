using UnityEngine;
using UnityEngine.Events;

/// <summary>Possesses nearby objects and invokes their existing UnityEvent verbs.</summary>
[RequireComponent(typeof(SpiritMovement))]
public class PossessionController : MonoBehaviour
{
    [Min(0f)] public float possessionRange = 2f;
    public PossessableObject[] objectsInRoom;
    public UnityEvent onPossessed = new UnityEvent();
    public UnityEvent onReleased = new UnityEvent();
    [Header("Final house (optional)")]
    public HouseGameManager gameManager;
    public Transform houseRoot;
    public LayerMask wallMask;
    public bool showLegacyPrompt = true;
    private PossessableObject currentObject;
    private SpiritMovement movement;
    public PossessableObject CurrentObject => currentObject;
    public bool InputAllowed => gameManager == null || gameManager.CanAcceptGameplayInput;

    private void Awake() { movement = GetComponent<SpiritMovement>(); }
    private void Start() { if (houseRoot != null) RefreshObjects(); }
    private void Update()
    {
        if (currentObject != null && !currentObject.isActiveAndEnabled) ReleaseObject();
        if (!InputAllowed) return;
        if (Input.GetKeyDown(KeyCode.E))
        {
            if (currentObject != null) ReleaseObject();
            else TryPossess();
        }
        if (Input.GetKeyDown(KeyCode.Space) && currentObject != null && InputAllowed)
            currentObject.UseVerb();
    }

    /// <summary>Rebuilds the registry after room placement.</summary>
    public void RefreshObjects()
    {
        if (houseRoot != null) objectsInRoom = houseRoot.GetComponentsInChildren<PossessableObject>(true);
    }

    /// <summary>Finds the nearest eligible object with a clear path through walls.</summary>
    public PossessableObject FindNearbyObject()
    {
        if (objectsInRoom == null) return null;
        PossessableObject nearest = null;
        float best = possessionRange;
        foreach (var obj in objectsInRoom)
        {
            if (obj == null || !obj.isActiveAndEnabled) continue;
            Vector3 delta = obj.transform.position - transform.position;
            delta.y = 0f;
            float distance = delta.magnitude;
            if (distance > best) continue;
            if (wallMask.value != 0 && Physics.Linecast(transform.position, obj.transform.position, wallMask, QueryTriggerInteraction.Ignore)) continue;
            nearest = obj;
            best = distance;
        }
        return nearest;
    }

    public void TryPossess()
    {
        if (!InputAllowed || currentObject != null) return;
        currentObject = FindNearbyObject();
        if (currentObject == null) return;
        currentObject.Possess();
        movement.SetMovementEnabled(false);
        onPossessed.Invoke();
    }

    public void ReleaseObject()
    {
        if (currentObject != null)
        {
            currentObject.Release();
            currentObject = null;
            onReleased.Invoke();
        }
        movement.SetMovementEnabled(true);
    }

    public void ResetPossession()
    {
        ReleaseObject();
        movement.ResetMovement();
    }

    private void OnGUI()
    {
        if (!showLegacyPrompt || !InputAllowed) return;
        string message = currentObject == null ? "WASD: Move | E: Possess nearby object" :
            currentObject.objectName + " | Space: " + currentObject.verbName + " | E: Release";
        GUI.Label(new Rect(20, 20, 750, 35), message);
    }
}
