
using UnityEngine;
using UnityEngine.SceneManagement;
using System.Collections;

public class WendigoEnding : MonoBehaviour
{
    [Header("Player")]
    public Transform player;
    public Camera playerCamera;
    public MonoBehaviour playerController;
    public MonoBehaviour headBob;
    public MonoBehaviour mouseLook;
    public PlayerVisionDistortion playerVisionDistortion;
    public HungerZone hungerZone;
    public PlayerTorch playerTorch;

    [Header("Wendigo")]
    public GameObject wendigoModel;
    public Transform faceTarget;
    public Transform eyeViewPoint;
    public Transform wendigoArms;
    public Vector3 armsRaisedLocalPosition = new Vector3(0f, -0.15f, 1.5f);
    public Vector3 armsStartingLocalEulerAngles = new Vector3(-90f, 0f, 0f);
    public Vector3 armsRaisedLocalEulerAngles = new Vector3(-270f, 0f, 0f);
    public float armsRaiseDuration = 1f;
    public AudioSource screamAudio;
    public AudioSource staringAudio;
    public AudioSource redFlashAudio;
    public AudioSource stomachGrowlAudio;
    public ParticleSystem mouthBreath;

    [Header("Screen Flash")]
    public CanvasGroup redFlash;
    public float flashSpeed = 5f;
    public float flashAlpha = 0.5f;

    [Header("Camera Movement")]
    public float lookBehindAngle = 150f;
    public float shakeDuration = 2.5f;
    public float shakeRotation = 9f;
    public float shakeFrequency = 8f;
    public float settleDuration = 0.8f;
    public float revealDuration = 3f;
    public float jumpscareFieldOfView = 40f;
    public float pauseFieldOfView = 60f;
    public float pausePullbackDistance = 2.5f;
    public float pauseMoveDuration = 1.2f;

    [Header("Stare Pause")]
    public float starePause = 3f;
    public float monsterViewPause = 2f;

    [Header("Final Camera Orbit")]
    public float orbitDuration = 3f;
    public float orbitAngle = 45f;

    [Header("Wendigo Placement")]
    public float spawnDistance = 0.55f;
    public float spawnHeightOffset = 0f;

    [Header("Final Ending")]
    public CanvasGroup blackScreen;
    public AudioSource finalScream;
    public AudioSource creditsMusic;

    [Header("Rolling Credits")]
    public RectTransform creditsContent;
    public RectTransform creditsViewport;

    public float blackFadeDuration = 1.5f;
    public float screamDelay = 2f;
    public float creditsStartDelay = 1f;
    public float creditsScrollDuration = 25f;
    public float pauseAfterScream = 3f;
    public float finalScreamFadeDuration = 1f;

    private bool playerInZone;
    private bool endingStarted;
    private Vector3 entryDirection;
    private Coroutine flashRoutine;

    void Start()
    {
        if (wendigoArms == null && playerCamera != null)
        {
            Transform[] cameraChildren =
                playerCamera.GetComponentsInChildren<Transform>(true);
            foreach (Transform child in cameraChildren)
            {
                if (child.name == "WendigoArms")
                {
                    wendigoArms = child;
                    break;
                }
            }
        }

        if (wendigoArms != null)
        {
            wendigoArms.localRotation = Quaternion.Euler(
                armsStartingLocalEulerAngles
            );
            wendigoArms.gameObject.SetActive(false);
        }
        else
            Debug.LogError("WendigoEnding: WendigoArms must be a child of the player camera.");

        if (redFlash != null)
            redFlash.alpha = 0f;

        if (wendigoModel != null)
        {
            wendigoModel.SetActive(false);
        }
        if (blackScreen != null)
            blackScreen.alpha = 0f;

        if (creditsContent != null)
            creditsContent.gameObject.SetActive(false);
    }

    void OnTriggerEnter(Collider other)
    {
        if (!other.CompareTag("Player") || endingStarted)
            return;

        playerInZone = true;

        entryDirection = player.forward;
        entryDirection.y = 0f;
        entryDirection.Normalize();

        flashRoutine = StartCoroutine(FlashRed());
        
        if (redFlashAudio != null)
        {
            redFlashAudio.Play();
        }
    }

    void OnTriggerExit(Collider other)
    {
        if (!other.CompareTag("Player") || endingStarted)
            return;

        playerInZone = false;

        if (flashRoutine != null)
        {
            StopCoroutine(flashRoutine);
            flashRoutine = null;
        }

        if (redFlash != null)
            redFlash.alpha = 0f;
        if (redFlashAudio != null)
        {
            redFlashAudio.Stop();
        }
    }

    void Update()
    {
        if (!playerInZone || endingStarted)
            return;

        Vector3 lookDirection = playerCamera.transform.forward;
        lookDirection.y = 0f;
        lookDirection.Normalize();

        float angle = Vector3.Angle(
            entryDirection,
            lookDirection
        );

        if (angle >= lookBehindAngle)
        {
            endingStarted = true;
            if (stomachGrowlAudio != null)
                stomachGrowlAudio.Stop();

            StartCoroutine(PlayEnding());
        }
    }

    IEnumerator FlashRed()
    {
        float flashTime = 0f;

        while (true)
        {
            flashTime += Time.deltaTime * flashSpeed;

            float pulse = (Mathf.Sin(flashTime) + 1f) * 0.5f;

            if (redFlash != null)
                redFlash.alpha = pulse * flashAlpha;

            yield return null;
        }
    }

    IEnumerator FadeInStaringAudio()
    {
        float targetVolume = staringAudio.volume;
        staringAudio.volume = 0f;
        staringAudio.Play();

        float time = 0f;
        float fadeDuration = 2f;

        while (time < fadeDuration)
        {
            time += Time.deltaTime;

            staringAudio.volume = Mathf.Lerp(
                0f,
                targetVolume,
                time / fadeDuration
            );

            yield return null;
        }

        staringAudio.volume = targetVolume;
    }
    IEnumerator ShowEndingCredits()
    {
        // Stop the previous ending sounds.
        if (redFlashAudio != null)
            redFlashAudio.Stop();

        if (staringAudio != null)
            staringAudio.Stop();

        if (screamAudio != null)
            screamAudio.Stop();

        // Fade the screen to black.
        float time = 0f;

        while (time < blackFadeDuration)
        {
            time += Time.deltaTime;

            float progress = Mathf.Clamp01(
                time / blackFadeDuration
            );

            blackScreen.alpha = Mathf.Lerp(0f, 1f, progress);

            yield return null;
        }

        blackScreen.alpha = 1f;

        // Wait two seconds in complete darkness.
        yield return new WaitForSeconds(screamDelay);

        // Play the final scream.
        if (finalScream != null && finalScream.clip != null)
        {
            finalScream.loop = false;
            float screamVolume = finalScream.volume;
            finalScream.Play();

            // Fade the scream during its final seconds.
            float fadeDuration = Mathf.Min(
                finalScreamFadeDuration,
                finalScream.clip.length
            );
            float fadeStartTime = finalScream.clip.length - fadeDuration;

            while (finalScream.isPlaying && finalScream.time < fadeStartTime)
            {
                yield return null;
            }

            float fadeTime = 0f;
            while (finalScream.isPlaying && fadeTime < fadeDuration)
            {
                fadeTime += Time.deltaTime;
                finalScream.volume = Mathf.Lerp(
                    screamVolume,
                    0f,
                    fadeTime / fadeDuration
                );
                yield return null;
            }

            finalScream.volume = 0f;
            finalScream.Stop();
            finalScream.volume = screamVolume;
        }

        // Pause in complete silence.
        yield return new WaitForSeconds(pauseAfterScream);

        // Start the credits music.
        if (creditsMusic != null)
        {
            creditsMusic.Play();
        }

        // Prepare the scrolling text.
        creditsContent.gameObject.SetActive(true);

        Canvas.ForceUpdateCanvases();

        float screenHeight = creditsViewport.rect.height;
        float contentHeight = creditsContent.rect.height;

        float startY = -(screenHeight + contentHeight) * 0.5f;
        float endY = (screenHeight + contentHeight) * 0.5f;

        creditsContent.anchoredPosition =
            new Vector2(0f, startY);

        time = 0f;

        // Scroll the credits upward.
        while (time < creditsScrollDuration)
        {
            time += Time.deltaTime;

            float progress = Mathf.Clamp01(
                time / creditsScrollDuration
            );

            float y = Mathf.Lerp(startY, endY, progress);

            creditsContent.anchoredPosition =
                new Vector2(0f, y);

            yield return null;
        }

        // Keep the screen black when credits finish.
        creditsContent.gameObject.SetActive(false);

        Debug.Log("Credits finished");
        SceneManager.LoadScene("MainMenu");
    }

    IEnumerator PlayEnding()
    {
        // Stop normal player and camera movement.
        if (playerController != null)
            playerController.enabled = false;

        if (headBob != null)
            headBob.enabled = false;

        if (mouseLook != null)
            mouseLook.enabled = false;

        if (playerVisionDistortion != null)
            playerVisionDistortion.enabled = false;

        if (hungerZone != null)
            hungerZone.enabled = false;

        if (playerTorch != null)
            playerTorch.HideForEnding();

        // Reveal the Wendigo.
        Vector3 facingDirection = playerCamera.transform.forward;
        facingDirection.y = 0f;
        if (facingDirection.sqrMagnitude < 0.001f)
            facingDirection = player.forward;
        facingDirection.Normalize();

        Vector3 spawnPosition = player.position
            + facingDirection * spawnDistance;

        spawnPosition.y = player.position.y + spawnHeightOffset;

        Vector3 faceDirection = player.position - spawnPosition;
        faceDirection.y = 0f;

        Quaternion rigRotation = Quaternion.LookRotation(
            faceDirection,
            Vector3.up
        );

        // Move the complete rig from its ground-level origin. The Wendigo
        // model's local position offsets its mesh upward from that origin.
        Transform rigRoot = wendigoModel.transform.parent != null
            ? wendigoModel.transform.parent
            : wendigoModel.transform;
        rigRoot.rotation = rigRotation;
        rigRoot.position = spawnPosition;

        wendigoModel.SetActive(true);

        if (mouthBreath != null)
            mouthBreath.Play();

        if (screamAudio != null)
            screamAudio.Play();

        Transform cam = playerCamera.transform;

        Vector3 startPosition = cam.position;
        playerCamera.fieldOfView = jumpscareFieldOfView;

        // Frantic camera movement during the scream.
        float time = 0f;

        while (time < shakeDuration)
        {
            time += Time.deltaTime;

            float progress = Mathf.Clamp01(time / shakeDuration);
            float strength = 1f - progress * progress;

            float shakeTime = time * shakeFrequency;
            Vector3 direction = faceTarget.position
                - startPosition;

            Quaternion targetRotation =
                Quaternion.LookRotation(direction);

            Vector3 shakeRotationOffset = new Vector3(
                Mathf.PerlinNoise(shakeTime, 11f) * 2f - 1f,
                Mathf.PerlinNoise(11f, shakeTime) * 2f - 1f,
                Mathf.PerlinNoise(shakeTime, 21f) * 2f - 1f
            ) * shakeRotation * strength;

            // Keep the player camera fixed through the scare and pause. Only
            // its rotation shakes, avoiding a push-in followed by a pull-back.
            cam.position = startPosition;

            cam.rotation = targetRotation *
                Quaternion.Euler(shakeRotationOffset);

            yield return null;
        }

        
        // Settle the rotation while keeping the same framing position.
        time = 0f;

        Quaternion settleStartRotation = cam.rotation;

        Quaternion settleTargetRotation = Quaternion.LookRotation(
            faceTarget.position - startPosition,
            Vector3.up
        );

        while (time < settleDuration)
        {
            time += Time.deltaTime;

            float progress = Mathf.Clamp01(
                time / settleDuration
            );

            progress = Mathf.SmoothStep(0f, 1f, progress);

            cam.position = startPosition;

            cam.rotation = Quaternion.Slerp(
                settleStartRotation,
                settleTargetRotation,
                progress
            );

            yield return null;
        }

        cam.SetPositionAndRotation(
            startPosition,
            settleTargetRotation
        );

        // Pull back after the close-up so the pause can show the Wendigo's
        // full body. Widen the lens as the camera moves to preserve context.
        Vector3 awayFromWendigo = startPosition - rigRoot.position;
        awayFromWendigo.y = 0f;
        if (awayFromWendigo.sqrMagnitude < 0.001f)
            awayFromWendigo = -facingDirection;
        awayFromWendigo.Normalize();

        Vector3 pausePosition = startPosition
            + awayFromWendigo * pausePullbackDistance;
        Quaternion pauseRotation = Quaternion.LookRotation(
            faceTarget.position - pausePosition,
            Vector3.up
        );

        Quaternion pullbackStartRotation = cam.rotation;
        time = 0f;
        while (time < pauseMoveDuration)
        {
            time += Time.deltaTime;
            float progress = Mathf.Clamp01(time / pauseMoveDuration);
            progress = Mathf.SmoothStep(0f, 1f, progress);

            cam.position = Vector3.Lerp(startPosition, pausePosition, progress);
            cam.rotation = Quaternion.Slerp(
                pullbackStartRotation,
                pauseRotation,
                progress
            );
            playerCamera.fieldOfView = Mathf.Lerp(
                jumpscareFieldOfView,
                pauseFieldOfView,
                progress
            );
            yield return null;
        }

        cam.SetPositionAndRotation(pausePosition, pauseRotation);
        playerCamera.fieldOfView = pauseFieldOfView;

        // Stop the red flashing.
        if (flashRoutine != null)
        {
            StopCoroutine(flashRoutine);
            flashRoutine = null;
        }

        if (redFlash != null)
            redFlash.alpha = 0f;
        
        // Begin creepy background audio while the Wendigo stares.
        if (staringAudio != null)
        {
            StartCoroutine(FadeInStaringAudio());
        }

        yield return new WaitForSeconds(starePause);

        // Move the camera into the Wendigo's eyes.
        
        // Slowly orbit around the Wendigo's head.
        time = 0f;

        Vector3 center = faceTarget.position;
        Vector3 startingOffset = cam.position - center;

        while (time < orbitDuration)
        {
            time += Time.deltaTime;

            float progress = Mathf.Clamp01(time / orbitDuration);
            progress = Mathf.SmoothStep(0f, 1f, progress);

            float angle = Mathf.Lerp(0f, orbitAngle, progress);

            Quaternion orbitRotation =
                Quaternion.AngleAxis(angle, Vector3.up);

            cam.position = center + orbitRotation * startingOffset;

            Vector3 lookDirection = center - cam.position;

            cam.rotation = Quaternion.LookRotation(
                lookDirection, Vector3.up
            );

            yield return null;
        }

        // Continue directly from the orbit into the Wendigo's eyes.
        Vector3 eyeStartPosition = cam.position;
        Quaternion eyeStartRotation = cam.rotation;
        Vector3 eyeForward = Vector3.ProjectOnPlane(
            eyeViewPoint.forward,
            Vector3.up
        );
        if (eyeForward.sqrMagnitude < 0.001f)
            eyeForward = faceDirection;
        Quaternion eyeTargetRotation = Quaternion.LookRotation(
            eyeForward.normalized,
            Vector3.up
        );

        time = 0f;

        while (time < revealDuration)
        {
            time += Time.deltaTime;

            float progress = Mathf.Clamp01(time / revealDuration);
            progress = Mathf.SmoothStep(0f, 1f, progress);

            cam.position = Vector3.Lerp(
                eyeStartPosition,
                eyeViewPoint.position,
                progress
            );

            cam.rotation = Quaternion.Slerp(
                eyeStartRotation,
                eyeTargetRotation,
                progress
            );

            yield return null;
        }

        cam.SetPositionAndRotation(
            eyeViewPoint.position,
            eyeTargetRotation
        );

        // The arms are a single unrigged model, so rotate their camera-child
        // transform into the raised pose as the torch holder swings up.
        yield return StartCoroutine(RaiseWendigoArms());

        // Hold the monster's point of view briefly before the fade.
        yield return new WaitForSeconds(monsterViewPause);

        // Stop the red screen sound at the end.
        if (redFlashAudio != null)
        {
            redFlashAudio.Stop();
        }

        // Transition to the black screen and credits.
        yield return StartCoroutine(ShowEndingCredits());

        Debug.Log("Wendigo ending complete");
    }

    IEnumerator RaiseWendigoArms()
    {
        if (wendigoArms == null)
            yield break;

        wendigoArms.gameObject.SetActive(true);
        Vector3 startPosition = wendigoArms.localPosition;
        Quaternion startRotation = Quaternion.Euler(
            armsStartingLocalEulerAngles
        );
        Quaternion raisedRotation = Quaternion.Euler(armsRaisedLocalEulerAngles);
        wendigoArms.localRotation = startRotation;
        float duration = Mathf.Max(armsRaiseDuration, 0.001f);
        float time = 0f;

        while (time < duration)
        {
            time += Time.deltaTime;
            float progress = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(time / duration));
            wendigoArms.localPosition = Vector3.Lerp(
                startPosition,
                armsRaisedLocalPosition,
                progress
            );
            wendigoArms.localRotation = Quaternion.Slerp(
                startRotation,
                raisedRotation,
                progress
            );
            yield return null;
        }

        wendigoArms.localPosition = armsRaisedLocalPosition;
        wendigoArms.localRotation = raisedRotation;
    }
    
}

