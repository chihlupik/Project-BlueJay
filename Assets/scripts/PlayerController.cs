using UnityEngine;

[RequireComponent(typeof(CharacterController))]
[RequireComponent(typeof(PlayerLocomotion))]
public class PlayerController : MonoBehaviour
{
    private CharacterController characterController;
    private PlayerLocomotion locomotion;
    private PlayerJumpController jumpController;
    private PlayerCrouchSlideController crouchSlideController;
    private PlayerGrappleController grappleController;

    public CharacterController Controller => characterController;
    public PlayerLocomotion Locomotion => locomotion;

    private void Awake()
    {
        characterController = GetComponent<CharacterController>();
        locomotion = GetComponent<PlayerLocomotion>();
        jumpController = GetComponent<PlayerJumpController>();
        crouchSlideController = GetComponent<PlayerCrouchSlideController>();
        grappleController = GetComponent<PlayerGrappleController>();
    }

    private void Update()
    {
        bool isGrappling = grappleController != null && grappleController.IsGrappling;
        if (isGrappling) return;

        locomotion?.TickMovement();
        jumpController?.TickJump();
        crouchSlideController?.TickCrouchSlide();
    }

    // --- Proxy Methods called by external classes (JumpPad, GrapplePoint, CameraController) ---
    
    public bool IsGrounded() => characterController != null && characterController.isGrounded;

    public bool IsCrouching() => crouchSlideController != null && crouchSlideController.IsCrouching;

    public float GetSlideTilt() => crouchSlideController != null ? crouchSlideController.SlideTilt : 0f;

    public void GrantJump()
    {
        jumpController?.TriggerJump();
    }

    public void ApplyJumpPadBoost(float height)
    {
        locomotion?.AddExternalVelocity(Vector3.up * height);
    }
}