using UnityEngine;

public class GrapplePoint : InteractableObject
{
    protected override void ExecuteInteraction(PlayerController player)
    {
        player.GrantJump();
    }

    private void OnDrawGizmos()
    {
        Gizmos.color = Color.green;
        Gizmos.DrawWireSphere(transform.position, 0.5f);
    }
}