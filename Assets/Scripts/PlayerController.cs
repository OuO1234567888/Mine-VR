using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(CharacterController))]
public class PlayerController : MonoBehaviour
{
    [SerializeField] private Transform playerCamera;
    [SerializeField] private InputActionAsset inputActions;
    [SerializeField] private float moveSpeed = 4.5f;
    [SerializeField] private float sprintMultiplier = 1.6f;
    [SerializeField] private float mouseLookSensitivity = 0.12f;
    [SerializeField] private float gamepadLookSensitivity = 180f;
    [SerializeField] private float jumpHeight = 1f;
    [SerializeField] private float gravity = -20f;
    [SerializeField] private float miningDistance = 5f;
    [SerializeField] private float miningAimRadius = 0.1f;
    [SerializeField] private float miningInterval = 0.3f;
    [SerializeField] private bool spawnNearGeneratedMine = true;

    private CharacterController characterController;
    private InputActionAsset runtimeInputActions;
    private InputActionMap playerActionMap;
    private InputAction moveAction;
    private InputAction lookAction;
    private InputAction attackAction;
    private InputAction jumpAction;
    private InputAction sprintAction;
    private InputAction cursorAction;
    private float yaw;
    private float pitch;
    private float verticalVelocity;
    private float nextMiningTime;
    private Minable currentMiningTarget;
    private Minable aimedTarget;
    public bool IsAimingAtOre => aimedTarget != null;
    public float MiningProgress => IsMining ? currentMiningTarget.MiningProgress : 0f;
    public bool IsMining => currentMiningTarget != null;
    private readonly RaycastHit[] miningHits = new RaycastHit[32];

    private void Awake()
    {
        characterController = GetComponent<CharacterController>();
        if (characterController == null)
            characterController = gameObject.AddComponent<CharacterController>();

        characterController.height = 1.8f;
        characterController.radius = 0.3f;
        characterController.center = new Vector3(0f, characterController.height * 0.5f, 0f);

        if (!InitializeInputActions())
        {
            enabled = false;
            return;
        }

        if (playerCamera == null)
        {
            Camera childCamera = GetComponentInChildren<Camera>();
            if (childCamera != null)
                playerCamera = childCamera.transform;
        }

        if (playerCamera == null)
        {
            Debug.LogError("PlayerController requires a child Camera.", this);
            enabled = false;
            return;
        }

        yaw = transform.eulerAngles.y;
        pitch = 0f;
        ApplyLookRotation();
    }

    private bool InitializeInputActions()
    {
        if (inputActions == null)
        {
            Debug.LogError("PlayerController requires an InputActionAsset.", this);
            return false;
        }

        runtimeInputActions = Instantiate(inputActions);
        playerActionMap = runtimeInputActions.FindActionMap("Player", false);
        if (playerActionMap == null)
        {
            Debug.LogError("InputActionAsset is missing the Player action map.", this);
            return false;
        }

        moveAction = playerActionMap.FindAction("Move", false);
        lookAction = playerActionMap.FindAction("Look", false);
        attackAction = playerActionMap.FindAction("Attack", false);
        jumpAction = playerActionMap.FindAction("Jump", false);
        sprintAction = playerActionMap.FindAction("Sprint", false);
        if (moveAction == null || lookAction == null || attackAction == null ||
            jumpAction == null || sprintAction == null)
        {
            Debug.LogError("Player action map must define Move, Look, Attack, Jump, and Sprint.", this);
            return false;
        }

        cursorAction = new InputAction("Unlock Cursor", InputActionType.Button);
        cursorAction.AddBinding("<Keyboard>/escape");
        cursorAction.AddBinding("<Gamepad>/start");
        return true;
    }

    private void OnEnable()
    {
        if (playerActionMap != null)
            playerActionMap.Enable();
        if (cursorAction != null)
            cursorAction.Enable();
    }

    private MineRig rig;
    private Vector3 spawnPosition;
    private float lastGroundHeight;

    public void ReturnToSpawn()
    {
        StopCurrentMining();
        aimedTarget = null;
        verticalVelocity = 0f;
        lastGroundHeight = spawnPosition.y;
        rig?.ResetTracking();
        PlayerUtil.Teleport(transform, spawnPosition);
        GameManager.Instance.ShowMessage("已返回本區起點");
    }

    private void Start()
    {
        SpawnNearGeneratedMine();
        spawnPosition = transform.position;
        lastGroundHeight = spawnPosition.y;
        LockCursor();
    }

    private void Update()
    {
        if (MineXR.Running)
        {
            UpdateVR();
            return;
        }
        if (ShopUI.ConsumesInput || TutorialCompleteUI.ConsumesInput) { StopCurrentMining(); return; }
        if (GameManager.Instance.State != GameState.Playing) { StopCurrentMining(); return; }
        // 以最後站穩的高度為準，往下走階梯不會誤判為掉出地圖。
        if (transform.position.y < lastGroundHeight - 30f)
        {
            ReturnToSpawn();
            return;
        }
        if (characterController.isGrounded) lastGroundHeight = transform.position.y;
        if (cursorAction.WasPressedThisFrame())
        {
            StopCurrentMining();
            aimedTarget = null;
            UnlockCursor();
            return;
        }

        if (Cursor.lockState != CursorLockMode.Locked)
        {
            StopCurrentMining();
            aimedTarget = null;
            if (attackAction.WasPressedThisFrame())
                LockCursor();
            return;
        }

        UpdateLook();
        UpdateMovement();
        UpdateMining();
    }

    private void UpdateVR()
    {
        rig ??= new MineRig(transform, playerCamera, characterController);
        if (!MineXR.HeadTracked) { rig.ResetTracking(); return; }
        bool playing = MineXR.CanPlay && GameManager.Instance.State == GameState.Playing;
        rig.Track(MineXR.Head, MineXR.FloorOrigin, MineXR.Left, MineXR.Right, playing);
        if (!playing) { StopCurrentMining(); return; }
        if (transform.position.y < lastGroundHeight - 30f) { ReturnToSpawn(); return; }
        if (characterController.isGrounded) lastGroundHeight = transform.position.y;
        rig.Turn(MineXR.Right.stick.x);
        UpdateMovement();
        currentMiningTarget = rig.Swing(Time.unscaledDeltaTime, GameManager.Instance, true);
        aimedTarget = currentMiningTarget;
    }

    private void UpdateLook()
    {
        Vector2 lookInput = lookAction.ReadValue<Vector2>();
        bool isPointerInput = lookAction.activeControl != null &&
            lookAction.activeControl.device is Pointer;
        float lookScale = isPointerInput
            ? mouseLookSensitivity * (PlaySettings.Mouse / 100f)
            : gamepadLookSensitivity * (PlaySettings.Stick / 100f) * Time.deltaTime;

        yaw += lookInput.x * lookScale;
        pitch = Mathf.Clamp(pitch - lookInput.y * lookScale, -85f, 85f);
        ApplyLookRotation();
    }

    private void ApplyLookRotation()
    {
        transform.rotation = Quaternion.Euler(0f, yaw, 0f);
        playerCamera.localRotation = Quaternion.Euler(pitch, 0f, 0f);
    }

    private void UpdateMovement()
    {
        bool vr = MineXR.Running;
        Vector2 moveInput = vr ? MineXR.Left.stick : moveAction.ReadValue<Vector2>();
        if (vr && moveInput.sqrMagnitude < .04f) moveInput = Vector2.zero;

        if (moveInput.sqrMagnitude > 1f)
            moveInput.Normalize();

        float speed = vr ? Mathf.Min(2.2f, moveSpeed) : moveSpeed;
        if (!vr && sprintAction.IsPressed())
            speed *= sprintMultiplier;

        if (characterController.isGrounded)
        {
            if (verticalVelocity < 0f)
                verticalVelocity = -2f;

            if (vr ? MineXR.JumpPressed : jumpAction.WasPressedThisFrame())
                verticalVelocity = Mathf.Sqrt(jumpHeight * -2f * gravity);
        }

        verticalVelocity += gravity * Time.deltaTime;
        Quaternion heading = vr ? Quaternion.Euler(0f, playerCamera.eulerAngles.y, 0f) : transform.rotation;
        Vector3 horizontalVelocity = heading * new Vector3(moveInput.x, 0, moveInput.y);
        Vector3 velocity = horizontalVelocity * speed + Vector3.up * verticalVelocity;
        characterController.Move(velocity * Time.deltaTime);
    }

    private void UpdateMining()
    {
        Vector3 direction = playerCamera.forward;
        Vector3 origin = playerCamera.position + direction * 0.1f;
        int hitCount = Physics.SphereCastNonAlloc(
            origin,
            miningAimRadius,
            direction,
            miningHits,
            miningDistance,
            Physics.DefaultRaycastLayers,
            QueryTriggerInteraction.Ignore);

        RaycastHit hit = default(RaycastHit);
        float nearestHitDistance = float.MaxValue;
        for (int i = 0; i < hitCount; i++)
        {
            RaycastHit candidate = miningHits[i];
            Transform hitTransform = candidate.collider.transform;
            if (hitTransform == transform || hitTransform.IsChildOf(transform))
                continue;

            if (candidate.distance < nearestHitDistance)
            {
                nearestHitDistance = candidate.distance;
                hit = candidate;
            }
        }

        bool hitSomething = nearestHitDistance < float.MaxValue;
        Minable target = hitSomething
            ? hit.collider.GetComponentInParent<Minable>()
            : null;
        aimedTarget = target;

        if (!attackAction.IsPressed() || target == null)
        {
            StopCurrentMining();
            return;
        }

        if (currentMiningTarget != target)
            StopCurrentMining();

        currentMiningTarget = target;
        if (Time.time < nextMiningTime)
            return;

        var manager = GameManager.Instance;
        nextMiningTime = Time.time + miningInterval / manager.MiningSpeed;
        target.Hit(manager.MiningDamage, hit.point, hit.normal);
    }

    private void StopCurrentMining()
    {
        if (currentMiningTarget != null)
            currentMiningTarget.StopMining();

        currentMiningTarget = null;
    }

    private void SpawnNearGeneratedMine()
    {
        if (!spawnNearGeneratedMine)
            return;

        Minable[] minables = FindObjectsByType<Minable>();
        Minable anchorChunk = null;
        for (int i = 0; i < minables.Length; i++)
        {
            if (minables[i].IsVoxelChunk)
            {
                anchorChunk = minables[i];
                break;
            }
        }

        if (anchorChunk == null || anchorChunk.transform.parent == null)
            return;

        Transform mineRoot = anchorChunk.transform.parent;
        MeshCollider shellCollider = mineRoot.GetComponent<MeshCollider>();
        if (shellCollider == null)
            return;

        Bounds shellBounds = shellCollider.bounds;
        Minable centerChunk = anchorChunk;
        float closestDistance = float.MaxValue;

        for (int i = 0; i < minables.Length; i++)
        {
            Minable candidate = minables[i];
            if (!candidate.IsVoxelChunk || candidate.transform.parent != mineRoot)
                continue;

            MeshCollider chunkCollider = candidate.GetComponent<MeshCollider>();
            if (chunkCollider == null)
                continue;

            Vector3 offset = chunkCollider.bounds.center - shellBounds.center;
            float distance = offset.x * offset.x + offset.z * offset.z;
            if (distance < closestDistance)
            {
                closestDistance = distance;
                centerChunk = candidate;
            }
        }

        MeshCollider floorCollider = centerChunk.GetComponent<MeshCollider>();
        if (floorCollider == null)
            return;

        transform.position = new Vector3(
            shellBounds.center.x,
            floorCollider.bounds.max.y + 0.05f,
            shellBounds.center.z);
        yaw = 90f;
        pitch = 25f;
        ApplyLookRotation();
    }

    private void LockCursor()
    {
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
    }

    private void UnlockCursor()
    {
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    private void OnDisable()
    {
        StopCurrentMining();
        if (playerActionMap != null)
            playerActionMap.Disable();
        if (cursorAction != null)
            cursorAction.Disable();
        UnlockCursor();
    }

    private void OnDestroy()
    {
        rig?.Dispose();
        if (runtimeInputActions != null)
            Destroy(runtimeInputActions);
        if (cursorAction != null)
            cursorAction.Dispose();
    }
}
