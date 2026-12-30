using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;

public class PlayerDeathHandler : MonoBehaviour
{
    [Header("Условие смерти")]
    [Tooltip("Высота (Y), ниже которой срабатывает смерть (должна быть выше океана)")]
    public float deathHeight = -25f;

    [Header("Сцена после смерти (по индексу из Build Profiles)")]
    [Tooltip("-1 = перезагрузить текущую сцену. 0 = The Waking, 1 = The Margin, 2 = The Inkwell")]
    public int sceneIndexToLoad = 1;
    public float blackHoldDuration = 0.35f;

    [Header("Гауссово затемнение (глаза закрываются)")]
    public float fadeDuration = 2.0f;
    [Tooltip("Ширина сигмы гаусса: меньше = резче закрываются в середине")]
    [Range(0.05f, 0.4f)]
    public float gaussianSigma = 0.16f;
    public bool useEyelidBars = true;

    [Header("Тряска камеры")]
    public float maxShakePosition = 0.12f;
    public float maxShakeAngle = 3.5f;
    public float shakeFrequency = 18f;
    [Tooltip("Нарастание тряски: 0 = сразу максимум, 1 = линейно к концу")]
    [Range(0f, 1f)]
    public float shakeRampPower = 0.7f;

    [Header("Звук смерти")]
    public AudioClip deathSound;
    public float maxVolume = 1f;
    [Range(0f, 1f)]
    public float audioRampPower = 1.2f;

    private PlayerController playerController;
    private CameraController cameraController;
    private Transform cameraTransform;

    private AudioSource deathAudioSource;
    private bool isDying = false;
    private float deathProgress = 0f;

    // UI
    private Canvas deathCanvas;
    private Image topEyelid;
    private Image bottomEyelid;
    private Image fullFade;

    void Start()
    {
        playerController = GetComponent<PlayerController>();
        cameraController = GetComponentInChildren<CameraController>();

        if (cameraController != null)
            cameraTransform = cameraController.transform;
        else
            cameraTransform = Camera.main != null ? Camera.main.transform : null;

        SetupAudio();
        SetupUI();
    }

    void Update()
    {
        if (isDying) return;

        if (transform.position.y < deathHeight)
        {
            TriggerDeath();
        }
    }

    public void TriggerDeath()
    {
        if (isDying) return;
        isDying = true;
        StartCoroutine(DeathSequence());
    }

    private IEnumerator DeathSequence()
    {
        // Управление НЕ отключаем — игрок может двигаться и крутить камеру

        // 1. Запускаем звук с нуля
        if (deathAudioSource != null && deathAudioSource.clip != null)
        {
            deathAudioSource.volume = 0f;
            deathAudioSource.loop = true;
            deathAudioSource.Play();
        }

        // 2. Анимация закрытия глаз + нарастание звука
        float timer = 0f;
        while (timer < fadeDuration)
        {
            timer += Time.deltaTime;
            float t = Mathf.Clamp01(timer / fadeDuration);
            deathProgress = t;

            // Гауссово сглаживание 0 -> 1
            float g = GaussianEase(t, gaussianSigma);

            // UI: веки + затемнение
            ApplyEyelids(g);

            // Звук: нарастающая громкость
            if (deathAudioSource != null)
            {
                float volT = Mathf.Pow(t, audioRampPower);
                deathAudioSource.volume = Mathf.Lerp(0f, maxVolume, volT);
            }

            yield return null;
        }

        deathProgress = 1f;
        ApplyEyelids(1f);
        if (deathAudioSource != null) deathAudioSource.volume = maxVolume;

        // 3. Держим чёрный экран перед переходом
        float holdTimer = 0f;
        while (holdTimer < blackHoldDuration)
        {
            holdTimer += Time.unscaledDeltaTime;
            yield return null;
        }

        // 4. Загружаем сцену по индексу
        int targetIndex = sceneIndexToLoad;
        if (targetIndex < 0 || targetIndex >= SceneManager.sceneCountInBuildSettings)
            targetIndex = SceneManager.GetActiveScene().buildIndex;

        if (deathCanvas != null)
            deathCanvas.gameObject.SetActive(false);

        SceneManager.LoadScene(targetIndex);
    }

    // Накладываем тряску поверх работы CameraController / PlayerController
    private void LateUpdate()
    {
        if (!isDying || cameraTransform == null || deathProgress <= 0f) return;

        float t = Mathf.Clamp01(deathProgress);

        // Нарастающая тряска; к самому концу (когда экран уже чёрный) слегка затухает
        float shakeCurve = Mathf.Pow(t, shakeRampPower);
        if (t >= 0.95f)
        {
            float fadeOut = 1f - Mathf.InverseLerp(0.95f, 1f, t);
            shakeCurve *= fadeOut;
        }

        float posIntensity = maxShakePosition * shakeCurve;
        float angIntensity = maxShakeAngle * shakeCurve;

        if (posIntensity <= 0.0001f && angIntensity <= 0.0001f) return;

        float time = Time.unscaledTime * shakeFrequency;

        float nx = Mathf.PerlinNoise(12.34f, time) * 2f - 1f;
        float ny = Mathf.PerlinNoise(56.78f, time) * 2f - 1f;
        float nr = Mathf.PerlinNoise(90.12f, time) * 2f - 1f;

        // CameraController в Update() каждый кадр заново выставляет localPosition и localRotation,
        // поэтому здесь безопасно добавлять смещение поверх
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
        GameObject canvasObj = new GameObject("DeathCanvas");
        deathCanvas = canvasObj.AddComponent<Canvas>();
        deathCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
        deathCanvas.sortingOrder = 9999;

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
        fullFade.color = new Color(0f, 0f, 0f, 0f);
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
        img.color = Color.black;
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

    private void ApplyEyelids(float progress)
    {
        if (useEyelidBars)
        {
            if (topEyelid != null) topEyelid.fillAmount = progress;
            if (bottomEyelid != null) bottomEyelid.fillAmount = progress;
        }

        if (fullFade != null)
        {
            float alpha = useEyelidBars ? Mathf.Pow(progress, 1.5f) : progress;
            fullFade.color = new Color(0f, 0f, 0f, alpha);
        }
    }

    // ================= ЗВУК =================

    private void SetupAudio()
    {
        if (deathSound == null) return;

        deathAudioSource = gameObject.AddComponent<AudioSource>();
        deathAudioSource.playOnAwake = false;
        deathAudioSource.spatialBlend = 0f;
        deathAudioSource.clip = deathSound;
    }
}
