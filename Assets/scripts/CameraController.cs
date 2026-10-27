using UnityEngine;
using UnityEngine.UI;

public class CameraController : MonoBehaviour
{
    [Header("Settings")]
    [SerializeField] private float sensitivity = 1f;
    [SerializeField] private float tiltAmount = 5f;
    [SerializeField] private float tiltSmoothness = 5f;
    [SerializeField] private float zoomFOV = 45f;
    [SerializeField] private float zoomSpeed = 10f;
    [SerializeField] private Transform playerBody;

    [Header("Movement FOV")]
    [SerializeField] private bool enableMovementFOV = true;
    [SerializeField] private float movementFOV = 65f;
    [SerializeField] private float fovChangeSpeed = 8f;

    [Header("Crosshair Settings")]
    [SerializeField] private Image crosshairImage;
    [SerializeField] private float grappleRange = 20f;
    [SerializeField] private LayerMask grappleLayerMask = -1;
    [SerializeField] private Color defaultCrosshairColor = Color.white;
    [SerializeField] private Color grappleCrosshairColor = Color.green;
    [SerializeField] private float defaultCrosshairSize = 1f;
    [SerializeField] private float maxGrappleCrosshairSize = 1.5f;
    [SerializeField] private float minGrappleCrosshairSize = 1.05f;

    private Camera playerCamera;
    private PlayerController playerController;
    private float xRotation = 0f;
    private float currentTilt = 0f;
    private float targetTilt = 0f;
    private float defaultFOV;
    private float targetFOV;
    private bool isZooming = false;
    private float externalTilt = 0f;

    private void Start()
    {
        Cursor.lockState = CursorLockMode.Locked;
        playerCamera = GetComponent<Camera>();
        
        if (playerCamera != null)
        {
            defaultFOV = playerCamera.fieldOfView;
            targetFOV = defaultFOV;
        }

        playerController = GetComponentInParent<PlayerController>();

        if (crosshairImage != null)
        {
            crosshairImage.color = defaultCrosshairColor;
            crosshairImage.rectTransform.localScale = Vector3.one * defaultCrosshairSize;
        }
    }

    private void Update()
    {
        HandleZoom();
        HandleMovementFOV();
        HandleMouseLook();
        ApplyFOV();
        HandleCrosshair();
    }

    private void HandleZoom()
    {
        if (playerCamera == null) return;

        if (Input.GetMouseButtonDown(1))
        {
            isZooming = true;
            targetFOV = zoomFOV;
        }
        else if (Input.GetMouseButtonUp(1))
        {
            isZooming = false;
            targetFOV = defaultFOV;
        }
    }

    private void HandleMovementFOV()
    {
        if (playerCamera == null || !enableMovementFOV || isZooming) return;

        bool isMovingForward = Input.GetKey(KeyCode.W);
        bool isGroundedAndMoving = playerController != null && playerController.IsGrounded() && isMovingForward && !playerController.IsCrouching();

        targetFOV = isGroundedAndMoving ? movementFOV : defaultFOV;
    }

    private void ApplyFOV()
    {
        if (playerCamera == null) return;
        float speed = isZooming ? zoomSpeed : fovChangeSpeed;
        playerCamera.fieldOfView = Mathf.Lerp(playerCamera.fieldOfView, targetFOV, speed * Time.deltaTime);
    }

    private void HandleMouseLook()
    {
        float mouseX = Input.GetAxis("Mouse X") * sensitivity;
        float mouseY = Input.GetAxis("Mouse Y") * sensitivity;

        if (isZooming)
        {
            mouseX *= 0.7f;
            mouseY *= 0.7f;
        }

        xRotation = Mathf.Clamp(xRotation - mouseY, -90f, 90f);
        transform.localRotation = Quaternion.Euler(xRotation, 0f, 0f);

        if (playerController != null)
        {
            externalTilt = playerController.GetSlideTilt();
        }

        targetTilt = (-mouseX * tiltAmount) + externalTilt;
        currentTilt = Mathf.Lerp(currentTilt, targetTilt, tiltSmoothness * Time.deltaTime);
        transform.localRotation *= Quaternion.Euler(0f, 0f, currentTilt);

        Transform rotateTarget = playerBody != null ? playerBody : transform;
        rotateTarget.Rotate(Vector3.up * mouseX);
    }

    private void HandleCrosshair()
    {
        if (crosshairImage == null) return;

        Ray ray = new Ray(playerCamera.transform.position, playerCamera.transform.forward);
        if (Physics.Raycast(ray, out RaycastHit hit, grappleRange, grappleLayerMask))
        {
            GrapplePoint grapplePoint = hit.collider.GetComponent<GrapplePoint>();
            if (grapplePoint != null && grapplePoint.IsAvailable())
            {
                float t = Mathf.Clamp01(1f - (hit.distance / grappleRange));
                float targetSize = Mathf.Lerp(minGrappleCrosshairSize, maxGrappleCrosshairSize, t);
                crosshairImage.rectTransform.localScale = Vector3.one * targetSize;
                crosshairImage.color = grappleCrosshairColor;
                return;
            }
        }

        crosshairImage.rectTransform.localScale = Vector3.one * defaultCrosshairSize;
        crosshairImage.color = defaultCrosshairColor;
    }

    public void SetExternalTilt(float tilt) => externalTilt = tilt;
}