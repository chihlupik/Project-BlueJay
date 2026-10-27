using UnityEngine;

public class PlayerCrouchSlideController : MonoBehaviour
{
    [Header("Crouch Settings")]
    [SerializeField] private KeyCode crouchKey = KeyCode.LeftControl;
    [SerializeField] private float crouchTiltAngle = 10f;

    private bool isCrouching = false;
    private float slideTilt = 0f;

    public bool IsCrouching => isCrouching;
    public float SlideTilt => slideTilt;

    public void TickCrouchSlide()
    {
        isCrouching = Input.GetKey(crouchKey);

        // Placeholder for slide tilt smoothing if needed
        slideTilt = isCrouching ? crouchTiltAngle : 0f;
    }
}