using UnityEngine;
using UnityEngine.UI;
using UnityEngine.InputSystem;

public class UIManager : MonoBehaviour
{
    // Global access point for other scripts (modular-friendly design)
    public static UIManager Instance { get; private set; }

    public bool IsPaused => _pauseMenuPanel != null && _pauseMenuPanel.activeSelf;

    [Header("References")]
    [SerializeField] private PlayerMovement playerMovement;
    [SerializeField] private PlayerCamera playerCamera;

    [Header("HUD Settings")]
    [SerializeField] private bool enableCrosshair = true;
    [SerializeField] private Color crosshairColor = new Color(1f, 1f, 1f, 0.8f);
    [SerializeField] private Vector2 crosshairSize = new Vector2(6f, 6f);
    
    [SerializeField] private Color staminaBarColor = new Color(0.2f, 0.8f, 0.4f, 0.8f);
    [SerializeField] private Color staminaBarBgColor = new Color(0.1f, 0.1f, 0.1f, 0.5f);
    [SerializeField] private Vector2 staminaBarSize = new Vector2(200f, 12f);
    [SerializeField] private Vector2 staminaBarOffset = new Vector2(0f, 60f);
    [SerializeField] private bool fadeStaminaWhenFull = true;

    [Header("Debug")]
    [SerializeField] private bool debugMode = true;

    // UI Roots
    private Canvas _mainCanvas;
    private GameObject _hudPanel;
    private GameObject _pauseMenuPanel;
    private GameObject _settingsContainer;

    // Dynamic HUD components
    private Image _crosshair;
    private RectTransform _staminaBarBg;
    private Image _staminaBarFill;
    private CanvasGroup _staminaCanvasGroup;

    // Dynamic Settings components
    private Slider _fovSlider;
    private Text _fovValueText;
    private Slider _sensitivitySlider;
    private Text _sensitivityValueText;
    private Slider _volumeSlider;
    private Text _volumeValueText;
    private Slider _headBobIntensitySlider;
    private Text _headBobIntensityValueText;
    private Slider _fovSpeedSlider;
    private Text _fovSpeedValueText;
    private Slider _crosshairSizeSlider;
    private Text _crosshairSizeValueText;
    private Slider _crosshairOpacitySlider;
    private Text _crosshairOpacityValueText;
    private Toggle _bobbingToggle;
    private Toggle _invertYToggle;

    // Default values for Reset to Default
    private const float DEFAULT_FOV = 60f;
    private const float DEFAULT_SENSITIVITY = 2.0f;
    private const float DEFAULT_HEAD_BOB_INTENSITY = 1.0f;
    private const float DEFAULT_FOV_SPEED = 8f;
    private const bool DEFAULT_INVERT_Y = false;
    private const float DEFAULT_MASTER_VOLUME = 1.0f;
    private const float DEFAULT_CROSSHAIR_SIZE = 6f;
    private const float DEFAULT_CROSSHAIR_OPACITY = 0.8f;
    private const bool DEFAULT_ENABLE_BOBBING = true;

    private void Awake()
    {
        // Setup Singleton
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
        DontDestroyOnLoad(gameObject);

        // Auto-detect player movement if not assigned
        if (playerMovement == null)
        {
            playerMovement = FindFirstObjectByType<PlayerMovement>();
        }

        // Auto-detect player camera if not assigned
        if (playerCamera == null)
        {
            playerCamera = FindFirstObjectByType<PlayerCamera>();
        }

        // Initialize UI panels
        InitializeCanvas();
        CreateHUD();
        CreatePauseMenu();
    }

    private void InitializeCanvas()
    {
        if (debugMode) Debug.Log("[UIManager] InitializeCanvas() - Creating MainCanvas");

        // Setup EventSystem dynamically if not present to enable UI interactions (clicks, drags)
        if (FindFirstObjectByType<UnityEngine.EventSystems.EventSystem>() == null)
        {
            GameObject eventSystemObj = new GameObject("EventSystem");
            eventSystemObj.AddComponent<UnityEngine.EventSystems.EventSystem>();
            eventSystemObj.AddComponent<UnityEngine.InputSystem.UI.InputSystemUIInputModule>();
        }

        GameObject canvasObj = new GameObject("MainCanvas");
        _mainCanvas = canvasObj.AddComponent<Canvas>();
        _mainCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
        CanvasScaler scaler = canvasObj.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;
        canvasObj.AddComponent<GraphicRaycaster>();
        canvasObj.transform.SetParent(transform);

        if (debugMode) Debug.Log($"[UIManager] MainCanvas created, parented to {transform.name}. Canvas renderMode: {_mainCanvas.renderMode}");

        // Create HUD panel root
        _hudPanel = new GameObject("HUDPanel", typeof(RectTransform));
        _hudPanel.transform.SetParent(_mainCanvas.transform, false);
        RectTransform hudRect = _hudPanel.GetComponent<RectTransform>();
        hudRect.anchorMin = Vector2.zero;
        hudRect.anchorMax = Vector2.one;
        hudRect.sizeDelta = Vector2.zero;

        if (debugMode) Debug.Log($"[UIManager] HUDPanel created, parent: {_hudPanel.transform.parent?.name}");
    }

    private void CreateHUD()
    {
        if (_mainCanvas == null || _hudPanel == null)
        {
            if (debugMode) Debug.LogWarning("[UIManager] CreateHUD() - _mainCanvas or _hudPanel was null, reinitializing canvas");
            InitializeCanvas();
            if (_mainCanvas == null || _hudPanel == null)
            {
                Debug.LogError("[UIManager] CreateHUD() - Failed to reinitialize canvas!");
                return;
            }
        }

        // 1. Setup Crosshair
        if (enableCrosshair)
        {
            GameObject crosshairObj = new GameObject("Crosshair", typeof(RectTransform));
            crosshairObj.transform.SetParent(_hudPanel.transform, false);
            _crosshair = crosshairObj.AddComponent<Image>();
            _crosshair.color = crosshairColor;

            Texture2D dotTex = new Texture2D(1, 1);
            dotTex.SetPixel(0, 0, Color.white);
            dotTex.Apply();
            _crosshair.sprite = Sprite.Create(dotTex, new Rect(0, 0, 1, 1), new Vector2(0.5f, 0.5f));

            RectTransform crosshairRect = crosshairObj.GetComponent<RectTransform>();
            crosshairRect.sizeDelta = crosshairSize;
            crosshairRect.anchorMin = new Vector2(0.5f, 0.5f);
            crosshairRect.anchorMax = new Vector2(0.5f, 0.5f);
            crosshairRect.pivot = new Vector2(0.5f, 0.5f);
            crosshairRect.anchoredPosition = Vector2.zero;
        }

        // 2. Setup Stamina Bar Background
        GameObject staminaBgObj = new GameObject("StaminaBarBackground", typeof(RectTransform));
        staminaBgObj.transform.SetParent(_hudPanel.transform, false);
        Image bgImg = staminaBgObj.AddComponent<Image>();
        bgImg.color = staminaBarBgColor;

        Texture2D barTex = new Texture2D(1, 1);
        barTex.SetPixel(0, 0, Color.white);
        barTex.Apply();
        bgImg.sprite = Sprite.Create(barTex, new Rect(0, 0, 1, 1), new Vector2(0.5f, 0.5f));

        _staminaBarBg = staminaBgObj.GetComponent<RectTransform>();
        _staminaBarBg.sizeDelta = staminaBarSize;
        _staminaBarBg.anchorMin = new Vector2(0.5f, 0f);
        _staminaBarBg.anchorMax = new Vector2(0.5f, 0f);
        _staminaBarBg.pivot = new Vector2(0.5f, 0f);
        _staminaBarBg.anchoredPosition = staminaBarOffset;

        _staminaCanvasGroup = staminaBgObj.AddComponent<CanvasGroup>();

        // 3. Setup Stamina Bar Fill
        GameObject staminaFillObj = new GameObject("StaminaBarFill", typeof(RectTransform));
        staminaFillObj.transform.SetParent(staminaBgObj.transform, false);
        _staminaBarFill = staminaFillObj.AddComponent<Image>();
        _staminaBarFill.color = staminaBarColor;
        _staminaBarFill.type = Image.Type.Filled;
        _staminaBarFill.fillMethod = Image.FillMethod.Horizontal;
        _staminaBarFill.fillOrigin = (int)Image.OriginHorizontal.Left;
        _staminaBarFill.sprite = Sprite.Create(barTex, new Rect(0, 0, 1, 1), new Vector2(0.5f, 0.5f));

        RectTransform fillRect = staminaFillObj.GetComponent<RectTransform>();
        fillRect.anchorMin = Vector2.zero;
        fillRect.anchorMax = Vector2.one;
        fillRect.pivot = new Vector2(0f, 0.5f);
        fillRect.sizeDelta = Vector2.zero;
        fillRect.anchoredPosition = Vector2.zero;
    }

    private void CreatePauseMenu()
    {
        if (_mainCanvas == null)
        {
            if (debugMode) Debug.LogWarning("[UIManager] CreatePauseMenu() - _mainCanvas is null, reinitializing");
            InitializeCanvas();
            if (_mainCanvas == null)
            {
                Debug.LogError("[UIManager] CreatePauseMenu() - Failed to reinitialize canvas!");
                return;
            }
        }

        _pauseMenuPanel = new GameObject("PauseMenuPanel", typeof(RectTransform));
        if (debugMode) Debug.Log($"[UIManager] Parenting PauseMenuPanel to {_mainCanvas.transform.name}");
        _pauseMenuPanel.transform.SetParent(_mainCanvas.transform, false);
        if (debugMode) Debug.Log($"[UIManager] PauseMenuPanel parent after SetParent: {_pauseMenuPanel.transform.parent?.name}");
        RectTransform pmRect = _pauseMenuPanel.GetComponent<RectTransform>();
        pmRect.anchorMin = Vector2.zero;
        pmRect.anchorMax = Vector2.one;
        pmRect.sizeDelta = Vector2.zero;

        // Dark tint overlay
        Image pmBg = _pauseMenuPanel.AddComponent<Image>();
        pmBg.color = new Color(0f, 0f, 0f, 0.7f);

        // 1. Pause Title (Top)
        GameObject titleObj = new GameObject("PauseTitle", typeof(RectTransform));
        titleObj.transform.SetParent(_pauseMenuPanel.transform, false);
        Text titleText = titleObj.AddComponent<Text>();
        titleText.text = "SETTINGS & PAUSED";
        titleText.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        titleText.fontSize = 44;
        titleText.alignment = TextAnchor.MiddleCenter;
        titleText.color = Color.white;

        RectTransform titleRect = titleObj.GetComponent<RectTransform>();
        titleRect.sizeDelta = new Vector2(400f, 60f);
        titleRect.anchorMin = new Vector2(0.5f, 0.85f);
        titleRect.anchorMax = new Vector2(0.5f, 0.85f);
        titleRect.pivot = new Vector2(0.5f, 0.5f);
        titleRect.anchoredPosition = Vector2.zero;

        // 2. Settings Container (Center - 2 Columns)
        _settingsContainer = new GameObject("SettingsContainer", typeof(RectTransform));
        _settingsContainer.transform.SetParent(_pauseMenuPanel.transform, false);
        RectTransform scRect = _settingsContainer.GetComponent<RectTransform>();
        scRect.sizeDelta = new Vector2(640f, 320f);
        scRect.anchorMin = new Vector2(0.5f, 0.5f);
        scRect.anchorMax = new Vector2(0.5f, 0.5f);
        scRect.pivot = new Vector2(0.5f, 0.5f);
        scRect.anchoredPosition = Vector2.zero;

        // LEFT COLUMN (Camera & Physics) - x = -160f
        GameObject leftColObj = new GameObject("LeftColumn", typeof(RectTransform));
        Transform leftCol = leftColObj.transform;
        leftCol.SetParent(_settingsContainer.transform, false);
        RectTransform lcRect = leftColObj.GetComponent<RectTransform>();
        lcRect.anchorMin = new Vector2(0.5f, 0.5f);
        lcRect.anchorMax = new Vector2(0.5f, 0.5f);
        lcRect.pivot = new Vector2(0.5f, 0.5f);
        lcRect.sizeDelta = new Vector2(300f, 320f);
        lcRect.anchoredPosition = new Vector2(-160f, 0f);

        // LEFT 1: FOV
        CreateLabel(leftCol, "Field of View", 130f);
        _fovSlider = CreateDynamicSlider(leftCol, "FOVSlider", 40f, 100f, out _fovValueText);
        _fovSlider.GetComponent<RectTransform>().anchoredPosition = new Vector2(-15f, 110f);
        _fovSlider.onValueChanged.AddListener(value =>
        {
            if (playerCamera != null) playerCamera.BaseFOV = value;
            UpdateFOVText(value);
        });

        // LEFT 2: Sensitivity
        CreateLabel(leftCol, "Mouse Sensitivity", 65f);
        _sensitivitySlider = CreateDynamicSlider(leftCol, "SensSlider", 0.2f, 5.0f, out _sensitivityValueText);
        _sensitivitySlider.wholeNumbers = false;
        _sensitivitySlider.GetComponent<RectTransform>().anchoredPosition = new Vector2(-15f, 45f);
        _sensitivitySlider.onValueChanged.AddListener(value =>
        {
            if (playerCamera != null) playerCamera.LookSensitivity = value;
            _sensitivityValueText.text = value.ToString("F1");
        });

        // LEFT 3: Head Bob Intensity
        CreateLabel(leftCol, "Head Bob Intensity", 0f);
        _headBobIntensitySlider = CreateDynamicSlider(leftCol, "HeadBobSlider", 0.0f, 2.0f, out _headBobIntensityValueText);
        _headBobIntensitySlider.wholeNumbers = false;
        _headBobIntensitySlider.GetComponent<RectTransform>().anchoredPosition = new Vector2(-15f, -20f);
        _headBobIntensitySlider.onValueChanged.AddListener(value =>
        {
            if (playerCamera != null) playerCamera.HeadBobIntensity = value;
            _headBobIntensityValueText.text = value.ToString("F1");
        });

        // LEFT 4: FOV Speed
        CreateLabel(leftCol, "FOV Speed", -65f);
        _fovSpeedSlider = CreateDynamicSlider(leftCol, "FOVSlider", 2.0f, 20.0f, out _fovSpeedValueText);
        _fovSpeedSlider.wholeNumbers = true;
        _fovSpeedSlider.GetComponent<RectTransform>().anchoredPosition = new Vector2(-15f, -85f);
        _fovSpeedSlider.onValueChanged.AddListener(value =>
        {
            if (playerCamera != null) playerCamera.FOVLerpSpeed = value;
            _fovSpeedValueText.text = value.ToString();
        });

        // LEFT 5: Invert Y Toggle
        _invertYToggle = CreateDynamicToggle(leftCol, "InvertYToggle", "Invert Mouse Y");
        _invertYToggle.GetComponent<RectTransform>().anchoredPosition = new Vector2(0f, -135f);
        _invertYToggle.onValueChanged.AddListener(value =>
        {
            if (playerCamera != null) playerCamera.InvertY = value;
        });


        // RIGHT COLUMN (System & HUD) - x = 160f
        GameObject rightColObj = new GameObject("RightColumn", typeof(RectTransform));
        Transform rightCol = rightColObj.transform;
        rightCol.SetParent(_settingsContainer.transform, false);
        RectTransform rcRect = rightColObj.GetComponent<RectTransform>();
        rcRect.anchorMin = new Vector2(0.5f, 0.5f);
        rcRect.anchorMax = new Vector2(0.5f, 0.5f);
        rcRect.pivot = new Vector2(0.5f, 0.5f);
        rcRect.sizeDelta = new Vector2(300f, 320f);
        rcRect.anchoredPosition = new Vector2(160f, 0f);

        // RIGHT 1: Master Volume
        CreateLabel(rightCol, "Master Volume", 130f);
        _volumeSlider = CreateDynamicSlider(rightCol, "VolSlider", 0.0f, 1.0f, out _volumeValueText);
        _volumeSlider.wholeNumbers = false;
        _volumeSlider.GetComponent<RectTransform>().anchoredPosition = new Vector2(-15f, 110f);
        _volumeSlider.onValueChanged.AddListener(value =>
        {
            AudioListener.volume = value;
            _volumeValueText.text = Mathf.RoundToInt(value * 100f) + "%";
        });

        // RIGHT 2: Crosshair Size
        CreateLabel(rightCol, "Crosshair Size", 65f);
        _crosshairSizeSlider = CreateDynamicSlider(rightCol, "CrosshairSizeSlider", 2f, 20f, out _crosshairSizeValueText);
        _crosshairSizeSlider.GetComponent<RectTransform>().anchoredPosition = new Vector2(-15f, 45f);
        _crosshairSizeSlider.onValueChanged.AddListener(value =>
        {
            UpdateCrosshairSize(value);
            _crosshairSizeValueText.text = value.ToString();
        });

        // RIGHT 3: Crosshair Opacity
        CreateLabel(rightCol, "Crosshair Opacity", 0f);
        _crosshairOpacitySlider = CreateDynamicSlider(rightCol, "CrosshairOpacitySlider", 0.0f, 1.0f, out _crosshairOpacityValueText);
        _crosshairOpacitySlider.wholeNumbers = false;
        _crosshairOpacitySlider.GetComponent<RectTransform>().anchoredPosition = new Vector2(-15f, -20f);
        _crosshairOpacitySlider.onValueChanged.AddListener(value =>
        {
            UpdateCrosshairOpacity(value);
            _crosshairOpacityValueText.text = Mathf.RoundToInt(value * 100f) + "%";
        });

        // RIGHT 4: Head Bobbing Toggle
        _bobbingToggle = CreateDynamicToggle(rightCol, "BobbingToggle", "Enable Head Bobbing");
        _bobbingToggle.GetComponent<RectTransform>().anchoredPosition = new Vector2(0f, -85f);
        _bobbingToggle.onValueChanged.AddListener(value =>
        {
            if (playerCamera != null) playerCamera.EnableHeadBob = value;
        });


        // 3. Resume Button (Bottom)
        GameObject btnObj = new GameObject("ResumeButton", typeof(RectTransform));
        btnObj.transform.SetParent(_pauseMenuPanel.transform, false);
        Button btn = btnObj.AddComponent<Button>();
        Image btnImg = btnObj.AddComponent<Image>();
        btnImg.color = new Color(0.2f, 0.8f, 0.4f, 0.8f);

        Texture2D btnTex = new Texture2D(1, 1);
        btnTex.SetPixel(0, 0, Color.white);
        btnTex.Apply();
        btnImg.sprite = Sprite.Create(btnTex, new Rect(0, 0, 1, 1), new Vector2(0.5f, 0.5f));

        RectTransform btnRect = btnObj.GetComponent<RectTransform>();
        btnRect.sizeDelta = new Vector2(220f, 45f);
        btnRect.anchorMin = new Vector2(0.5f, 0.12f);
        btnRect.anchorMax = new Vector2(0.5f, 0.12f);
        btnRect.pivot = new Vector2(0.5f, 0.5f);
        btnRect.anchoredPosition = Vector2.zero;

        GameObject btnTextObj = new GameObject("Text", typeof(RectTransform));
        btnTextObj.transform.SetParent(btnObj.transform, false);
        Text btnText = btnTextObj.AddComponent<Text>();
        btnText.text = "RESUME GAME";
        btnText.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        btnText.fontSize = 16;
        btnText.alignment = TextAnchor.MiddleCenter;
        btnText.color = Color.white;

        RectTransform btnTextRect = btnTextObj.GetComponent<RectTransform>();
        btnTextRect.anchorMin = Vector2.zero;
        btnTextRect.anchorMax = Vector2.one;
        btnTextRect.sizeDelta = Vector2.zero;

        btn.onClick.AddListener(TogglePauseMenu);

        // 4. Reset to Default Button (Below Resume)
        GameObject resetBtnObj = new GameObject("ResetButton", typeof(RectTransform));
        resetBtnObj.transform.SetParent(_pauseMenuPanel.transform, false);
        Button resetBtn = resetBtnObj.AddComponent<Button>();
        Image resetBtnImg = resetBtnObj.AddComponent<Image>();
        resetBtnImg.color = new Color(0.55f, 0.55f, 0.55f, 0.8f);

        Texture2D resetBtnTex = new Texture2D(1, 1);
        resetBtnTex.SetPixel(0, 0, Color.white);
        resetBtnTex.Apply();
        resetBtnImg.sprite = Sprite.Create(resetBtnTex, new Rect(0, 0, 1, 1), new Vector2(0.5f, 0.5f));

        RectTransform resetBtnRect = resetBtnObj.GetComponent<RectTransform>();
        resetBtnRect.sizeDelta = new Vector2(220f, 36f);
        resetBtnRect.anchorMin = new Vector2(0.5f, 0.07f);
        resetBtnRect.anchorMax = new Vector2(0.5f, 0.07f);
        resetBtnRect.pivot = new Vector2(0.5f, 0.5f);
        resetBtnRect.anchoredPosition = Vector2.zero;

        GameObject resetBtnTextObj = new GameObject("Text", typeof(RectTransform));
        resetBtnTextObj.transform.SetParent(resetBtnObj.transform, false);
        Text resetBtnText = resetBtnTextObj.AddComponent<Text>();
        resetBtnText.text = "RESET TO DEFAULT";
        resetBtnText.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        resetBtnText.fontSize = 14;
        resetBtnText.alignment = TextAnchor.MiddleCenter;
        resetBtnText.color = Color.white;

        RectTransform resetBtnTextRect = resetBtnTextObj.GetComponent<RectTransform>();
        resetBtnTextRect.anchorMin = Vector2.zero;
        resetBtnTextRect.anchorMax = Vector2.one;
        resetBtnTextRect.sizeDelta = Vector2.zero;

        resetBtn.onClick.AddListener(ResetSettingsToDefaults);

        if (debugMode) Debug.Log($"[UIManager] PauseMenuPanel created, parent: {_pauseMenuPanel.transform.parent?.name}, setting inactive");
        _pauseMenuPanel.SetActive(false); // Default hidden
    }

    private void CreateLabel(Transform parent, string text, float yPos)
    {
        GameObject labelObj = new GameObject(text + "_Label", typeof(RectTransform));
        labelObj.transform.SetParent(parent, false);
        Text txt = labelObj.AddComponent<Text>();
        txt.text = text;
        txt.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        txt.fontSize = 16;
        txt.alignment = TextAnchor.MiddleLeft;
        txt.color = new Color(0.9f, 0.9f, 0.9f, 1f);

        RectTransform rect = labelObj.GetComponent<RectTransform>();
        rect.sizeDelta = new Vector2(220f, 20f);
        rect.anchorMin = new Vector2(0.5f, 0.5f);
        rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = new Vector2(0f, yPos);
    }

    private void UpdateFOVText(float value)
    {
        if (_fovValueText != null) _fovValueText.text = value.ToString();
    }

    private void UpdateCrosshairSize(float size)
    {
        if (_crosshair != null) _crosshair.rectTransform.sizeDelta = new Vector2(size, size);
    }

    private void UpdateCrosshairOpacity(float opacity)
    {
        if (_crosshair != null)
        {
            Color c = _crosshair.color;
            c.a = opacity;
            _crosshair.color = c;
        }
    }

    private void Update()
    {
        UpdateHUD();

        if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
        {
            TogglePauseMenu();
        }
    }

    private void UpdateHUD()
    {
        if (playerMovement == null || _staminaBarFill == null) return;

        float maxStamina = playerMovement.MaxStamina;
        float currentStamina = playerMovement.CurrentStamina;
        float ratio = maxStamina > 0f ? currentStamina / maxStamina : 0f;

        _staminaBarFill.fillAmount = ratio;

        if (fadeStaminaWhenFull)
        {
            float targetAlpha = ratio >= 0.999f ? 0f : 1f;
            _staminaCanvasGroup.alpha = Mathf.MoveTowards(_staminaCanvasGroup.alpha, targetAlpha, Time.deltaTime * 5f);
        }
        else
        {
            _staminaCanvasGroup.alpha = 1f;
        }
    }

    public void SetHUDActive(bool active)
    {
        if (_hudPanel != null) _hudPanel.SetActive(active);
    }

    public void TogglePauseMenu()
    {
        if (_pauseMenuPanel == null) return;

        bool nextState = !_pauseMenuPanel.activeSelf;
        _pauseMenuPanel.SetActive(nextState);
        
        Time.timeScale = nextState ? 0f : 1f;
        Cursor.lockState = nextState ? CursorLockMode.None : CursorLockMode.Locked;
        Cursor.visible = nextState;
        
        SetHUDActive(!nextState);

        // Sync values when pausing
        if (nextState)
        {
            if (playerCamera != null)
            {
                if (_fovSlider != null)
                {
                    _fovSlider.SetValueWithoutNotify(playerCamera.BaseFOV);
                    UpdateFOVText(playerCamera.BaseFOV);
                }
                if (_sensitivitySlider != null)
                {
                    _sensitivitySlider.SetValueWithoutNotify(playerCamera.LookSensitivity);
                    if (_sensitivityValueText != null) _sensitivityValueText.text = playerCamera.LookSensitivity.ToString("F1");
                }
                if (_bobbingToggle != null)
                {
                    _bobbingToggle.SetIsOnWithoutNotify(playerCamera.EnableHeadBob);
                }
                if (_invertYToggle != null)
                {
                    _invertYToggle.SetIsOnWithoutNotify(playerCamera.InvertY);
                }

                if (_headBobIntensitySlider != null)
                {
                    _headBobIntensitySlider.SetValueWithoutNotify(playerCamera.HeadBobIntensity);
                    if (_headBobIntensityValueText != null) _headBobIntensityValueText.text = playerCamera.HeadBobIntensity.ToString("F1");
                }
                if (_fovSpeedSlider != null)
                {
                    _fovSpeedSlider.SetValueWithoutNotify(playerCamera.FOVLerpSpeed);
                    if (_fovSpeedValueText != null) _fovSpeedValueText.text = playerCamera.FOVLerpSpeed.ToString();
                }
            }

            if (_volumeSlider != null)
            {
                float vol = AudioListener.volume;
                _volumeSlider.SetValueWithoutNotify(vol);
                if (_volumeValueText != null) _volumeValueText.text = Mathf.RoundToInt(vol * 100f) + "%";
            }

            if (_crosshair != null)
            {
                if (_crosshairSizeSlider != null)
                {
                    float size = _crosshair.rectTransform.sizeDelta.x;
                    _crosshairSizeSlider.SetValueWithoutNotify(size);
                    if (_crosshairSizeValueText != null) _crosshairSizeValueText.text = size.ToString();
                }
                if (_crosshairOpacitySlider != null)
                {
                    float opacity = _crosshair.color.a;
                    _crosshairOpacitySlider.SetValueWithoutNotify(opacity);
                    if (_crosshairOpacityValueText != null) _crosshairOpacityValueText.text = Mathf.RoundToInt(opacity * 100f) + "%";
                }
            }
        }
    }

    public void ResetSettingsToDefaults()
    {
        // Reset PlayerCamera values
        if (playerCamera != null)
        {
            playerCamera.BaseFOV = DEFAULT_FOV;
            playerCamera.LookSensitivity = DEFAULT_SENSITIVITY;
            playerCamera.HeadBobIntensity = DEFAULT_HEAD_BOB_INTENSITY;
            playerCamera.FOVLerpSpeed = DEFAULT_FOV_SPEED;
            playerCamera.InvertY = DEFAULT_INVERT_Y;
            playerCamera.EnableHeadBob = DEFAULT_ENABLE_BOBBING;
        }

        // Reset Audio
        AudioListener.volume = DEFAULT_MASTER_VOLUME;

        // Reset Crosshair visuals
        if (_crosshair != null)
        {
            _crosshair.rectTransform.sizeDelta = new Vector2(DEFAULT_CROSSHAIR_SIZE, DEFAULT_CROSSHAIR_SIZE);
            Color c = _crosshair.color;
            c.a = DEFAULT_CROSSHAIR_OPACITY;
            _crosshair.color = c;
        }

        // Sync UI Sliders (without triggering callbacks)
        if (_fovSlider != null)
        {
            _fovSlider.SetValueWithoutNotify(DEFAULT_FOV);
            UpdateFOVText(DEFAULT_FOV);
        }
        if (_sensitivitySlider != null)
        {
            _sensitivitySlider.SetValueWithoutNotify(DEFAULT_SENSITIVITY);
            if (_sensitivityValueText != null) _sensitivityValueText.text = DEFAULT_SENSITIVITY.ToString("F1");
        }
        if (_headBobIntensitySlider != null)
        {
            _headBobIntensitySlider.SetValueWithoutNotify(DEFAULT_HEAD_BOB_INTENSITY);
            if (_headBobIntensityValueText != null) _headBobIntensityValueText.text = DEFAULT_HEAD_BOB_INTENSITY.ToString("F1");
        }
        if (_fovSpeedSlider != null)
        {
            _fovSpeedSlider.SetValueWithoutNotify(DEFAULT_FOV_SPEED);
            if (_fovSpeedValueText != null) _fovSpeedValueText.text = DEFAULT_FOV_SPEED.ToString();
        }
        if (_invertYToggle != null)
        {
            _invertYToggle.SetIsOnWithoutNotify(DEFAULT_INVERT_Y);
        }
        if (_volumeSlider != null)
        {
            _volumeSlider.SetValueWithoutNotify(DEFAULT_MASTER_VOLUME);
            if (_volumeValueText != null) _volumeValueText.text = Mathf.RoundToInt(DEFAULT_MASTER_VOLUME * 100f) + "%";
        }
        if (_crosshairSizeSlider != null)
        {
            _crosshairSizeSlider.SetValueWithoutNotify(DEFAULT_CROSSHAIR_SIZE);
            if (_crosshairSizeValueText != null) _crosshairSizeValueText.text = DEFAULT_CROSSHAIR_SIZE.ToString();
        }
        if (_crosshairOpacitySlider != null)
        {
            _crosshairOpacitySlider.SetValueWithoutNotify(DEFAULT_CROSSHAIR_OPACITY);
            if (_crosshairOpacityValueText != null) _crosshairOpacityValueText.text = Mathf.RoundToInt(DEFAULT_CROSSHAIR_OPACITY * 100f) + "%";
        }
        if (_bobbingToggle != null)
        {
            _bobbingToggle.SetIsOnWithoutNotify(DEFAULT_ENABLE_BOBBING);
        }

        if (debugMode) Debug.Log("[UIManager] Settings reset to defaults");
    }

    private Slider CreateDynamicSlider(Transform parent, string name, float min, float max, out Text valText)
    {
        GameObject sliderObj = new GameObject(name, typeof(RectTransform));
        sliderObj.transform.SetParent(parent, false);
        Slider slider = sliderObj.AddComponent<Slider>();
        
        RectTransform sliderRect = sliderObj.GetComponent<RectTransform>();
        sliderRect.anchorMin = new Vector2(0.5f, 0.5f);
        sliderRect.anchorMax = new Vector2(0.5f, 0.5f);
        sliderRect.pivot = new Vector2(0.5f, 0.5f);
        sliderRect.sizeDelta = new Vector2(220f, 24f);

        GameObject bgObj = new GameObject("Background", typeof(RectTransform));
        bgObj.transform.SetParent(sliderObj.transform, false);
        Image bgImg = bgObj.AddComponent<Image>();
        bgImg.color = new Color(0.15f, 0.15f, 0.15f, 0.7f);
        RectTransform bgRect = bgObj.GetComponent<RectTransform>();
        bgRect.anchorMin = new Vector2(0f, 0.2f);
        bgRect.anchorMax = new Vector2(1f, 0.8f);
        bgRect.sizeDelta = Vector2.zero;

        GameObject fillAreaObj = new GameObject("Fill Area", typeof(RectTransform));
        fillAreaObj.transform.SetParent(sliderObj.transform, false);
        RectTransform fillAreaRect = fillAreaObj.GetComponent<RectTransform>();
        fillAreaRect.anchorMin = new Vector2(0f, 0.2f);
        fillAreaRect.anchorMax = new Vector2(1f, 0.8f);
        fillAreaRect.sizeDelta = new Vector2(-20f, 0f);

        GameObject fillObj = new GameObject("Fill", typeof(RectTransform));
        fillObj.transform.SetParent(fillAreaObj.transform, false);
        Image fillImg = fillObj.AddComponent<Image>();
        fillImg.color = new Color(0.2f, 0.8f, 0.4f, 0.85f);
        RectTransform fillRect = fillObj.GetComponent<RectTransform>();
        fillRect.anchorMin = Vector2.zero;
        fillRect.anchorMax = Vector2.one;
        fillRect.sizeDelta = Vector2.zero;

        GameObject handleAreaObj = new GameObject("Handle Slide Area", typeof(RectTransform));
        handleAreaObj.transform.SetParent(sliderObj.transform, false);
        RectTransform handleAreaRect = handleAreaObj.GetComponent<RectTransform>();
        handleAreaRect.anchorMin = Vector2.zero;
        handleAreaRect.anchorMax = Vector2.one;
        handleAreaRect.sizeDelta = new Vector2(-20f, 0f);

        GameObject handleObj = new GameObject("Handle", typeof(RectTransform));
        handleObj.transform.SetParent(handleAreaObj.transform, false);
        Image handleImg = handleObj.AddComponent<Image>();
        handleImg.color = Color.white;
        RectTransform handleRect = handleObj.GetComponent<RectTransform>();
        handleRect.sizeDelta = new Vector2(20f, 20f);
        handleRect.anchorMin = new Vector2(0f, 0.5f);
        handleRect.anchorMax = new Vector2(0f, 0.5f);
        handleRect.pivot = new Vector2(0.5f, 0.5f);

        slider.fillRect = fillRect;
        slider.handleRect = handleRect;
        slider.targetGraphic = handleImg;
        slider.minValue = min;
        slider.maxValue = max;
        slider.wholeNumbers = true;

        GameObject valTextObj = new GameObject("ValueText", typeof(RectTransform));
        valTextObj.transform.SetParent(sliderObj.transform, false);
        valText = valTextObj.AddComponent<Text>();
        valText.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        valText.fontSize = 14;
        valText.alignment = TextAnchor.MiddleLeft;
        valText.color = Color.white;
        
        RectTransform valTextRect = valTextObj.GetComponent<RectTransform>();
        valTextRect.anchorMin = new Vector2(1f, 0.5f);
        valTextRect.anchorMax = new Vector2(1f, 0.5f);
        valTextRect.pivot = new Vector2(0f, 0.5f);
        valTextRect.sizeDelta = new Vector2(50f, 20f);
        valTextRect.anchoredPosition = new Vector2(10f, 0f);

        return slider;
    }

    private Toggle CreateDynamicToggle(Transform parent, string name, string labelText)
    {
        GameObject toggleObj = new GameObject(name, typeof(RectTransform));
        toggleObj.transform.SetParent(parent, false);
        Toggle toggle = toggleObj.AddComponent<Toggle>();
        
        RectTransform toggleRect = toggleObj.GetComponent<RectTransform>();
        toggleRect.anchorMin = new Vector2(0.5f, 0.5f);
        toggleRect.anchorMax = new Vector2(0.5f, 0.5f);
        toggleRect.pivot = new Vector2(0.5f, 0.5f);
        toggleRect.sizeDelta = new Vector2(220f, 32f);

        GameObject bgObj = new GameObject("Background", typeof(RectTransform));
        bgObj.transform.SetParent(toggleObj.transform, false);
        Image bgImg = bgObj.AddComponent<Image>();
        bgImg.color = new Color(0.15f, 0.15f, 0.15f, 0.7f);
        RectTransform bgRect = bgObj.GetComponent<RectTransform>();
        bgRect.sizeDelta = new Vector2(24f, 24f);
        bgRect.anchorMin = new Vector2(0.5f, 0.5f);
        bgRect.anchorMax = new Vector2(0.5f, 0.5f);
        bgRect.pivot = new Vector2(0.5f, 0.5f);
        bgRect.anchoredPosition = new Vector2(-98f, 0f);

        GameObject checkObj = new GameObject("Checkmark", typeof(RectTransform));
        checkObj.transform.SetParent(bgObj.transform, false);
        Image checkImg = checkObj.AddComponent<Image>();
        checkImg.color = new Color(0.2f, 0.8f, 0.4f, 1f);
        
        Texture2D dotTex = new Texture2D(1, 1);
        dotTex.SetPixel(0, 0, Color.white);
        dotTex.Apply();
        checkImg.sprite = Sprite.Create(dotTex, new Rect(0, 0, 1, 1), new Vector2(0.5f, 0.5f));

        RectTransform checkRect = checkObj.GetComponent<RectTransform>();
        checkRect.anchorMin = Vector2.zero;
        checkRect.anchorMax = Vector2.one;
        checkRect.sizeDelta = new Vector2(-8f, -8f);
        checkRect.anchoredPosition = Vector2.zero;

        GameObject labelObj = new GameObject("Label", typeof(RectTransform));
        labelObj.transform.SetParent(toggleObj.transform, false);
        Text txt = labelObj.AddComponent<Text>();
        txt.text = labelText;
        txt.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        txt.fontSize = 16;
        txt.alignment = TextAnchor.MiddleLeft;
        txt.color = Color.white;

        RectTransform labelRect = labelObj.GetComponent<RectTransform>();
        labelRect.anchorMin = new Vector2(0.5f, 0.5f);
        labelRect.anchorMax = new Vector2(0.5f, 0.5f);
        labelRect.pivot = new Vector2(0.5f, 0.5f);
        labelRect.sizeDelta = new Vector2(180f, 32f);
        labelRect.anchoredPosition = new Vector2(10f, 0f);

        toggle.graphic = checkImg;
        toggle.targetGraphic = bgImg;

        return toggle;
    }
}
