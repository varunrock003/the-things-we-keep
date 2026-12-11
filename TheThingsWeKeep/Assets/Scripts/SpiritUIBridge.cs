using UnityEngine;

/// <summary>Uses the same object selection rules as the possession controller.</summary>
public class SpiritUIBridge : MonoBehaviour
{
    public PossessionController possession;
    public InteractionUIController ui;
    private PossessableObject lastObject, lastNearby;
    private bool wasBlocked;
    private void Update()
    {
        if (possession == null || ui == null) return;
        if (!possession.InputAllowed)
        {
            if (!wasBlocked) ui.HidePrompt();
            wasBlocked = true;
            lastObject = lastNearby = null;
            return;
        }
        bool refresh = wasBlocked;
        wasBlocked = false;
        PossessableObject current = possession.CurrentObject;
        if (current != null)
        {
            if (refresh || lastObject != current) ui.ShowPossessedPrompt(current.objectName, current.verbName);
            lastObject = current;
            lastNearby = null;
            return;
        }
        PossessableObject nearby = possession.FindNearbyObject();
        if (refresh || lastObject != null || lastNearby != nearby)
        {
            if (nearby != null) ui.ShowNearbyPrompt(nearby.objectName);
            else ui.HidePrompt();
        }
        lastObject = null;
        lastNearby = nearby;
    }
}
