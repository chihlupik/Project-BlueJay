using UnityEngine;

public enum NpcDialogueButtonAction
{
    GoToScene,
    ExitDialogue
}

[RequireComponent(typeof(Collider))]
public class NpcDialogue3DButton : MonoBehaviour
{
    public NpcDialogueButtonAction action;
    public NpcDialogueController controller;

    [Header("Наведение (опционально)")]
    public Transform visualRoot;
    public float hoverScale = 1.08f;
    public Color hoverColor = new Color(1f, 0.9f, 0.6f, 1f);

    private Vector3 originalScale;
    private Renderer rend;
    private Color originalColor;
    private bool isHovered;

    void Awake()
    {
        if (visualRoot == null) visualRoot = transform;
        originalScale = visualRoot.localScale;

        rend = GetComponentInChildren<Renderer>();
        if (rend != null && rend.material != null)
            originalColor = rend.material.color;
    }

    public void SetHovered(bool hovered)
    {
        if (isHovered == hovered) return;
        isHovered = hovered;

        if (visualRoot != null)
            visualRoot.localScale = hovered ? originalScale * hoverScale : originalScale;

        if (rend != null && rend.material != null)
            rend.material.color = hovered ? hoverColor : originalColor;
    }

    public void Click()
    {
        if (controller == null) return;

        if (action == NpcDialogueButtonAction.GoToScene)
            controller.OnGoToSceneClicked();
        else
            controller.OnExitDialogueClicked();
    }
}
