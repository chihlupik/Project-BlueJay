using UnityEngine;

public class PlayerDiveController : MonoBehaviour
{
    [Header("Dive Settings")]
    [SerializeField] private KeyCode diveKey = KeyCode.LeftAlt; // Or whatever key you prefer
    [SerializeField] private float diveSpeed = 18f;
    [SerializeField] private float diveDuration = 2.5f;
    [SerializeField] private float diveCooldown = 1f;
    [SerializeField] private float diveHeight = 0.5f;
    [SerializeField] private float diveGravityMultiplier = 0.08f;
    [SerializeField] private bool enableDiveBounce = true;
    [SerializeField] private float minBounceSpeed = 5f;

    private CharacterController controller;
    private PlayerLocomotion locomotion;
    private bool isDiving = false;
    private float diveTimer = 0f;
    private float cooldownTimer = 0f;
    private Vector3 diveDirection;

    public bool IsDiving => isDiving;

    private void Start()
    {
        controller = GetComponent<CharacterController>();
        locomotion = GetComponent<PlayerLocomotion>();
    }

    private void Update()
    {
        if (cooldownTimer > 0f) cooldownTimer -= Time.deltaTime;

        if (Input.GetKeyDown(diveKey) && cooldownTimer <= 0f && !isDiving)
        {
            StartDive();
        }

        if (isDiving)
        {
            UpdateDive();
        }
    }

    private void StartDive()
    {
        isDiving = true;
        diveTimer = diveDuration;
        cooldownTimer = diveCooldown;

        // Capture movement or camera forward direction for the dive
        diveDirection = transform.forward;
    }

    private void UpdateDive()
    {
        diveTimer -= Time.deltaTime;
        if (diveTimer <= 0f || controller.isGrounded)
        {
            EndDive();
            return;
        }

        // Apply forward dive momentum through locomotion or direct controller move
        Vector3 diveMove = diveDirection * diveSpeed;
        controller.Move(diveMove * Time.deltaTime);
    }

    private void EndDive()
    {
        isDiving = false;
    }
}