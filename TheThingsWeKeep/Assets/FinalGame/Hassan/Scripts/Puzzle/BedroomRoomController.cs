using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Sits on the root of PF_BedroomRoom. It gives the Spirit this room's possessable objects
/// and resets the whole room for a replay.
/// </summary>
/// <remarks>
/// In the house, call <see cref="ResetRoom"/> from the game manager's reset and connect
/// the puzzle's <c>OnPuzzleCompleted</c> to the progression (memory ID "melody").
/// </remarks>
public class BedroomRoomController : MonoBehaviour
{
    [Header("Room Parts")]
    [SerializeField] private MusicBoxPuzzle puzzle;
    [SerializeField] private BedroomObjectives objectives;
    [SerializeField] private BedroomVerbBase[] verbs;
    [SerializeField] private LampRevealVerb lamp;
    [SerializeField] private SymbolClue[] clues;
    [SerializeField] private BedroomDoor door;

    [Header("Spirit")]
    [Tooltip("Adds this room's objects to the PossessionController's list on Start.")]
    [SerializeField] private bool registerWithPossession = true;
    [Tooltip("Found automatically if empty.")]
    [SerializeField] private PossessionController possession;

    [Header("Testing")]
    [Tooltip("F9 resets the room in Play Mode. Turn this off for the final build.")]
    [SerializeField] private bool debugResetKey = true;

    /// <summary>The music box puzzle.</summary>
    public MusicBoxPuzzle Puzzle => puzzle;
    /// <summary>The room's objective tracker.</summary>
    public BedroomObjectives Objectives => objectives;

    private void Awake()
    {
        // The Spirit can get in without passing close to the door, so open it on entry too.
        if (objectives != null && door != null)
            objectives.onEnteredRoom.AddListener(door.Open);
    }

    private void OnDestroy()
    {
        if (objectives != null && door != null)
            objectives.onEnteredRoom.RemoveListener(door.Open);
    }

    private void Start()
    {
        if (!registerWithPossession)
            return;
        if (possession == null)
            possession = FindAnyObjectByType<PossessionController>();
        if (possession != null)
            RegisterObjects(possession);
    }

    private void Update()
    {
        if (debugResetKey && Input.GetKeyDown(KeyCode.F9))
            ResetRoom();
    }

    /// <summary>Adds every PossessableObject in this room to <paramref name="controller"/>'s list.</summary>
    public void RegisterObjects(PossessionController controller)
    {
        var list = new List<PossessableObject>();
        if (controller.objectsInRoom != null)
            list.AddRange(controller.objectsInRoom);
        foreach (var obj in GetComponentsInChildren<PossessableObject>(true))
            if (!list.Contains(obj))
                list.Add(obj);
        controller.objectsInRoom = list.ToArray();
    }

    /// <summary>Resets the puzzle, symbols, objects, door and objectives so the room can be played again.</summary>
    [ContextMenu("Reset Room")]
    public void ResetRoom()
    {
        if (possession != null && possession.CurrentObject != null &&
            possession.CurrentObject.transform.IsChildOf(transform))
            possession.ReleaseObject();

        if (verbs != null)
            foreach (var verb in verbs)
                if (verb != null) verb.ResetState();
        if (puzzle != null) puzzle.ResetPuzzle();
        if (lamp != null) lamp.ResetReveal();
        if (clues != null)
            foreach (var clue in clues)
                if (clue != null) clue.HideClue();
        if (door != null) door.ResetDoor();
        if (objectives != null) objectives.ResetObjectives();
        Debug.Log("Bedroom reset.");
    }
}
