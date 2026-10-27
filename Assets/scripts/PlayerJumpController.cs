using UnityEngine;

public class PlayerJumpController : MonoBehaviour
{
    [Header("Jump Settings")]
    [SerializeField] private float jumpForce = 8f;
    [SerializeField] private KeyCode jumpKey = KeyCode.Space;

    private CharacterController controller;
    private PlayerLocomotion locomotion;

    private void Start()
    {
        controller = GetComponent<CharacterController>();
        locomotion = GetComponent<PlayerLocomotion>();
    }

    public void TickJump()
    {
        if (controller.isGrounded && Input.GetKeyDown(jumpKey))
        {
            TriggerJump();
        }
    }

    public void TriggerJump()
    {
        locomotion?.AddExternalVelocity(new Vector3(0f, jumpForce, 0f));
    }
}