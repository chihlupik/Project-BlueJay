using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class YumoriAnimController : MonoBehaviour
{
    private Animator animator;
    private Dictionary<string, float> clipLengths = new Dictionary<string, float>();
    private Coroutine currentRoutine;

    [Header("Запустить тестовый цикл при старте")]
    public bool testLoopOnStart = true;

    void Awake()
    {
        animator = GetComponent<Animator>();
        if (animator == null)
        {
            Debug.LogError("На объекте нет компонента Animator!");
            return;
        }

        foreach (var clip in animator.runtimeAnimatorController.animationClips)
        {
            clipLengths[clip.name] = clip.length;
        }
    }

    void Start()
    {
        if (testLoopOnStart)
            currentRoutine = StartCoroutine(TestLoop());
    }

    // ================= ПУБЛИЧНЫЕ МЕТОДЫ =================

    public void PlaySeat()
    {
        StopCurrent();
        PlayState("seat");
    }

    public void PlayIdle()
    {
        StopCurrent();
        PlayState("idle");
    }

    public void StandUp()
    {
        StopCurrent();
        currentRoutine = StartCoroutine(StandUpRoutine());
    }

    public void SitDown()
    {
        StopCurrent();
        currentRoutine = StartCoroutine(SitDownRoutine());
    }

    private IEnumerator StandUpRoutine()
    {
        yield return PlayForwardAndWait("transit");
        PlayState("idle");
    }

    private IEnumerator SitDownRoutine()
    {
        yield return PlayReverseAndWait("transit");
        PlayState("seat");
    }

    // ================= ТЕСТОВЫЙ ЦИКЛ =================
    private IEnumerator TestLoop()
    {
        while (true)
        {
            // 1. Сидим
            PlayState("seat");
            yield return new WaitForSeconds(GetLength("seat"));

            // 2. Встаём (прямой transit)
            yield return PlayForwardAndWait("transit");

            // 3. Стоим
            PlayState("idle");
            yield return new WaitForSeconds(GetLength("idle"));

            // 4. Садимся (обратный transit)
            yield return PlayReverseAndWait("transit");

            // 5. Возвращаемся к началу цикла (снова сидим)
            // Переход уже совершен в PlayReverseAndWait, поэтому просто ждём
            // и начинаем новый цикл
        }
    }

    // ================= ВНУТРЕННЯЯ ЛОГИКА =================

    private void PlayState(string stateName)
    {
        animator.speed = 1f;
        animator.Play(stateName, 0, 0f);
    }

    private IEnumerator PlayForwardAndWait(string stateName)
    {
        PlayState(stateName);
        yield return null;

        float duration = GetLength(stateName);
        float timer = 0f;
        while (timer < duration)
        {
            timer += Time.deltaTime;
            yield return null;
        }
    }

    private IEnumerator PlayReverseAndWait(string stateName)
    {
        // Запускаем клип с конца (normalizedTime = 1)
        animator.speed = 1f;
        animator.Play(stateName, 0, 1f);
        yield return null;

        float duration = GetLength(stateName);
        float timer = 0f;

        // Каждый кадр сдвигаем время назад
        while (timer < duration)
        {
            timer += Time.deltaTime;
            float normalizedTime = 1f - (timer / duration);
            // Защита от выхода за пределы [0, 1]
            normalizedTime = Mathf.Clamp01(normalizedTime);
            animator.Play(stateName, 0, normalizedTime);
            yield return null;
        }

        // В конце убеждаемся, что мы точно в начале
        animator.Play(stateName, 0, 0f);
    }

    private float GetLength(string stateName)
    {
        return clipLengths.TryGetValue(stateName, out float len) ? len : 0.5f;
    }

    private void StopCurrent()
    {
        if (currentRoutine != null)
            StopCoroutine(currentRoutine);
        animator.speed = 1f;
    }
}
