using UnityEngine;

public class PlayerGrappleController : MonoBehaviour
{
    [Header("Grapple Settings")]
    [SerializeField] private KeyCode grappleKey = KeyCode.E;
    [SerializeField] private float grappleRange = 20f;
    [SerializeField] private float grappleSpeed = 25f;
    [SerializeField] private float grappleCooldown = 1.5f;
    [SerializeField] private LayerMask grappleLayerMask = -1;

    private Transform cameraTransform;
    private CharacterController controller;
    private bool isGrappling = false;
    private Vector3 targetPoint;
    private float cooldownTimer = 0f;

    public bool IsGrappling => isGrappling;

    private void Start()
    {
        controller = GetComponent<CharacterController>();
        cameraTransform = GetComponentInChildren<Camera>()?.transform;
    }

    private void Update()
    {
        if (cooldownTimer > 0f) cooldownTimer -= Time.deltaTime;

        if (Input.GetKeyDown(grappleKey) && cooldownTimer <= 0f && !isGrappling)
        {
            TryStartGrapple();
        }

        if (isGrappling)
        {
            ExecuteGrapplePull();
        }
    }

    private void TryStartGrapple()
    {
        if (cameraTransform == null) return;

        Ray ray = new Ray(cameraTransform.position, cameraTransform.forward);
        if (Physics.Raycast(ray, out RaycastHit hit, grappleRange, grappleLayerMask))
        {
            GrapplePoint point = hit.collider.GetComponent<GrapplePoint>();
            if (point != null && point.IsAvailable())
            {
                targetPoint = hit.point;
                isGrappling = true;
                cooldownTimer = grappleCooldown;
            }
        }
    }

    private void ExecuteGrapplePull()
    {
        Vector3 toTarget = targetPoint - transform.position;
        if (toTarget.magnitude < 0.5f)
        {
            isGrappling = false;
            return;
        }

        Vector3 moveDir = toTarget.normalized * grappleSpeed;
        controller.Move(moveDir * Time.deltaTime);
    }
}