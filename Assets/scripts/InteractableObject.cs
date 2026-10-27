using UnityEngine;
using System.Collections;

public abstract class InteractableObject : MonoBehaviour
{
    [Header("Settings")]
    [SerializeField] protected bool destroyOnTouch = true;
    [SerializeField] protected float respawnTime = 2f;
    
    [Header("Visuals & Audio")]
    [SerializeField] protected GameObject touchEffect;
    [SerializeField] protected AudioClip touchSound;
    [Range(0f, 1f)][SerializeField] protected float soundVolume = 0.8f;
    [SerializeField] protected float soundPitch = 1.0f;

    protected MeshRenderer meshRenderer;
    protected Collider objectCollider;
    protected AudioSource audioSource;
    protected Vector3 originalScale;
    protected Vector3 originalPosition;
    protected bool isAvailable = true;

    protected virtual void Start()
    {
        meshRenderer = GetComponent<MeshRenderer>();
        objectCollider = GetComponent<Collider>();
        originalScale = transform.localScale;
        originalPosition = transform.position;

        audioSource = GetComponent<AudioSource>();
        if (audioSource == null && touchSound != null)
        {
            audioSource = gameObject.AddComponent<AudioSource>();
            audioSource.playOnAwake = false;
        }

        if (objectCollider != null && !objectCollider.isTrigger)
        {
            objectCollider.isTrigger = true;
        }
    }

    public virtual void TriggerInteraction(PlayerController player)
    {
        if (!isAvailable) return;

        PlayEffects();
        ExecuteInteraction(player);

        if (destroyOnTouch)
        {
            StartCoroutine(HandleRespawnRoutine());
        }
    }

    protected virtual void PlayEffects()
    {
        if (touchEffect != null)
        {
            GameObject effect = Instantiate(touchEffect, transform.position, Quaternion.identity);
            Destroy(effect, 2f);
        }

        if (audioSource != null && touchSound != null)
        {
            audioSource.pitch = soundPitch;
            audioSource.PlayOneShot(touchSound, soundVolume);
        }
    }

    protected abstract void ExecuteInteraction(PlayerController player);

    protected virtual IEnumerator HandleRespawnRoutine()
    {
        yield return null; // Ensure interaction finishes processing frame
        Deactivate();
        if (respawnTime > 0f)
        {
            Invoke(nameof(Reactivate), respawnTime);
        }
    }

    protected virtual void Deactivate()
    {
        isAvailable = false;
        if (meshRenderer != null) meshRenderer.enabled = false;
        if (objectCollider != null) objectCollider.enabled = false;
    }

    protected virtual void Reactivate()
    {
        isAvailable = true;
        if (meshRenderer != null) meshRenderer.enabled = true;
        if (objectCollider != null) objectCollider.enabled = true;
        transform.localScale = originalScale;
        transform.position = originalPosition;
    }

    public bool IsAvailable() => isAvailable;
}