using UnityEngine;

public class JumpPad : InteractableObject
{
    [Header("Jump Pad Settings")]
    [SerializeField] private float jumpHeight = 15f;

    private void OnTriggerEnter(Collider other)
    {
        PlayerController player = other.GetComponent<PlayerController>();
        if (player != null && isAvailable)
        {
            TriggerInteraction(player);
        }
    }

    protected override void ExecuteInteraction(PlayerController player)
    {
        player.ApplyJumpPadBoost(jumpHeight);
    }

    private void OnDrawGizmos()
    {
        Gizmos.color = Color.magenta;
        Gizmos.DrawWireSphere(transform.position, 0.5f);

        Gizmos.color = new Color(1f, 0f, 1f, 0.5f);
        Vector3 start = transform.position + Vector3.up * 0.2f;
        Vector3 end = transform.position + Vector3.up * 1f;
        Gizmos.DrawLine(start, end);
    }
}