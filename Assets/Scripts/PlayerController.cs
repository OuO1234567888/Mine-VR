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
    private InputActionMap playerActionMap;
    private InputAction moveAction;
    private InputAction lookAction;
    private InputAction attackAction;
    private InputAction jumpAction;
    private InputAction sprintAction;
    private HeldItemController heldItemController;
    private bool releaseAfterUse;
    public bool WaitingForRelease => releaseAfterUse && attackAction.IsPressed();
    public string HeldHint => WaitingForRelease ? "先放開左鍵或手把 X，再用礦鎬挖掘" :
        heldItemController == null ? null : heldItemController.CurrentItem switch
    {
        HeldItemController.Item.Pickaxe => TutorialGuide.MiningHint(this),
        HeldItemController.Item.Scanner => "已裝備探測器　按左鍵／X 啟用定位",
        HeldItemController.Item.Oxygen => "已裝備氧氣瓶　按左鍵／X 開啟防護",
        HeldItemController.Item.Antidote => "已裝備解毒劑　按左鍵／X 解毒",
        HeldItemController.Item.Dynamite => "已裝備炸藥　瞄準岩石後按左鍵／X",
        HeldItemController.Item.EmergencyReturn => "已裝備傳送器　按左鍵／X 回大廳",
        _ => null
    };
    private float yaw;
    private float pitch;
    private float verticalVelocity;
    private float nextMiningTime;
    private Gamepad vibratingPad;
    private float pulseUntil;
    public float Impact => Mathf.Clamp01((pulseUntil - Time.unscaledTime) / .12f);
    public bool OreImpact { get; private set; }

    private void EndPulse()
    {
        if (vibratingPad != null && vibratingPad.added) vibratingPad.SetMotorSpeeds(0, 0);
        vibratingPad = null;
        pulseUntil = 0;
    }

    private void OnApplicationFocus(bool focused)
    {
        if (!focused) EndPulse();
    }
    private Minable currentMiningTarget;
    private Minable aimedTarget;
    private Vector3 aimedCenter;
    private float aimedProgress;
    public int AimedPercent => IsAimingAtOre ? Mathf.RoundToInt(aimedProgress * 100) : 0;
    public bool AimsAtScan(Vector3 target) => IsAimingAtOre && (aimedCenter - target).sqrMagnitude < .0001f;
    public bool IsAimingAtOre => aimedTarget != null && isActiveAndEnabled &&
        !GameHUD.SupplyInput && GameManager.Instance.State == GameState.Playing;
    public bool InMiningRange(Vector3 point) =>
        (point - playerCamera.position).sqrMagnitude <= miningDistance * miningDistance;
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

        heldItemController = GetComponentInChildren<HeldItemController>(true);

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

        var playerTemplate = inputActions.FindActionMap("Player", false);
        if (playerTemplate == null)
        {
            Debug.LogError("InputActionAsset is missing the Player action map.", this);
            return false;
        }

        // Own only the gameplay map; the menu UI manages its own input state.
        playerActionMap = playerTemplate.Clone();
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

        return true;
    }

    private void OnEnable()
    {
        if (playerActionMap != null)
            playerActionMap.Enable();
    }

    private Vector3 spawnPosition;
    private float lastGroundHeight;
    private Vector3 safePosition;
    private readonly Collider[] obstacles = new Collider[16];
    private float nextClearanceCheck;
    public float Pitch => pitch;

    // Inset the probe to tolerate normal floor contact and controller skin width.
    private bool Blocked(Vector3 feet)
    {
        int count = Physics.OverlapCapsuleNonAlloc(feet + Vector3.up * .34f,
            feet + Vector3.up * 1.46f, .21f, obstacles, Physics.DefaultRaycastLayers,
            QueryTriggerInteraction.Ignore);
        for (int i = 0; i < count; i++)
        {
            var other = obstacles[i];
            if (!other.transform.IsChildOf(transform) && other.GetComponentInParent<OrePickup>() == null &&
                !Physics.GetIgnoreLayerCollision(gameObject.layer, other.gameObject.layer)) return true;
        }
        return false;
    }

    public void RestorePose(Vector3 feet, float heading, float tilt)
    {
        if (!float.IsFinite(feet.sqrMagnitude) || !float.IsFinite(heading) || !float.IsFinite(tilt) ||
            feet.y < spawnPosition.y - 30f || Blocked(feet))
        {
            ReturnToSpawn();
            return;
        }
        yaw = heading;
        pitch = Mathf.Clamp(tilt, -85f, 85f);
        verticalVelocity = 0;
        lastGroundHeight = feet.y;
        PlayerUtil.Teleport(transform, feet);
        ApplyLookRotation();
    }

    private void CheckClearance()
    {
        if (Time.time < nextClearanceCheck) return;
        nextClearanceCheck = Time.time + .2f;
        if (!Blocked(transform.position))
        {
            if (characterController.isGrounded) safePosition = transform.position;
            return;
        }
        if (Blocked(safePosition)) { ReturnToSpawn(); return; }
        StopCurrentMining();
        verticalVelocity = 0;
        lastGroundHeight = safePosition.y;
        PlayerUtil.Teleport(transform, safePosition);
        GameManager.Instance.ShowMessage("已脫困，返回最近安全位置");
    }

    private Vector3 lastJumpOrigin;
    private float lastJumpTime = float.NegativeInfinity;
    private float rescueHintAfter;

    public static bool RepeatedJump(Vector3 movement, float elapsed) =>
        elapsed >= 0 && elapsed <= 6f && Mathf.Abs(movement.y) < .45f &&
        movement.x * movement.x + movement.z * movement.z < 1.5f * 1.5f;

    public void ReturnToSpawn()
    {
        lastJumpTime = float.NegativeInfinity;
        StopCurrentMining();
        aimedTarget = null;
        verticalVelocity = 0f;
        lastGroundHeight = spawnPosition.y;
        PlayerUtil.Teleport(transform, spawnPosition);
        GameManager.Instance.ShowMessage("已返回本區起點");
    }

    private void Start()
    {
        SpawnNearGeneratedMine();
        safePosition = spawnPosition = transform.position;
        lastGroundHeight = spawnPosition.y;
        LockCursor();
    }

    private void Update()
    {
        // A gated input frame (including a resume click) must not reuse the last ray.
        aimedTarget = null;
        if (pulseUntil > 0 && (Time.unscaledTime >= pulseUntil || GameManager.Instance.State != GameState.Playing ||
            GameHUD.SupplyInput || !Application.isFocused)) EndPulse();
        if (GameHUD.SupplyInput || ShopUI.ConsumesInput || TutorialCompleteUI.ConsumesInput) { StopCurrentMining(); return; }
        if (GameManager.Instance.State != GameState.Playing) { StopCurrentMining(); return; }
        // 以最後站穩的高度為準，往下走階梯不會誤判為掉出地圖。
        if (transform.position.y < lastGroundHeight - 30f)
        {
            ReturnToSpawn();
            return;
        }
        CheckClearance();
        if (characterController.isGrounded) lastGroundHeight = transform.position.y;
        // Ignore the resume click or A button so it cannot also swing or jump.
        if (GameManager.Instance.LastResumeFrame == Time.frameCount) return;

        // A headless player has no OS cursor to capture. Keep the normal input
        // and cooldown checks for the virtual controller used in package tests.
        if (Cursor.lockState != CursorLockMode.Locked && !Application.isBatchMode)
        {
            StopCurrentMining();
            if (attackAction.WasPressedThisFrame())
                LockCursor();
            return;
        }

        UpdateLook();
        UpdateMovement();
        UpdateMining();
    }

    // Keep full-speed turns while giving the middle of the stick more room for aiming.
    public static Vector2 ShapeStickLook(Vector2 input)
    {
        float amount = Mathf.Clamp01(input.magnitude);
        return input * (.45f + .55f * amount);
    }

    private void UpdateLook()
    {
        Vector2 lookInput = lookAction.ReadValue<Vector2>();
        bool isPointerInput = lookAction.activeControl != null &&
            lookAction.activeControl.device is Pointer;
        float lookScale = isPointerInput
            ? mouseLookSensitivity * (PlaySettings.Mouse / 100f)
            : gamepadLookSensitivity * (PlaySettings.Stick / 100f) * Time.deltaTime;

        if (!isPointerInput) lookInput = ShapeStickLook(lookInput);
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
        Vector2 moveInput = moveAction.ReadValue<Vector2>();

        if (moveInput.sqrMagnitude > 1f)
            moveInput.Normalize();

        float speed = moveSpeed;
        if (sprintAction.IsPressed())
            speed *= sprintMultiplier;

        if (characterController.isGrounded)
        {
            if (verticalVelocity < 0f)
                verticalVelocity = -2f;

            if (jumpAction.WasPressedThisFrame())
            {
                if (Time.time >= rescueHintAfter && GameManager.Instance.CurrentLevel != null &&
                    RepeatedJump(transform.position - lastJumpOrigin, Time.time - lastJumpTime))
                {
                    GameManager.Instance.ShowMessage("卡住了？Esc 選返回起點，或按 Start 再按 X");
                    rescueHintAfter = Time.time + 20f;
                }
                lastJumpOrigin = transform.position;
                lastJumpTime = Time.time;
                verticalVelocity = Mathf.Sqrt(jumpHeight * -2f * gravity);
            }
        }

        verticalVelocity += gravity * Time.deltaTime;
        Vector3 horizontalVelocity = transform.right * moveInput.x + transform.forward * moveInput.y;
        Vector3 velocity = horizontalVelocity * speed + Vector3.up * verticalVelocity;
        characterController.Move(velocity * Time.deltaTime);
    }

    private RaycastHit CrosshairHit(Vector3 direction, float range)
    {
        var origin = playerCamera.position + direction * .1f;
        int count = Physics.RaycastNonAlloc(origin, direction, miningHits, range,
            Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        return ClosestMiningHit(count);
    }

    // Aiming at the centre of a buried cube can hit the lip of the shaft.
    // These probes only position the marker. They never redirect a pickaxe swing.
    public bool TryVisibleOreSurface(Minable ore, out Vector3 surface)
    {
        var center = ore.transform.position;
        var top = center + Vector3.up * .49f;
        var across = Vector3.ProjectOnPlane(center - playerCamera.position, Vector3.up).normalized;
        bool Visible(Vector3 point, out Vector3 result)
        {
            Vector3 offset = point - playerCamera.position;
            var hit = CrosshairHit(offset.normalized, offset.magnitude);
            result = hit.point;
            return hit.collider != null && hit.collider.GetComponentInParent<Minable>() == ore;
        }
        if (Visible(top, out surface) || Visible(top + across * .38f, out surface) ||
            Visible(center, out surface)) return true;
        surface = top;
        return false;
    }

    private void UpdateMining()
    {
        if (releaseAfterUse)
        {
            if (attackAction.IsPressed()) return;
            releaseAfterUse = false;
        }
        if (heldItemController != null &&
            heldItemController.CurrentItem != HeldItemController.Item.Pickaxe)
        {
            StopCurrentMining();

            if (!attackAction.WasPressedThisFrame())
                return;

            Supply supply;
            switch (heldItemController.CurrentItem)
            {
                case HeldItemController.Item.Antidote:
                    supply = Supply.Antidote;
                    break;
                case HeldItemController.Item.Oxygen:
                    supply = Supply.Oxygen;
                    break;
                case HeldItemController.Item.Dynamite:
                    supply = Supply.Charge;
                    break;
                case HeldItemController.Item.Scanner:
                    supply = Supply.Scanner;
                    break;
                case HeldItemController.Item.EmergencyReturn:
                    supply = Supply.Return;
                    break;
                default:
                    return;
            }

            GameManager supplyManager = GameManager.Instance;
            if (supplyManager.UseSupply(supply, out string message))
            {
                // After using a supply, require a fresh press before swinging the pickaxe.
                heldItemController.Equip(HeldItemController.Item.Pickaxe);
                releaseAfterUse = true;
            }
            supplyManager.ShowMessage(message);
            return;
        }
        Vector3 direction = playerCamera.forward;
        // Prefer the crosshair. A wider cast alone can clip the edge of an adjacent block.
        RaycastHit hit = CrosshairHit(direction, miningDistance);
        if (hit.collider == null)
        {
            Vector3 origin = playerCamera.position + direction * .1f;
            int hitCount = Physics.SphereCastNonAlloc(origin, miningAimRadius, direction, miningHits,
                miningDistance, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            hit = ClosestMiningHit(hitCount);
        }
        Minable target = hit.collider != null ? hit.collider.GetComponentInParent<Minable>() : null;
        if (target != null && target.TryMiningCenter(hit.point, hit.normal, out aimedCenter, out aimedProgress))
        {
            aimedTarget = target;
            // A pit wall may expose an ore's side before the rock above it breaks.
            // Use only a real hit. The scanner still enforces its timer and ore filter.
            if (!target.IsVoxelChunk && target.Mineral != null && GameManager.Instance.CurrentLevel?.Visit is { } visit)
                visit.exposedSample = target;
        }

        if (!attackAction.IsPressed() || aimedTarget == null)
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
        OreImpact = target.Mineral != null;
        pulseUntil = Time.unscaledTime + .12f;
        if (PlaySettings.Vibration && Application.isFocused && !PlayerBuildCheck.IsTest &&
            attackAction.activeControl?.device is Gamepad pad && pad.added)
        {
            vibratingPad = pad;
            pad.SetMotorSpeeds(OreImpact ? .24f : .12f, OreImpact ? .5f : .22f);
        }
        target.Hit(manager.MiningDamage, hit.point, hit.normal);
        // Breaking a cell rebuilds its collider. Reacquire the new surface next frame.
        if (!target.TryMiningCenter(hit.point, hit.normal, out var remaining, out aimedProgress) ||
            (remaining - aimedCenter).sqrMagnitude >= .0001f)
            aimedTarget = null;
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

        // The highest voxel in a chunk can be several metres above the floor
        // under its centre. Use the local surface and sync the controller.
        Vector3 origin = shellBounds.center;
        origin.y = floorCollider.bounds.max.y + .5f;
        bool PlaceAt(Vector3 point)
        {
            float surface = float.NegativeInfinity;
            var ray = new Ray(point, Vector3.down);
            foreach (var part in minables)
            {
                if (!part.IsVoxelChunk || part.transform.parent != mineRoot) continue;
                var mesh = part.GetComponent<MeshCollider>();
                if (mesh != null && mesh.Raycast(ray, out var hit, shellBounds.size.y + 1f))
                    surface = Mathf.Max(surface, hit.point.y);
            }
            if (!float.IsFinite(surface)) return false;
            point.y = surface + .05f;
            if (Blocked(point)) return false;
            PlayerUtil.Teleport(transform, point);
            return true;
        }

        Physics.SyncTransforms();
        bool placed = PlaceAt(origin);
        for (int ring = 1; !placed && ring <= 4; ring++)
            for (int x = -ring; !placed && x <= ring; x++)
                for (int z = -ring; !placed && z <= ring; z++)
                    if (Mathf.Max(Mathf.Abs(x), Mathf.Abs(z)) == ring)
                        placed = PlaceAt(origin + new Vector3(x, 0, z) * .5f);
        if (!placed) PlayerUtil.Teleport(transform, origin);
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
        EndPulse();
        StopCurrentMining();
        if (playerActionMap != null)
            playerActionMap.Disable();
        UnlockCursor();
    }

    private void OnDestroy()
    {
        playerActionMap?.Dispose();
    }
    private RaycastHit ClosestMiningHit(int hitCount)
    {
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

        return hit;
    }
}
