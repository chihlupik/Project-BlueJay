using UnityEngine;

public class NpcDialogueTrigger : MonoBehaviour
{
    public NpcDialogueController npcController;

    private void OnTriggerEnter(Collider other)
    {
        if (npcController == null) return;

        // Проверяем, что вошёл именно игрок
        PlayerController player = other.GetComponentInParent<PlayerController>();
        if (player != null)
        {
            npcController.BeginDialogue();
        }
    }
}
