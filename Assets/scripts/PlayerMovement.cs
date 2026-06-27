using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(Rigidbody), typeof(CapsuleCollider))]
public class PlayerMovement : MonoBehaviour
{
    [Header("Input")]
    [SerializeField] private InputActionAsset inputActions;

    [Header("Movement")]
    [SerializeField] private float walkSpeed = 5f;
    [SerializeField] private float sprintMultiplier = 1.7f;
    [SerializeField] private float jumpHeight = 1.2f;
    [SerializeField] private float jumpBufferTime = 0.15f;
    [SerializeField] private float crouchHeight = 1.0f;
    [SerializeField] private float standingHeight = 2.0f;
    [SerializeField] private float acceleration = 10f;
    [SerializeField] private float airControl = 0.3f;
    [SerializeField] private float crouchSpeedMultiplier = 0.5f;

    [Header("Audio")]
    [SerializeField] private AudioSource audioSource;
    [SerializeField] private AudioSource footstepAudioSource;
    [SerializeField] private AudioClip jumpSound;
    [SerializeField] private AudioClip landSound;
    [SerializeField] private AudioClip footstepSound;
    [SerializeField] private float footstepIntervalWalk = 0.5f;
    [SerializeField] private float footstepIntervalSprint = 0.35f;

    [Header("Stamina")]
    [SerializeField] private float maxStamina = 100f;
    [SerializeField] private float staminaDrainRate = 20f;
    [SerializeField] private float staminaRegenRate = 15f;
    [SerializeField] private float staminaRegenDelay = 1.0f;

    [Header("Physics")]
    [SerializeField] private LayerMask groundLayers = -1;

    // Components
    private Rigidbody _rb;
    private CapsuleCollider _capsule;

    // Input system
    private InputActionMap _playerActionMap;
    private InputAction _moveAction;
    private InputAction _jumpAction;
    private InputAction _sprintAction;
    private InputAction _crouchAction;

    // Input state
    private Vector2 _moveInput;
    private bool _isSprinting;
    private float _jumpBufferTimer;
    private bool _isCrouching;

    // Movement state
    private float _originalCapsuleHeight;
    private Vector3 _originalCapsuleCenter;
    private bool _isGrounded;

    // Audio state
    private float _footstepTimer;

    // Stamina state
    private float _currentStamina;
    private float _staminaRegenTimer;

    // Delegate references for proper cleanup
    private System.Action<InputAction.CallbackContext> _onMovePerformed;
    private System.Action<InputAction.CallbackContext> _onMoveCanceled;
    private System.Action<InputAction.CallbackContext> _onJumpPerformed;
    private System.Action<InputAction.CallbackContext> _onSprintPerformed;
    private System.Action<InputAction.CallbackContext> _onSprintCanceled;
    private System.Action<InputAction.CallbackContext> _onCrouchPerformed;

    // Properties for PlayerCamera & UI
    public bool IsCrouching => _isCrouching;
    public bool IsSprinting => _isSprinting && _currentStamina > 0f && IsMoving;
    public bool IsMoving => _moveInput.sqrMagnitude > 0.01f;
    public bool IsGrounded => _isGrounded;

    public float SprintMultiplier
    {
        get => sprintMultiplier;
        set => sprintMultiplier = value;
    }

    public float JumpHeight
    {
        get => jumpHeight;
        set => jumpHeight = value;
    }
    public float MaxStamina => maxStamina;
    public float CurrentStamina => _currentStamina;

    private void Awake()
    {
        _rb = GetComponent<Rigidbody>();
        _capsule = GetComponent<CapsuleCollider>();

        if (_rb == null)
        {
            Debug.LogError("PlayerMovement requires a Rigidbody component!", this);
            enabled = false;
            return;
        }

        if (_capsule == null)
        {
            Debug.LogError("PlayerMovement requires a CapsuleCollider component!", this);
            enabled = false;
            return;
        }

        // Store original capsule dimensions
        _originalCapsuleHeight = _capsule.height;
        _originalCapsuleCenter = _capsule.center;

        // Initialize Stamina
        _currentStamina = maxStamina;

        // Setup Rigidbody
        _rb.freezeRotation = true;
        _rb.linearDamping = 0f;     // No built-in damping (we handle friction)
        _rb.angularDamping = 0f;
        _rb.mass = 10f;              // Higher mass for stability
        _rb.interpolation = RigidbodyInterpolation.Interpolate;
        _rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;

        // Setup AudioSources safely
        AudioSource[] existingSources = GetComponents<AudioSource>();
        if (audioSource == null)
        {
            audioSource = existingSources.Length > 0 ? existingSources[0] : gameObject.AddComponent<AudioSource>();
        }
        
        // Refresh sources to account for any dynamically added component above
        existingSources = GetComponents<AudioSource>();
        if (footstepAudioSource == null)
        {
            footstepAudioSource = existingSources.Length > 1 ? existingSources[1] : gameObject.AddComponent<AudioSource>();
        }

        // Prevent overlap of the same AudioSource instance
        if (audioSource == footstepAudioSource && audioSource != null)
        {
            Debug.LogWarning("PlayerMovement: Both AudioSource fields are referencing the same instance! Generating a separate AudioSource for footsteps to prevent Stop() interference.", this);
            footstepAudioSource = gameObject.AddComponent<AudioSource>();
        }

        // Setup input actions
        if (inputActions == null)
        {
            Debug.LogError("InputActionAsset not assigned to PlayerMovement!", this);
            enabled = false;
            return;
        }

        _playerActionMap = inputActions.FindActionMap("Player", throwIfNotFound: true);

        _moveAction = _playerActionMap.FindAction("Move");
        _jumpAction = _playerActionMap.FindAction("Jump");
        _sprintAction = _playerActionMap.FindAction("Sprint");
        _crouchAction = _playerActionMap.FindAction("Crouch");

        // Wire up input callbacks using stored delegates for proper cleanup
        _onMovePerformed = ctx => _moveInput = ctx.ReadValue<Vector2>();
        _moveAction.performed += _onMovePerformed;
        _onMoveCanceled = ctx => _moveInput = Vector2.zero;
        _moveAction.canceled += _onMoveCanceled;

        _onJumpPerformed = ctx =>
        {
            _jumpBufferTimer = jumpBufferTime;
        };
        _jumpAction.performed += _onJumpPerformed;

        _onSprintPerformed = ctx =>
        {
            if (_currentStamina > 0f)
            {
                _isSprinting = true;
            }
        };
        _sprintAction.performed += _onSprintPerformed;
        _onSprintCanceled = ctx => _isSprinting = false;
        _sprintAction.canceled += _onSprintCanceled;

        _onCrouchPerformed = ctx => ToggleCrouch();
        _crouchAction.performed += _onCrouchPerformed;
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
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
    }

    private void Update()
    {
        HandleFootsteps();
        HandleStamina();
    }

    private void FixedUpdate()
    {
        bool beforeGrounded = _isGrounded;
        CheckGround();

        // Play landing sound when landing
        if (_isGrounded && !beforeGrounded)
        {
            PlaySound(landSound);
        }

        HandleMovement();
        HandleJump();
    }

    private void PlaySound(AudioClip clip, float volume = 1f)
    {
        if (clip != null)
        {
            if (audioSource != null)
            {
                audioSource.PlayOneShot(clip, volume);
            }
            else
            {
                Debug.LogWarning("PlayerMovement: audioSource is null!", this);
            }
        }
        else
        {
            Debug.LogWarning("PlayerMovement: Attempted to play a null AudioClip! Please check if your Jump/Land sound clips are assigned in the Inspector.", this);
        }
    }

    private void CheckGround()
    {
        Vector3 capsuleBottomLimit = transform.TransformPoint(
            _capsule.center - Vector3.up * (_capsule.height * 0.5f)
        );
        float checkRadius = _capsule.radius * 0.9f;
        Vector3 overlapCenter = capsuleBottomLimit + Vector3.up * checkRadius + Vector3.down * 0.1f;

        _isGrounded = Physics.CheckSphere(
            overlapCenter,
            checkRadius,
            groundLayers,
            QueryTriggerInteraction.Ignore
        );
    }

    private void HandleJump()
    {
        if (_jumpBufferTimer > 0f)
        {
            if (_isGrounded)
            {
                _jumpBufferTimer = 0f;
                float jumpVel = Mathf.Sqrt(jumpHeight * -2f * Physics.gravity.y);
                _rb.linearVelocity = new Vector3(_rb.linearVelocity.x, jumpVel, _rb.linearVelocity.z);
                PlaySound(jumpSound);
            }
            else
            {
                _jumpBufferTimer -= Time.fixedDeltaTime;
            }
        }
    }

    private void HandleMovement()
    {
        // Calculate target direction relative to player facing
        Vector3 forward = transform.forward;
        Vector3 right = transform.right;
        forward.y = 0f;
        right.y = 0f;
        forward.Normalize();
        right.Normalize();

        Vector3 targetDirection = (forward * _moveInput.y + right * _moveInput.x).normalized;

        // Determine speed
        float speed;
        if (_isCrouching)
        {
            speed = walkSpeed * crouchSpeedMultiplier;
        }
        else if (_isSprinting && _currentStamina > 0f && targetDirection.sqrMagnitude > 0.01f)
        {
            speed = walkSpeed * sprintMultiplier;
        }
        else
        {
            speed = walkSpeed;
        }

        Vector3 targetVelocity = targetDirection * speed;

        // Apply air control multiplier when not grounded
        float accelerationMultiplier = _isGrounded ? 1f : airControl;

        // Smoothly accelerate current horizontal velocity toward target
        Vector3 currentHorizontal = new Vector3(_rb.linearVelocity.x, 0f, _rb.linearVelocity.z);
        Vector3 newHorizontal = Vector3.Lerp(
            currentHorizontal,
            targetVelocity,
            acceleration * accelerationMultiplier * Time.fixedDeltaTime
        );

        // Preserve vertical velocity
        _rb.linearVelocity = new Vector3(newHorizontal.x, _rb.linearVelocity.y, newHorizontal.z);
    }

    private void ToggleCrouch()
    {
        if (_isCrouching)
        {
            // Try to stand up - check for headroom
            if (CheckHeadroom())
            {
                _isCrouching = false;
                SetCapsuleHeight(standingHeight);
            }
        }
        else
        {
            _isCrouching = true;
            SetCapsuleHeight(crouchHeight);
        }
    }

    private bool CheckHeadroom()
    {
        Vector3 capsuleTop = transform.TransformPoint(
            _capsule.center + Vector3.up * (_capsule.height * 0.5f - _capsule.radius * 0.9f)
        );
        float checkDistance = standingHeight - _capsule.height + 0.1f;

        return !Physics.SphereCast(
            capsuleTop,
            _capsule.radius * 0.9f,
            Vector3.up,
            out _,
            checkDistance,
            groundLayers
        );
    }

    private void SetCapsuleHeight(float height)
    {
        if (_capsule == null) return;

        // Adjust center so bottom stays at same position
        float heightDelta = height - _capsule.height;
        Vector3 newCenter = _capsule.center;
        newCenter.y += heightDelta * 0.5f;

        _capsule.height = height;
        _capsule.center = newCenter;
    }

    private void HandleFootsteps()
    {
        Vector3 horizontalVelocity = new Vector3(_rb.linearVelocity.x, 0f, _rb.linearVelocity.z);
        bool isMoving = _moveInput.sqrMagnitude > 0.01f && horizontalVelocity.sqrMagnitude > 0.01f;

        if (_isGrounded && isMoving)
        {
            _footstepTimer += Time.deltaTime;
            float currentInterval = _isSprinting ? footstepIntervalSprint : footstepIntervalWalk;

            if (_isCrouching)
            {
                currentInterval = footstepIntervalWalk * 1.5f;
            }

            if (_footstepTimer >= currentInterval)
            {
                _footstepTimer = 0f;
                if (footstepSound != null && footstepAudioSource != null)
                {
                    float volume = _isCrouching ? 0.2f : (_isSprinting ? 0.8f : 0.5f);
                    footstepAudioSource.clip = footstepSound;
                    footstepAudioSource.volume = volume;
                    footstepAudioSource.Play();
                }
            }
        }
        else
        {
            _footstepTimer = 0f;
            if (footstepAudioSource != null && footstepAudioSource.isPlaying)
            {
                footstepAudioSource.Stop();
            }
        }
    }

    private void OnApplicationFocus(bool hasFocus)
    {
        if (hasFocus)
        {
            if (UIManager.Instance != null && UIManager.Instance.IsPaused)
                return;
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }
    }

    private void OnDestroy()
    {
        if (_playerActionMap != null)
        {
            if (_moveAction != null)
            {
                _moveAction.performed -= _onMovePerformed;
                _moveAction.canceled -= _onMoveCanceled;
            }
            if (_jumpAction != null)
                _jumpAction.performed -= _onJumpPerformed;
            if (_sprintAction != null)
            {
                _sprintAction.performed -= _onSprintPerformed;
                _sprintAction.canceled -= _onSprintCanceled;
            }
            if (_crouchAction != null)
                _crouchAction.performed -= _onCrouchPerformed;

            _playerActionMap.Disable();
        }
    }

    private void OnDrawGizmosSelected()
    {
        if (_capsule == null) _capsule = GetComponent<CapsuleCollider>();
        if (_capsule == null) return;

        Vector3 capsuleBottomLimit = transform.TransformPoint(
            _capsule.center - Vector3.up * (_capsule.height * 0.5f)
        );
        float checkRadius = _capsule.radius * 0.9f;
        Vector3 overlapCenter = capsuleBottomLimit + Vector3.up * checkRadius + Vector3.down * 0.1f;

        Gizmos.color = _isGrounded ? Color.green : Color.red;
        Gizmos.DrawWireSphere(overlapCenter, checkRadius);
    }

    private void HandleStamina()
    {
        bool isSprintingNow = _isSprinting && IsMoving && _isGrounded;

        if (isSprintingNow)
        {
            _currentStamina = Mathf.Max(0f, _currentStamina - staminaDrainRate * Time.deltaTime);
            _staminaRegenTimer = staminaRegenDelay;

            if (_currentStamina <= 0f)
            {
                _isSprinting = false;
            }
        }
        else
        {
            if (_staminaRegenTimer > 0f)
            {
                _staminaRegenTimer -= Time.deltaTime;
            }
            else
            {
                _currentStamina = Mathf.Min(maxStamina, _currentStamina + staminaRegenRate * Time.deltaTime);
            }
        }
    }
}
