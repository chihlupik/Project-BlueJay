using System.Collections;
using System.Reflection;
using UnityEngine;
using UnityEngine.UI;

public class SafeZoneRespawnHandler : MonoBehaviour
{
    [Header("Условие срабатывания")]
    [Tooltip("Высота (Y), ниже которой игрока возвращает в сейф-зону")]
    public float respawnHeight = -25f;

    [Header("Точка возрождения")]
    public Vector3 respawnPosition = Vector3.zero;
    public bool resetRotationOnRespawn = false;

    [Header("Гауссово затемнение (белые веки)")]
    public Color fadeColor = Color.white;
    public float fadeInDuration = 1.5f;
    public float holdDuration = 0.2f;
    public float fadeOutDuration = 1.5f;

    [Tooltip("Ширина сигмы гаусса: меньше = резче смыкаются в середине")]
    [Range(0.05f, 0.4f)]
    public float gaussianSigma = 0.16f;

    public bool useEyelidBars = true;

    [Header("Тряска камеры")]
    public float maxShakePosition = 0.12f;
    public float maxShakeAngle = 3.5f;
    public float shakeFrequency = 18f;
    [Range(0f, 1f)]
    public float shakeRampPower = 0.7f;

    [Header("Звук")]
    public AudioClip respawnSound;
    public float maxVolume = 1f;
    [Range(0f, 1f)]
    public float audioRampPower = 1.2f;

    private PlayerController playerController;
    private CameraController cameraController;
    private CharacterController characterController;
    private Transform cameraTransform;

    private AudioSource audioSource;
    private bool isTransitioning = false;
    private float currentShake01 = 0f;

    // UI
    private Canvas canvas;
    private Image topEyelid;
    private Image bottomEyelid;
    private Image fullFade;

    // Кэш приватных полей PlayerController для сброса скорости при телепорте
    private FieldInfo moveDirectionField;
    private FieldInfo currentVelocityField;

    void Start()
    {
        playerController = GetComponent<PlayerController>();
        characterController = GetComponent<CharacterController>();
        cameraController = GetComponentInChildren<CameraController>();

        if (cameraController != null)
            cameraTransform = cameraController.transform;
        else
            cameraTransform = Camera.main != null ? Camera.main.transform : null;

        // Находим приватные поля скорости в PlayerController, чтобы сбросить их при телепорте
        if (playerController != null)
        {
            moveDirectionField = typeof(PlayerController).GetField("moveDirection", BindingFlags.NonPublic | BindingFlags.Instance);
            currentVelocityField = typeof(PlayerController).GetField("currentVelocity", BindingFlags.NonPublic | BindingFlags.Instance);
        }

        SetupAudio();
        SetupUI();
    }

    void Update()
    {
        if (isTransitioning) return;

        if (transform.position.y < respawnHeight)
        {
            StartRespawn();
        }
    }

    public void StartRespawn()
    {
        if (isTransitioning) return;
        StartCoroutine(RespawnSequence());
    }

    private IEnumerator RespawnSequence()
    {
        isTransitioning = true;

        // 1. Звук с нуля
        if (audioSource != null && audioSource.clip != null)
        {
            audioSource.volume = 0f;
            audioSource.loop = true;
            audioSource.Play();
        }

        // 2. Фаза закрытия глаз (0 -> 1) + нарастание тряски и звука
        float timer = 0f;
        while (timer < fadeInDuration)
        {
            timer += Time.deltaTime;
            float t = Mathf.Clamp01(timer / fadeInDuration);
            float g = GaussianEase(t, gaussianSigma);

            ApplyFade(g);
            currentShake01 = Mathf.Pow(t, shakeRampPower);

            if (audioSource != null)
            {
                float volT = Mathf.Pow(t, audioRampPower);
                audioSource.volume = Mathf.Lerp(0f, maxVolume, volT);
            }

            yield return null;
        }

        ApplyFade(1f);
        currentShake01 = 1f;
        if (audioSource != null) audioSource.volume = maxVolume;

        // 3. Удержание белого экрана
        float holdTimer = 0f;
        while (holdTimer < holdDuration)
        {
            holdTimer += Time.unscaledDeltaTime;
            yield return null;
        }

        // 4. Телепорт
        TeleportPlayer();

        // 5. Фаза открытия глаз (1 -> 0) + спад тряски и звука
        timer = 0f;
        while (timer < fadeOutDuration)
        {
            timer += Time.deltaTime;
            float t = Mathf.Clamp01(timer / fadeOutDuration);
            float inv = 1f - t;

            float g = GaussianEase(inv, gaussianSigma);
            ApplyFade(g);

            currentShake01 = Mathf.Pow(inv, shakeRampPower);

            if (audioSource != null)
            {
                float volT = Mathf.Pow(inv, audioRampPower);
                audioSource.volume = Mathf.Lerp(0f, maxVolume, volT);
            }

            yield return null;
        }

        // Сброс в исходное состояние
        ApplyFade(0f);
        currentShake01 = 0f;

        if (audioSource != null)
        {
            audioSource.Stop();
            audioSource.volume = 0f;
        }

        isTransitioning = false;
    }

    private void TeleportPlayer()
    {
        // Отключаем CharacterController на время переноса, чтобы избежать конфликтов коллизий
        bool ccWasEnabled = false;
        if (characterController != null)
        {
            ccWasEnabled = characterController.enabled;
            characterController.enabled = false;
        }

        // Сбрасываем накопленную скорость падения в PlayerController
        if (moveDirectionField != null)
            moveDirectionField.SetValue(playerController, Vector3.zero);
        if (currentVelocityField != null)
            currentVelocityField.SetValue(playerController, Vector3.zero);

        // Переносим
        transform.position = respawnPosition;
        if (resetRotationOnRespawn)
            transform.rotation = Quaternion.identity;

        // Включаем CharacterController обратно и синхронизируем физику
        if (characterController != null)
        {
            characterController.enabled = ccWasEnabled;
        }

        Physics.SyncTransforms();
    }

    // Тряска поверх Update-логики CameraController
    private void LateUpdate()
    {
        if (!isTransitioning || cameraTransform == null || currentShake01 <= 0.0001f) return;

        float posIntensity = maxShakePosition * currentShake01;
        float angIntensity = maxShakeAngle * currentShake01;

        float time = Time.unscaledTime * shakeFrequency;

        float nx = Mathf.PerlinNoise(12.34f, time) * 2f - 1f;
        float ny = Mathf.PerlinNoise(56.78f, time) * 2f - 1f;
        float nr = Mathf.PerlinNoise(90.12f, time) * 2f - 1f;

        cameraTransform.localPosition += new Vector3(nx, ny, 0f) * posIntensity;
        cameraTransform.localRotation *= Quaternion.Euler(ny * angIntensity, nx * angIntensity, nr * angIntensity);
    }

    // ================= ГАУССОВА ФУНКЦИЯ =================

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

    // ================= UI =================

    private void SetupUI()
    {
        GameObject canvasObj = new GameObject("SafeZoneFadeCanvas");
        canvas = canvasObj.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 9999;

        CanvasScaler scaler = canvasObj.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);

        Texture2D tex = new Texture2D(1, 1);
        tex.SetPixel(0, 0, Color.white);
        tex.Apply();
        Sprite whiteSprite = Sprite.Create(tex, new Rect(0, 0, 1, 1), new Vector2(0.5f, 0.5f));

        if (useEyelidBars)
        {
            topEyelid = CreateFilledEyelid(canvasObj.transform, "TopEyelid", whiteSprite, true);
            bottomEyelid = CreateFilledEyelid(canvasObj.transform, "BottomEyelid", whiteSprite, false);
        }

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
        if (useEyelidBars)
        {
            if (topEyelid != null) topEyelid.fillAmount = progress;
            if (bottomEyelid != null) bottomEyelid.fillAmount = progress;
        }

        if (fullFade != null)
        {
            float alpha = useEyelidBars ? Mathf.Pow(progress, 1.5f) : progress;
            fullFade.color = new Color(fadeColor.r, fadeColor.g, fadeColor.b, alpha);
        }
    }

    // ================= ЗВУК =================

    private void SetupAudio()
    {
        if (respawnSound == null) return;

        audioSource = gameObject.AddComponent<AudioSource>();
        audioSource.playOnAwake = false;
        audioSource.spatialBlend = 0f;
        audioSource.clip = respawnSound;
    }
}
