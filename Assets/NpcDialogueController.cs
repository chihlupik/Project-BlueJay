using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;

public class NpcDialogueController : MonoBehaviour
{
    [Header("Ссылки на объекты")]
    public Animator animator;
    public Transform npcRoot;
    public Transform dialogueCameraPoint;
    public Transform npcStandPoint;

    [Header("3D Кнопки диалога")]
    public GameObject dialogueButtonsRoot;
    public LayerMask buttonRaycastMask = ~0;
    public float buttonRaycastDistance = 100f;

    [Header("Анимации (имена состояний в Animator)")]
    public string seatState = "seat";
    public string transitState = "transit";
    public string idleState = "idle";

    [Header("Камера и перемещение")]
    public float cameraMoveDuration = 1.0f;
    public float npcMoveDuration = 0.8f;

    [Header("Переход в другую сцену (белое затемнение)")]
    public int sceneIndexToLoad = 1;
    public Color fadeColor = Color.white;
    public float fadeInDuration = 1.2f;
    public float holdBlackDuration = 0.25f;
    [Range(0.05f, 0.4f)]
    public float gaussianSigma = 0.16f;
    public AudioClip sceneTransitionSound;
    public float sceneSoundMaxVolume = 1f;

    private PlayerController playerController;
    private CameraController cameraController;
    private Transform cameraTransform;

    private Dictionary<string, float> clipLengths = new Dictionary<string, float>();

    private Vector3 savedNpcSeatPos;
    private Quaternion savedNpcSeatRot;

    private Vector3 savedCamLocalPos;
    private Quaternion savedCamLocalRot;

    private bool isInDialogue = false;
    private bool isBusy = false;
    private bool isTransitioningScene = false;

    // Экранный Canvas только для белого затемнения/век
    private Canvas uiCanvas;
    private Image topEyelid;
    private Image bottomEyelid;
    private Image fullFade;
    private AudioSource uiAudioSource;

    void Awake()
    {
        if (animator == null) animator = GetComponentInChildren<Animator>();
        if (npcRoot == null) npcRoot = transform;

        playerController = FindFirstObjectByType<PlayerController>();
        cameraController = FindFirstObjectByType<CameraController>();

        if (cameraController != null)
            cameraTransform = cameraController.transform;
        else if (Camera.main != null)
            cameraTransform = Camera.main.transform;

        if (animator != null && animator.runtimeAnimatorController != null)
        {
            foreach (var clip in animator.runtimeAnimatorController.animationClips)
                clipLengths[clip.name] = clip.length;
        }

        savedNpcSeatPos = npcRoot.position;
        savedNpcSeatRot = npcRoot.rotation;

        SetupUI();
        SetupAudio();

        if (animator != null)
            animator.Play(seatState, 0, 0f);
    }

    void Start()
    {
        if (dialogueButtonsRoot != null)
            dialogueButtonsRoot.SetActive(false);
    }

    void Update()
    {
        if (!isInDialogue || isBusy || isTransitioningScene) return;
        if (dialogueButtonsRoot == null || !dialogueButtonsRoot.activeInHierarchy) return;

        Camera cam = cameraTransform != null ? cameraTransform.GetComponent<Camera>() : Camera.main;
        if (cam == null) return;

        Ray ray = cam.ScreenPointToRay(Input.mousePosition);
        RaycastHit[] hits = Physics.RaycastAll(ray, buttonRaycastDistance, buttonRaycastMask, QueryTriggerInteraction.Ignore);
        Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));

        NpcDialogue3DButton hoveredButton = null;

        foreach (var hit in hits)
        {
            if (hit.collider == null) continue;

            NpcDialogue3DButton btn = hit.collider.GetComponentInParent<NpcDialogue3DButton>();
            if (btn != null)
            {
                hoveredButton = btn;
                break;
            }
            else
            {
                // Первое непрозрачное препятствие перекрывает кнопку
                break;
            }
        }

        NpcDialogue3DButton[] allButtons = dialogueButtonsRoot.GetComponentsInChildren<NpcDialogue3DButton>(true);
        foreach (var b in allButtons)
            b.SetHovered(b == hoveredButton);

        if (hoveredButton != null && Input.GetMouseButtonDown(0))
        {
            hoveredButton.Click();
        }
    }

    // ================= ВХОД В ДИАЛОГ =================

    public void BeginDialogue()
    {
        if (isInDialogue || isBusy || isTransitioningScene) return;
        StartCoroutine(BeginDialogueRoutine());
    }

    private IEnumerator BeginDialogueRoutine()
    {
        isBusy = true;

        if (cameraTransform != null)
        {
            savedCamLocalPos = cameraTransform.localPosition;
            savedCamLocalRot = cameraTransform.localRotation;
        }

        if (playerController != null) playerController.enabled = false;
        if (cameraController != null) cameraController.enabled = false;

        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        Coroutine npcRoutine = StartCoroutine(NpcStandUpRoutine());
        Coroutine camRoutine = StartCoroutine(MoveCameraToDialogueRoutine());

        yield return npcRoutine;
        yield return camRoutine;

        isInDialogue = true;
        isBusy = false;

        if (dialogueButtonsRoot != null)
            dialogueButtonsRoot.SetActive(true);
    }

    private IEnumerator NpcStandUpRoutine()
    {
        Coroutine moveRoutine = null;
        if (npcStandPoint != null && npcMoveDuration > 0.01f)
            moveRoutine = StartCoroutine(LerpNpcTransformRoutine(npcStandPoint.position, npcStandPoint.rotation, npcMoveDuration));

        yield return PlayForwardAndWait(transitState);

        if (animator != null)
        {
            animator.speed = 1f;
            animator.Play(idleState, 0, 0f);
        }

        if (moveRoutine != null)
            yield return moveRoutine;
    }

    private IEnumerator MoveCameraToDialogueRoutine()
    {
        if (cameraTransform == null || dialogueCameraPoint == null || cameraMoveDuration <= 0.01f)
            yield break;

        Vector3 startPos = cameraTransform.position;
        Quaternion startRot = cameraTransform.rotation;
        Vector3 endPos = dialogueCameraPoint.position;
        Quaternion endRot = dialogueCameraPoint.rotation;

        float timer = 0f;
        while (timer < cameraMoveDuration)
        {
            timer += Time.deltaTime;
            float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(timer / cameraMoveDuration));
            cameraTransform.position = Vector3.Lerp(startPos, endPos, t);
            cameraTransform.rotation = Quaternion.Slerp(startRot, endRot, t);
            yield return null;
        }

        cameraTransform.position = endPos;
        cameraTransform.rotation = endRot;
    }

    // ================= ВЫХОД ИЗ ДИАЛОГА =================

    public void OnExitDialogueClicked()
    {
        if (!isInDialogue || isBusy || isTransitioningScene) return;
        StartCoroutine(EndDialogueRoutine());
    }

    private IEnumerator EndDialogueRoutine()
    {
        isBusy = true;
        isInDialogue = false;

        if (dialogueButtonsRoot != null)
            dialogueButtonsRoot.SetActive(false);

        Coroutine camBack = StartCoroutine(MoveCameraBackRoutine());
        Coroutine npcBack = StartCoroutine(NpcSitDownRoutine());

        yield return camBack;
        yield return npcBack;

        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;

        if (cameraTransform != null)
        {
            cameraTransform.localPosition = savedCamLocalPos;
            cameraTransform.localRotation = savedCamLocalRot;
        }

        if (cameraController != null)
        {
            cameraController.enabled = true;
            cameraController.UpdateOriginalPosition();
        }

        if (playerController != null)
            playerController.enabled = true;

        isBusy = false;
    }

    private IEnumerator NpcSitDownRoutine()
    {
        if (npcStandPoint != null && npcMoveDuration > 0.01f)
        {
            yield return LerpNpcTransformRoutine(savedNpcSeatPos, savedNpcSeatRot, npcMoveDuration);
        }
        else
        {
            npcRoot.position = savedNpcSeatPos;
            npcRoot.rotation = savedNpcSeatRot;
        }

        yield return PlayReverseAndWait(transitState);

        if (animator != null)
        {
            animator.speed = 1f;
            animator.Play(seatState, 0, 0f);
        }
    }

    private IEnumerator MoveCameraBackRoutine()
    {
        if (cameraTransform == null || cameraMoveDuration <= 0.01f)
            yield break;

        Vector3 startPos = cameraTransform.position;
        Quaternion startRot = cameraTransform.rotation;

        Vector3 endPos;
        Quaternion endRot;

        if (cameraTransform.parent != null)
        {
            endPos = cameraTransform.parent.TransformPoint(savedCamLocalPos);
            endRot = cameraTransform.parent.rotation * savedCamLocalRot;
        }
        else
        {
            endPos = savedCamLocalPos;
            endRot = savedCamLocalRot;
        }

        float timer = 0f;
        while (timer < cameraMoveDuration)
        {
            timer += Time.deltaTime;
            float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(timer / cameraMoveDuration));
            cameraTransform.position = Vector3.Lerp(startPos, endPos, t);
            cameraTransform.rotation = Quaternion.Slerp(startRot, endRot, t);
            yield return null;
        }

        cameraTransform.position = endPos;
        cameraTransform.rotation = endRot;
    }

    private IEnumerator LerpNpcTransformRoutine(Vector3 targetPos, Quaternion targetRot, float duration)
    {
        Vector3 startPos = npcRoot.position;
        Quaternion startRot = npcRoot.rotation;

        float timer = 0f;
        while (timer < duration)
        {
            timer += Time.deltaTime;
            float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(timer / duration));
            npcRoot.position = Vector3.Lerp(startPos, targetPos, t);
            npcRoot.rotation = Quaternion.Slerp(startRot, targetRot, t);
            yield return null;
        }

        npcRoot.position = targetPos;
        npcRoot.rotation = targetRot;
    }

    // ================= ПЕРЕХОД В СЦЕНУ С ЗАТЕМНЕНИЕМ =================

    public void OnGoToSceneClicked()
    {
        if (!isInDialogue || isBusy || isTransitioningScene) return;
        StartCoroutine(GoToSceneWithFadeRoutine());
    }

    private IEnumerator GoToSceneWithFadeRoutine()
    {
        isTransitioningScene = true;
        isInDialogue = false;

        if (dialogueButtonsRoot != null)
            dialogueButtonsRoot.SetActive(false);

        if (uiCanvas != null)
            uiCanvas.gameObject.SetActive(true);

        if (sceneTransitionSound != null && uiAudioSource != null)
        {
            uiAudioSource.volume = 0f;
            uiAudioSource.loop = true;
            uiAudioSource.clip = sceneTransitionSound;
            uiAudioSource.Play();
        }

        float timer = 0f;
        while (timer < fadeInDuration)
        {
            timer += Time.deltaTime;
            float t = Mathf.Clamp01(timer / fadeInDuration);
            float g = GaussianEase(t, gaussianSigma);

            ApplyFade(g);

            if (uiAudioSource != null && sceneTransitionSound != null)
                uiAudioSource.volume = Mathf.Lerp(0f, sceneSoundMaxVolume, t);

            yield return null;
        }

        ApplyFade(1f);

        float hold = 0f;
        while (hold < holdBlackDuration)
        {
            hold += Time.unscaledDeltaTime;
            yield return null;
        }

        if (uiCanvas != null)
            uiCanvas.gameObject.SetActive(false);

        int target = sceneIndexToLoad;
        if (target < 0 || target >= SceneManager.sceneCountInBuildSettings)
            target = SceneManager.GetActiveScene().buildIndex;

        SceneManager.LoadScene(target);
    }

    // ================= АНИМАЦИИ =================

    private IEnumerator PlayForwardAndWait(string stateName)
    {
        if (animator == null) yield break;

        animator.speed = 1f;
        animator.Play(stateName, 0, 0f);
        yield return null;

        float len = GetClipLength(stateName);
        float timer = 0f;
        while (timer < len)
        {
            timer += Time.deltaTime;
            yield return null;
        }
    }

    private IEnumerator PlayReverseAndWait(string stateName)
    {
        if (animator == null) yield break;

        animator.speed = 1f;
        animator.Play(stateName, 0, 1f);
        yield return null;

        float len = GetClipLength(stateName);
        float timer = 0f;

        while (timer < len)
        {
            timer += Time.deltaTime;
            float normalized = 1f - Mathf.Clamp01(timer / len);
            animator.Play(stateName, 0, normalized);
            yield return null;
        }

        animator.Play(stateName, 0, 0f);
    }

    private float GetClipLength(string stateName)
    {
        if (clipLengths.TryGetValue(stateName, out float len) && len > 0.01f)
            return len;
        return 0.5f;
    }

    // ================= UI ЗАТЕМНЕНИЯ =================

    private void SetupUI()
    {
        GameObject canvasObj = new GameObject("DialogueFadeCanvas");
        uiCanvas = canvasObj.AddComponent<Canvas>();
        uiCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
        uiCanvas.sortingOrder = 5000;

        CanvasScaler scaler = canvasObj.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);

        Texture2D tex = new Texture2D(1, 1);
        tex.SetPixel(0, 0, Color.white);
        tex.Apply();
        Sprite whiteSprite = Sprite.Create(tex, new Rect(0, 0, 1, 1), new Vector2(0.5f, 0.5f));

        topEyelid = CreateFilledEyelid(canvasObj.transform, "TopEyelid", whiteSprite, true);
        bottomEyelid = CreateFilledEyelid(canvasObj.transform, "BottomEyelid", whiteSprite, false);

        GameObject fadeObj = new GameObject("FullFade");
        fadeObj.transform.SetParent(canvasObj.transform, false);
        fullFade = fadeObj.AddComponent<Image>();
        fullFade.sprite = whiteSprite;
        fullFade.color = new Color(fadeColor.r, fadeColor.g, fadeColor.b, 0f);
        fullFade.raycastTarget = false;

        RectTransform fadeRect = fullFade.rectTransform;
        fadeRect.anchorMin = Vector2.zero;
        fadeRect.anchorMax = Vector2.one;
        fadeRect.offsetMin = Vector2.zero;
        fadeRect.offsetMax = Vector2.zero;

        uiCanvas.gameObject.SetActive(false);
    }

    private Image CreateFilledEyelid(Transform parent, string name, Sprite sprite, bool isTop)
    {
        GameObject obj = new GameObject(name);
        obj.transform.SetParent(parent, false);

        Image img = obj.AddComponent<Image>();
        img.sprite = sprite;
        img.color = fadeColor;
        img.raycastTarget = false;
        img.type = Image.Type.Filled;
        img.fillMethod = Image.FillMethod.Vertical;
        img.fillOrigin = isTop ? (int)Image.OriginVertical.Top : (int)Image.OriginVertical.Bottom;
        img.fillAmount = 0f;

        RectTransform rect = img.rectTransform;
        if (isTop)
        {
            rect.anchorMin = new Vector2(0f, 0.5f);
            rect.anchorMax = new Vector2(1f, 1f);
        }
        else
        {
            rect.anchorMin = new Vector2(0f, 0f);
            rect.anchorMax = new Vector2(1f, 0.5f);
        }
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;

        return img;
    }

    private void ApplyFade(float progress)
    {
        if (topEyelid != null) topEyelid.fillAmount = progress;
        if (bottomEyelid != null) bottomEyelid.fillAmount = progress;

        if (fullFade != null)
        {
            float alpha = Mathf.Pow(progress, 1.5f);
            fullFade.color = new Color(fadeColor.r, fadeColor.g, fadeColor.b, alpha);
        }
    }

    private void SetupAudio()
    {
        if (sceneTransitionSound == null) return;

        uiAudioSource = gameObject.AddComponent<AudioSource>();
        uiAudioSource.playOnAwake = false;
        uiAudioSource.spatialBlend = 0f;
    }

    // ================= ГАУСС =================

    private float GaussianEase(float t, float sigma)
    {
        t = Mathf.Clamp01(t);
        float mean = 0.5f;
        float inv = 1f / (sigma * 1.41421356f);

        float cdf0 = 0.5f * (1f + Erf((0f - mean) * inv));
        float cdf1 = 0.5f * (1f + Erf((1f - mean) * inv));
        float cdfT = 0.5f * (1f + Erf((t - mean) * inv));

        return Mathf.InverseLerp(cdf0, cdf1, cdfT);
    }

    private static float Erf(float x)
    {
        float sign = Mathf.Sign(x);
        x = Mathf.Abs(x);

        const float a1 = 0.254829592f;
        const float a2 = -0.284496736f;
        const float a3 = 1.421413741f;
        const float a4 = -1.453152027f;
        const float a5 = 1.061405429f;
        const float p = 0.3275911f;

        float t = 1f / (1f + p * x);
        float y = 1f - (((((a5 * t + a4) * t) + a3) * t + a2) * t + a1) * t * Mathf.Exp(-x * x);
        return sign * y;
    }
}
