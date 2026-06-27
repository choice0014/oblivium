using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(Camera))]
public class PlayerCamera : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private Camera cam;
    [SerializeField] private PlayerMovement playerMovement;

    [Header("Look Settings")]
    [SerializeField] private InputActionAsset inputActions;
    [SerializeField] private float lookSensitivity = 2.0f;
    [SerializeField] private bool invertY = false;
    [SerializeField] private float minPitch = -85f;
    [SerializeField] private float maxPitch = 85f;

    [Header("FOV Settings")]
    [SerializeField] private float baseFOV = 60f;
    [SerializeField] private float sprintFOVMultiplier = 1.15f;
    [SerializeField] private float fovLerpSpeed = 8f;

    [Header("Height Settings (Crouch)")]
    [SerializeField] private float standingCameraY = 0.8f;
    [SerializeField] private float crouchCameraY = 0.4f;
    [SerializeField] private float cameraHeightLerpSpeed = 10f;

    [Header("Head Bobbing Settings")]
    [SerializeField] private bool enableHeadBob = true;
    [SerializeField] private float bobFrequencyWalk = 10f;
    [SerializeField] private float bobAmountWalk = 0.05f;
    [SerializeField] private float bobFrequencySprint = 14f;
    [SerializeField] private float bobAmountSprint = 0.1f;
    [SerializeField] private float bobCrouchMultiplier = 0.6f;
    [SerializeField, Range(0f, 2f)] private float headBobIntensity = 1f;

    private float _bobTimer;

    private InputActionMap _playerActionMap;
    private InputAction _lookAction;
    private Vector2 _lookInput;
    private float _cameraRotationX;

    // Stored delegates for proper cleanup
    private System.Action<InputAction.CallbackContext> _onLookPerformed;
    private System.Action<InputAction.CallbackContext> _onLookCanceled;

    private void Awake()
    {
        if (cam == null)
        {
            cam = GetComponent<Camera>();
        }

        if (playerMovement == null)
        {
            playerMovement = GetComponentInParent<PlayerMovement>();
            if (playerMovement == null)
            {
                Debug.LogError("PlayerCamera: PlayerMovement reference not assigned or found in parent!", this);
                enabled = false;
                return;
            }
        }

        if (inputActions == null)
        {
            Debug.LogError("PlayerCamera: InputActionAsset not assigned!", this);
            enabled = false;
            return;
        }

        _playerActionMap = inputActions.FindActionMap("Player", throwIfNotFound: true);
        _lookAction = _playerActionMap.FindAction("Look", throwIfNotFound: true);

        // Wire up input callbacks using stored delegates for proper cleanup
        _onLookPerformed = ctx => _lookInput = ctx.ReadValue<Vector2>();
        _lookAction.performed += _onLookPerformed;
        _onLookCanceled = ctx => _lookInput = Vector2.zero;
        _lookAction.canceled += _onLookCanceled;
    }

    private void OnEnable()
    {
        _playerActionMap?.Enable();
    }

    private void OnDisable()
    {
        _playerActionMap?.Disable();
    }

    private void Start()
    {
        if (cam != null)
        {
            cam.fieldOfView = baseFOV;
        }
    }

    private void Update()
    {
        // Block camera rotation and movement when game is paused
        if (UIManager.Instance != null && UIManager.Instance.IsPaused) return;

        HandleLook();
        HandleHeightAndBob();
        HandleFOV();
    }

    private void HandleLook()
    {
        if (_lookInput == Vector2.zero) return;

        // Mouse delta is already frame-relative; gamepad stick needs deltaTime
        bool isMouse = _lookAction.activeControl?.device is Mouse;
        float timeFactor = isMouse ? 1f : Time.deltaTime;

        // Horizontal rotation (rotates player body)
        float horizontalLook = _lookInput.x * lookSensitivity * timeFactor;
        playerMovement.transform.Rotate(Vector3.up * horizontalLook);

        // Vertical rotation (rotates camera only)
        float verticalLook = _lookInput.y * lookSensitivity * timeFactor;
        if (invertY)
        {
            _cameraRotationX += verticalLook;
        }
        else
        {
            _cameraRotationX -= verticalLook;
        }
        _cameraRotationX = Mathf.Clamp(_cameraRotationX, minPitch, maxPitch);

        cam.transform.localRotation = Quaternion.Euler(_cameraRotationX, 0f, 0f);
    }

    private void HandleHeightAndBob()
    {
        // 1. Calculate base camera height based on crouch status
        float targetY = playerMovement.IsCrouching ? crouchCameraY : standingCameraY;
        Vector3 targetLocalPos = new Vector3(0f, targetY, 0f);

        // 2. Add Head Bobbing if enabled, grounded, and moving
        if (enableHeadBob && playerMovement.IsGrounded && playerMovement.IsMoving)
        {
            float speedMultiplier = playerMovement.IsCrouching ? bobCrouchMultiplier : 
                                    (playerMovement.IsSprinting ? 1.4f : 1.0f);
            
            float frequency = playerMovement.IsSprinting ? bobFrequencySprint : bobFrequencyWalk;
            float amount = (playerMovement.IsSprinting ? bobAmountSprint : bobAmountWalk) * headBobIntensity;

            _bobTimer += Time.deltaTime * frequency;
            
            float bobX = Mathf.Cos(_bobTimer * 0.5f) * amount * speedMultiplier;
            float bobY = Mathf.Sin(_bobTimer) * amount * speedMultiplier;

            targetLocalPos.x += bobX;
            targetLocalPos.y += bobY;
        }
        else
        {
            // Gently reset the bob timer when not moving or in air
            _bobTimer = Mathf.MoveTowards(_bobTimer, 0f, Time.deltaTime * 5f);
        }

        // 3. Smoothly lerp camera local position
        cam.transform.localPosition = Vector3.Lerp(cam.transform.localPosition, targetLocalPos, cameraHeightLerpSpeed * Time.deltaTime);
    }

    private void HandleFOV()
    {
        float targetFOV = baseFOV;
        if (playerMovement.IsSprinting && playerMovement.IsMoving && !playerMovement.IsCrouching)
        {
            targetFOV = baseFOV * sprintFOVMultiplier;
        }
        cam.fieldOfView = Mathf.Lerp(cam.fieldOfView, targetFOV, fovLerpSpeed * Time.deltaTime);
    }

    public float BaseFOV
    {
        get => baseFOV;
        set => baseFOV = value;
    }

    public bool EnableHeadBob
    {
        get => enableHeadBob;
        set => enableHeadBob = value;
    }

    public float LookSensitivity
    {
        get => lookSensitivity;
        set => lookSensitivity = value;
    }

    public bool InvertY
    {
        get => invertY;
        set => invertY = value;
    }

    public float HeadBobIntensity
    {
        get => headBobIntensity;
        set => headBobIntensity = Mathf.Clamp(value, 0f, 2f);
    }

    public float FOVLerpSpeed
    {
        get => fovLerpSpeed;
        set => fovLerpSpeed = Mathf.Clamp(value, 2f, 20f);
    }

    private void OnDestroy()
    {
        if (_playerActionMap != null && _lookAction != null)
        {
            _lookAction.performed -= _onLookPerformed;
            _lookAction.canceled -= _onLookCanceled;
        }
    }
}
