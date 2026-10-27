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
    private PlayerDiveController diveController;

    public CharacterController Controller => characterController;
    public PlayerLocomotion Locomotion => locomotion;

    private void Awake()
    {
        characterController = GetComponent<CharacterController>();
        locomotion = GetComponent<PlayerLocomotion>();
        jumpController = GetComponent<PlayerJumpController>();
        crouchSlideController = GetComponent<PlayerCrouchSlideController>();
        grappleController = GetComponent<PlayerGrappleController>();
        diveController = GetComponent<PlayerDiveController>();
    }

    private void Update()
    {
        bool isGrappling = grappleController != null && grappleController.IsGrappling;
        bool isDiving = diveController != null && diveController.IsDiving;
        
        if (isGrappling || isDiving) return; // Grappling and diving override standard movement

        locomotion?.TickMovement();
        jumpController?.TickJump();
        crouchSlideController?.TickCrouchSlide();
    }

    public bool IsGrounded() => characterController != null && characterController.isGrounded;
    public bool IsCrouching() => crouchSlideController != null && crouchSlideController.IsCrouching;
    public bool IsDiving() => diveController != null && diveController.IsDiving;
    public float GetSlideTilt() => crouchSlideController != null ? crouchSlideController.SlideTilt : 0f;

    public void GrantJump() => jumpController?.TriggerJump();
    public void ApplyJumpPadBoost(float height) => locomotion?.AddExternalVelocity(Vector3.up * height);
}