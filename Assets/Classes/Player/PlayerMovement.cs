using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(CharacterController))]
public class PlayerMovement : MonoBehaviour
{
    [Header("Input")]
    [SerializeField] private InputActionReference moveAction;
    [SerializeField] private InputActionReference jumpAction;
    [SerializeField] private InputActionReference sprintAction;
    [SerializeField] private InputActionReference lookAction;

    [Header("Mouse Look")]
    [SerializeField] private Transform cameraPitchPivot;
    [SerializeField, Min(0f)] private float mouseSensitivity = 0.1f;
    [SerializeField, Range(0f, 89f)] private float pitchLimit = 85f;
    [SerializeField] private bool invertY;
    [SerializeField] private bool lockCursor = true;

    [Header("Movement")]
    [SerializeField, Min(0f)] private float walkSpeed = 5f;
    [SerializeField, Min(0f)] private float sprintSpeed = 10f;
    [SerializeField, Min(0f)] private float acceleration = 20f;
    [SerializeField, Min(0f)] private float deceleration = 12f;
    [SerializeField] private Transform viewTransform;

    [Header("Jump and Gravity")]
    [SerializeField, Min(0f)] private float jumpHeight = 1.5f;
    [SerializeField] private float gravity = -20f;
    [SerializeField] private float groundedGravity = -2f;

    [Header("Fall Recovery")]
    [SerializeField] private Transform spawnPoint;
    [SerializeField] private float fallThreshold = -200f;

    [Header("Footstep Audio")]
    [SerializeField] private AudioSource footstepAudioSource;
    [SerializeField] private AudioClip footstepSound;
    [SerializeField, Range(0.1f, 3f)] private float footstepPitch = 1f;
    [SerializeField, Range(0.1f, 3f)] private float sprintFootstepPitch = 1.35f;
    [SerializeField, Min(0f)] private float footstepGroundTolerance = 1f;
    [SerializeField] private AudioSource jumpAudioSource;
    [SerializeField] private AudioClip jumpSound;

    private CharacterController characterController;
    private Vector3 horizontalVelocity;
    private Vector3 startingPosition;
    private Quaternion startingRotation;
    private float verticalVelocity;
    private float yaw;
    private float pitch;

    private void Awake()
    {
        characterController = GetComponent<CharacterController>();
        SeparateJumpAudioSourceIfShared();
        if (footstepAudioSource != null)
        {
            footstepAudioSource.clip = footstepSound;
            footstepAudioSource.loop = true;
            footstepAudioSource.playOnAwake = false;
            footstepAudioSource.pitch = footstepPitch;
        }

        startingPosition = transform.position;
        startingRotation = transform.rotation;
        yaw = transform.eulerAngles.y;

        Transform pitchTarget = GetPitchTarget();
        if (pitchTarget != null)
        {
            pitch = Mathf.DeltaAngle(0f, pitchTarget.localEulerAngles.x);
        }
    }

    private void SeparateJumpAudioSourceIfShared()
    {
        if (footstepAudioSource == null || jumpAudioSource != footstepAudioSource)
        {
            return;
        }

        AudioSource sharedSource = footstepAudioSource;
        jumpAudioSource = gameObject.AddComponent<AudioSource>();
        jumpAudioSource.outputAudioMixerGroup = sharedSource.outputAudioMixerGroup;
        jumpAudioSource.volume = sharedSource.volume;
        jumpAudioSource.spatialBlend = sharedSource.spatialBlend;
        jumpAudioSource.priority = sharedSource.priority;
        jumpAudioSource.dopplerLevel = sharedSource.dopplerLevel;
        jumpAudioSource.minDistance = sharedSource.minDistance;
        jumpAudioSource.maxDistance = sharedSource.maxDistance;
        jumpAudioSource.rolloffMode = sharedSource.rolloffMode;
        jumpAudioSource.ignoreListenerPause = sharedSource.ignoreListenerPause;
    }

    private void OnEnable()
    {
        EnableAction(moveAction);
        EnableAction(jumpAction);
        EnableAction(sprintAction);
        EnableAction(lookAction);

        if (lockCursor)
        {
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }
    }

    private void OnDisable()
    {
        DisableAction(moveAction);
        DisableAction(jumpAction);
        DisableAction(sprintAction);
        DisableAction(lookAction);

        if (footstepAudioSource != null)
        {
            footstepAudioSource.Stop();
        }

        if (lockCursor)
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }
    }

    private void Update()
    {
        if (transform.position.y < fallThreshold)
        {
            Respawn();
        }

        ApplyMouseLook();

        Vector2 input = moveAction != null
            ? Vector2.ClampMagnitude(moveAction.action.ReadValue<Vector2>(), 1f)
            : ReadKeyboardMove();

        Transform movementFrame = viewTransform != null ? viewTransform : transform;
        Vector3 forward = Vector3.ProjectOnPlane(movementFrame.forward, Vector3.up).normalized;
        Vector3 right = Vector3.ProjectOnPlane(movementFrame.right, Vector3.up).normalized;
        Vector3 moveDirection = Vector3.ClampMagnitude(forward * input.y + right * input.x, 1f);

        bool isSprinting = sprintAction != null
            ? sprintAction.action.IsPressed()
            : IsKeyboardSprintHeld();
        float speed = isSprinting ? sprintSpeed : walkSpeed;
        Vector3 targetVelocity = moveDirection * speed;
        float rate = moveDirection.sqrMagnitude > 0f ? acceleration : deceleration;
        horizontalVelocity = Vector3.MoveTowards(
            horizontalVelocity,
            targetVelocity,
            rate * Time.deltaTime);

        if (characterController.isGrounded)
        {
            if (verticalVelocity < 0f)
            {
                verticalVelocity = groundedGravity;
            }

            bool jumpHeld = jumpAction != null
                ? jumpAction.action.IsPressed()
                : IsKeyboardJumpHeld();

            if (jumpHeld)
            {
                verticalVelocity = Mathf.Sqrt(jumpHeight * -2f * gravity);
                if (jumpAudioSource != null && jumpSound != null)
                {
                    jumpAudioSource.PlayOneShot(jumpSound);
                }
            }
        }

        verticalVelocity += gravity * Time.deltaTime;
        characterController.Move((horizontalVelocity + Vector3.up * verticalVelocity) * Time.deltaTime);
        UpdateFootsteps(horizontalVelocity, isSprinting);
    }

    private void UpdateFootsteps(Vector3 movementVelocity, bool isSprinting)
    {
        if (!IsGroundedForFootsteps() || movementVelocity.sqrMagnitude < 0.01f)
        {
            if (footstepAudioSource != null && footstepAudioSource.isPlaying)
            {
                footstepAudioSource.Stop();
            }

            return;
        }

        if (footstepAudioSource == null || footstepSound == null)
        {
            return;
        }

        footstepAudioSource.pitch = isSprinting ? sprintFootstepPitch : footstepPitch;
        if (!footstepAudioSource.isPlaying)
        {
            footstepAudioSource.Play();
        }
    }

    private bool IsGroundedForFootsteps()
    {
        Bounds controllerBounds = characterController.bounds;
        float rayLength = controllerBounds.extents.y + footstepGroundTolerance;
        bool groundFound = Physics.Raycast(
            controllerBounds.center,
            Vector3.down,
            out RaycastHit hit,
            rayLength,
            Physics.DefaultRaycastLayers,
            QueryTriggerInteraction.Ignore);
        Debug.DrawRay(
            controllerBounds.center,
            Vector3.down * rayLength,
            groundFound ? Color.green : Color.red);

        return characterController.isGrounded || groundFound;
    }

    private void Respawn()
    {
        Vector3 position = spawnPoint != null ? spawnPoint.position : startingPosition;
        Quaternion rotation = spawnPoint != null ? spawnPoint.rotation : startingRotation;

        characterController.enabled = false;
        transform.SetPositionAndRotation(position, rotation);
        characterController.enabled = true;
        horizontalVelocity = Vector3.zero;
        verticalVelocity = 0f;
        yaw = transform.eulerAngles.y;
    }

    private static void EnableAction(InputActionReference actionReference)
    {
        if (actionReference != null)
        {
            actionReference.action.Enable();
        }
    }

    private static void DisableAction(InputActionReference actionReference)
    {
        if (actionReference != null)
        {
            actionReference.action.Disable();
        }
    }

    private void ApplyMouseLook()
    {
        Vector2 lookDelta = lookAction != null
            ? lookAction.action.ReadValue<Vector2>()
            : Mouse.current != null ? Mouse.current.delta.ReadValue() : Vector2.zero;

        yaw += lookDelta.x * mouseSensitivity;
        pitch += lookDelta.y * mouseSensitivity * (invertY ? 1f : -1f);
        pitch = Mathf.Clamp(pitch, -pitchLimit, pitchLimit);

        transform.rotation = Quaternion.Euler(0f, yaw, 0f);

        Transform pitchTarget = GetPitchTarget();
        if (pitchTarget != null)
        {
            pitchTarget.localRotation = Quaternion.Euler(pitch, 0f, 0f);
        }
    }

    private Transform GetPitchTarget()
    {
        if (cameraPitchPivot != null)
        {
            return cameraPitchPivot;
        }

        return viewTransform != transform ? viewTransform : null;
    }

    private static Vector2 ReadKeyboardMove()
    {
        if (Keyboard.current == null)
        {
            return Vector2.zero;
        }

        float horizontal = (Keyboard.current.dKey.isPressed ? 1f : 0f)
            - (Keyboard.current.aKey.isPressed ? 1f : 0f);
        float vertical = (Keyboard.current.wKey.isPressed ? 1f : 0f)
            - (Keyboard.current.sKey.isPressed ? 1f : 0f);

        return Vector2.ClampMagnitude(new Vector2(horizontal, vertical), 1f);
    }

    private static bool IsKeyboardJumpHeld()
    {
        return Keyboard.current != null && Keyboard.current.spaceKey.isPressed;
    }

    private static bool IsKeyboardSprintHeld()
    {
        return Keyboard.current != null && Keyboard.current.leftShiftKey.isPressed;
    }
}
