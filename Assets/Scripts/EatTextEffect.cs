
using UnityEngine;
using TMPro;
using System.Collections;

public class EatTextEffect : MonoBehaviour
{
    public CanvasGroup textOverlay;
    public TMP_Text[] eatWords;

    public float appearanceDelay = 0.15f;
    public float fadeDuration = 0.5f;
    public float flickerSpeed = 4f;

    private Color[] originalColors;
    private Coroutine effectRoutine;

    void Start()
    {
        originalColors = new Color[eatWords.Length];

        for (int i = 0; i < eatWords.Length; i++)
        {
            originalColors[i] = eatWords[i].color;

            Color color = originalColors[i];
            color.a = 0f;
            eatWords[i].color = color;
        }

        textOverlay.alpha = 0f;
        textOverlay.blocksRaycasts = false;
    }

    public void ShowEffect()
    {
        if (effectRoutine != null)
            StopCoroutine(effectRoutine);

        textOverlay.alpha = 0f;
        effectRoutine = StartCoroutine(AnimateWords());
    }

    IEnumerator AnimateWords()
    {
        float elapsed = 0f;

        while (true)
        {
            elapsed += Time.deltaTime;

            for (int i = 0; i < eatWords.Length; i++)
            {
                float wordTime = elapsed - i * appearanceDelay;

                float visibility = Mathf.Clamp01(
                    wordTime / Mathf.Max(0.01f, fadeDuration)
                );

                float flicker = 0.85f +
                    0.15f * Mathf.Sin(
                        elapsed * flickerSpeed + i
                    );

                Color color = originalColors[i];

                color.a *= visibility * flicker;

                eatWords[i].color = color;
            }

            yield return null;
        }
    }

    public void SetFlashAlpha(float alpha)
    {
        if (textOverlay != null)
            textOverlay.alpha = alpha;
    }

    public void HideEffect()
    {
        if (effectRoutine != null)
        {
            StopCoroutine(effectRoutine);
            effectRoutine = null;
        }

        textOverlay.alpha = 0f;
    }
}

