
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

[RequireComponent(typeof(CharacterController))]
public class PlayerController : MonoBehaviour
{
    [Header("Movement")]
    public float moveSpeed = 5f;
    public float gravity = -9.81f;

    [Header("Sprint and Stamina")]
    public float sprintSpeedMultiplier = 1.6f;
    public float maximumStamina = 5f;
    public float staminaDrainPerSecond = 1f;
    public float staminaRecoveryPerSecond = 1.25f;

    [Header("Mouse Look")]
    public float mouseSensitivity = 0.1f;
    public Transform playerCamera;

    [Header("Hunger Movement")]
    [Range(0.1f, 1f)]
    public float hungerSpeedMultiplier = 1f;

    private CharacterController controller;
    private float xRotation = 0f;
    private float verticalVelocity = 0f;
    private float currentStamina;
    private bool sprintExhausted;
    private GameObject staminaHud;
    private Image staminaFill;

    // Used by the head bob script.
    public float HorizontalSpeed { get; private set; }
    public float CurrentStamina => currentStamina;
    public bool IsSprinting { get; private set; }

    void Start()
    {
        controller = GetComponent<CharacterController>();
        currentStamina = maximumStamina;
        CreateStaminaHud();
        UpdateStaminaHud();

        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
    }

    void Update()
    {
        if (Keyboard.current == null)
            return;

        // WASD movement.
        float x = 0f;
        float z = 0f;

        if (Keyboard.current.aKey.isPressed) x -= 1f;
        if (Keyboard.current.dKey.isPressed) x += 1f;
        if (Keyboard.current.wKey.isPressed) z += 1f;
        if (Keyboard.current.sKey.isPressed) z -= 1f;

        // Prevent faster diagonal movement.
        Vector3 input = Vector3.ClampMagnitude(
            new Vector3(x, 0f, z), 1f
        );

        bool sprintHeld = Keyboard.current.leftShiftKey.isPressed
            || Keyboard.current.rightShiftKey.isPressed;
        bool isMoving = input.sqrMagnitude > 0f;
        IsSprinting = sprintHeld
            && isMoving
            && !sprintExhausted
            && currentStamina > 0f;

        if (IsSprinting)
        {
            currentStamina = Mathf.Max(
                0f,
                currentStamina - staminaDrainPerSecond * Time.deltaTime
            );

            if (currentStamina <= 0f)
            {
                sprintExhausted = true;
                IsSprinting = false;
            }
        }
        else
        {
            if (!sprintHeld)
                sprintExhausted = false;

            if (!(sprintExhausted && sprintHeld))
            {
                currentStamina = Mathf.Min(
                    maximumStamina,
                    currentStamina + staminaRecoveryPerSecond * Time.deltaTime
                );
            }
        }

        UpdateStaminaHud();

        Vector3 horizontalMove =
            transform.TransformDirection(input) * moveSpeed
            * (IsSprinting ? sprintSpeedMultiplier : 1f);

        // Apply gravity.
        if (controller.isGrounded && verticalVelocity < 0f)
            verticalVelocity = -2f;

        verticalVelocity += gravity * Time.deltaTime;

        Vector3 movement =
        horizontalMove * hungerSpeedMultiplier;

        // Add gravity back into the movement.
        movement.y = verticalVelocity;

        // One CharacterController.Move call per frame.
        controller.Move(movement * Time.deltaTime);

        HorizontalSpeed = new Vector3(
            controller.velocity.x,
            0f,
            controller.velocity.z
        ).magnitude;

        // Mouse look.
        if (Mouse.current != null && playerCamera != null)
        {
            Vector2 mouseDelta = Mouse.current.delta.ReadValue();

            float mouseX = mouseDelta.x * mouseSensitivity;
            float mouseY = mouseDelta.y * mouseSensitivity;

            xRotation -= mouseY;
            xRotation = Mathf.Clamp(xRotation, -90f, 90f);

            playerCamera.localRotation =
                Quaternion.Euler(xRotation, 0f, 0f);

            transform.Rotate(Vector3.up * mouseX);
        }
    }

    void OnDisable()
    {
        if (staminaHud != null)
            staminaHud.SetActive(false);
    }

    void OnEnable()
    {
        if (staminaHud != null)
            staminaHud.SetActive(true);
    }

    void CreateStaminaHud()
    {
        staminaHud = new GameObject("Stamina HUD");
        Canvas canvas = staminaHud.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 10;

        CanvasScaler scaler = staminaHud.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        RectTransform barBackground = CreateHudImage(
            "Stamina Bar Background",
            staminaHud.transform,
            new Vector2(0.5f, 0f),
            new Vector2(0.5f, 0f),
            new Vector2(0f, 42f),
            new Vector2(320f, 22f),
            new Color(0.025f, 0.02f, 0.018f, 0.95f)
        );

        RectTransform fillTransform = CreateHudImage(
            "Stamina Bar Fill",
            barBackground,
            Vector2.zero,
            Vector2.one,
            Vector2.zero,
            Vector2.zero,
            new Color(0.35f, 0.85f, 0.42f, 1f)
        );
        fillTransform.offsetMin = new Vector2(2f, 2f);
        fillTransform.offsetMax = new Vector2(-2f, -2f);

        staminaFill = fillTransform.GetComponent<Image>();
        staminaFill.type = Image.Type.Filled;
        staminaFill.fillMethod = Image.FillMethod.Horizontal;
        staminaFill.fillOrigin = (int)Image.OriginHorizontal.Left;
    }

    RectTransform CreateHudImage(
        string objectName,
        Transform parent,
        Vector2 anchorMin,
        Vector2 anchorMax,
        Vector2 anchoredPosition,
        Vector2 size,
        Color color
    )
    {
        GameObject imageObject = new GameObject(
            objectName,
            typeof(RectTransform),
            typeof(CanvasRenderer),
            typeof(Image)
        );
        imageObject.transform.SetParent(parent, false);

        RectTransform rectTransform = imageObject.GetComponent<RectTransform>();
        rectTransform.anchorMin = anchorMin;
        rectTransform.anchorMax = anchorMax;
        rectTransform.pivot = new Vector2(0.5f, 0.5f);
        rectTransform.anchoredPosition = anchoredPosition;
        rectTransform.sizeDelta = size;

        Image image = imageObject.GetComponent<Image>();
        image.sprite = Resources.GetBuiltinResource<Sprite>("UI/Skin/UISprite.psd");
        if (image.sprite == null)
        {
            image.sprite = Sprite.Create(
                Texture2D.whiteTexture,
                new Rect(0f, 0f, 1f, 1f),
                new Vector2(0.5f, 0.5f)
            );
        }
        image.color = color;
        image.raycastTarget = false;

        return rectTransform;
    }

    void UpdateStaminaHud()
    {
        if (staminaFill == null)
            return;

        float staminaPercent = maximumStamina > 0f
            ? Mathf.Clamp01(currentStamina / maximumStamina)
            : 0f;
        staminaFill.fillAmount = staminaPercent;
        staminaFill.color = Color.Lerp(
            new Color(0.95f, 0.22f, 0.16f, 1f),
            new Color(0.35f, 0.9f, 0.42f, 1f),
            staminaPercent
        );

        if (staminaHud != null)
            staminaHud.SetActive(staminaPercent < 1f);
    }
}
