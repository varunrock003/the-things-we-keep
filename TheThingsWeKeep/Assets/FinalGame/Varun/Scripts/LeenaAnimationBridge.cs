
using UnityEngine;

[RequireComponent(typeof(Animator))]
public class LeenaAnimationBridge : MonoBehaviour
{
    private Animator animator;
    private LeenaReactionController reaction;

    private void Awake()
    {
        animator = GetComponent<Animator>();
        reaction = GetComponentInParent<LeenaReactionController>();

        animator.applyRootMotion = false;
    }

    private void Update()
    {
        if (reaction == null)
            return;

        bool isWalking =
            reaction.CurrentState ==
            LeenaReactionController.LeenaState.FoundRecipe;

        animator.SetBool("IsWalking", isWalking);
    }
}

