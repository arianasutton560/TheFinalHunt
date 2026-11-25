
using UnityEngine;
using System.Collections;

public class ControlsTutorial : MonoBehaviour
{
    public CanvasGroup tutorialImage;

    public float displayDuration = 4f;
    public float fadeDuration = 1f;

    private Coroutine tutorialRoutine;

    void Awake()
    {
        // Hide the tutorial during the opening cinematic.
        tutorialImage.alpha = 0f;
        tutorialImage.blocksRaycasts = false;
        tutorialImage.interactable = false;
    }

    public void ShowTutorial()
    {
        if (tutorialRoutine != null)
            StopCoroutine(tutorialRoutine);

        tutorialRoutine = StartCoroutine(TutorialSequence());
    }

    IEnumerator TutorialSequence()
    {
        tutorialImage.alpha = 1f;

        // Keep the tutorial visible.
        yield return new WaitForSeconds(displayDuration);

        // Fade the tutorial away.
        float time = 0f;

        while (time < fadeDuration)
        {
            time += Time.deltaTime;

            tutorialImage.alpha = Mathf.Lerp(
                1f,
                0f,
                time / fadeDuration
            );

            yield return null;
        }

        tutorialImage.alpha = 0f;
        tutorialRoutine = null;
    }
}

