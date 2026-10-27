using UnityEngine;

[RequireComponent(typeof(CharacterController))]
public class PlayerLocomotion : MonoBehaviour
{
    [Header("Movement Settings")]
    [SerializeField] private float moveSpeed = 6f;
    [SerializeField] private float acceleration = 12f;
    [SerializeField] private float deceleration = 16f;
    [SerializeField] private float gravity = 20f;

    private CharacterController controller;
    private Vector3 currentVelocity;
    private Vector3 externalVelocity;

    private void Start()
    {
        controller = GetComponent<CharacterController>();
    }

    public void TickMovement()
    {
        float moveX = Input.GetAxisRaw("Horizontal");
        float moveZ = Input.GetAxisRaw("Vertical");

        Vector3 inputDir = new Vector3(moveX, 0f, moveZ).normalized;
        Vector3 targetVelocity = transform.TransformDirection(inputDir) * moveSpeed;

        // Apply acceleration / deceleration
        float currentAccel = inputDir.magnitude > 0f ? acceleration : deceleration;
        currentVelocity = Vector3.Lerp(currentVelocity, targetVelocity, currentAccel * Time.deltaTime);

        // Apply Gravity
        if (controller.isGrounded)
        {
            currentVelocity.y = -2f; // Small downward force to stay grounded
        }
        else
        {
            currentVelocity.y -= gravity * Time.deltaTime;
        }

        // Combine with external forces (e.g., jump pads, explosions)
        Vector3 finalMove = currentVelocity + externalVelocity;
        controller.Move(finalMove * Time.deltaTime);

        // Decay external velocity over time
        externalVelocity = Vector3.Lerp(externalVelocity, Vector3.zero, 10f * Time.deltaTime);
    }

    public void AddExternalVelocity(Vector3 velocity)
    {
        externalVelocity += velocity;
    }

    public Vector3 GetVelocity() => currentVelocity;
}