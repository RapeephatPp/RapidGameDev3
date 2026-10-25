using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class PlayerTray : MonoBehaviour
{
    [Header("Tray Capacity")]
    [Tooltip("Total available slots on the head tray (default: 3)")]
    [SerializeField] private int maxSlots = 3;

    [Header("Tray Hierarchy & Auto-Hide")]
    [Tooltip("Transform of the Tray GameObject on the head")]
    [SerializeField] private Transform trayTransform;
    [Tooltip("SpriteRenderer of the Tray board itself")]
    [SerializeField] private SpriteRenderer trayRenderer;
    [Tooltip("Slot renderers placed on top of the tray")]
    [SerializeField] private SpriteRenderer[] slotRenderers;
    [Tooltip("Dedicated renderer for the large Odd Cup (occupies entire tray)")]
    [SerializeField] private SpriteRenderer oddCupRenderer;
    [Tooltip("Hide tray from head when carrying 0 drinks")]
    [SerializeField] private bool autoHideWhenEmpty = true;

    [Header("Simulated Tray & Cup Physics")]
    [Tooltip("Half-width of the tray board before a sliding cup falls off the edge")]
    [SerializeField] private float trayHalfWidth = 0.48f;
    [Tooltip("Minimum spacing between cups on the tray before they clink together")]
    [SerializeField] private float cupCollisionSpacing = 0.20f;
    [Tooltip("Relative impact speed when cups collide or slam that causes cracking")]
    [SerializeField] private float clinkCrackSpeedThreshold = 0.55f;
    [Tooltip("Maximum angle before the tray tips over critically")]
    [SerializeField] private float maxTrayAngle = 44f;

    [Header("Pyramid Balance & Grace")]
    [Tooltip("Duration in seconds of temporary fall protection when a pyramid tray is picked up")]
    [SerializeField] private float pyramidPickupGraceDuration = 1.0f;

    [Header("Legacy / UI Wobble Gauge Mapping")]
    [SerializeField] private float maxWobble = 100f;

    [Header("Audio (Optional)")]
    [SerializeField] private AudioSource audioSource;
    [SerializeField] private AudioClip defaultBreakSfx;
    [SerializeField] private AudioClip defaultClinkSfx;

    // References
    private PlayerMovement movement;
    private Quaternion originalTrayRotation = Quaternion.identity;
    private Vector3 originalTrayLocalPos = Vector3.zero;

    // Runtime state
    private readonly List<Cup> cups = new List<Cup>();
    private TrayOrder currentTrayOrder = null;
    private float currentWobble = 0f;
    private float trayAngleZ = 0f;          // Positive = tilted Left, Negative = tilted Right
    private float trayAngularVel = 0f;      // Degrees per second
    private float trayBobOffsetY = 0f;      // Vertical spring offset of the tray board
    private float trayBobVelY = 0f;         // Vertical spring velocity of the tray board
    private float smoothedVelX = 0f;
    private float smoothedAccelX = 0f;
    private float lastPlayerVelY = 0f;
    private float walkCycleTimer = 0f;
    private int lastFacingDir = 1;
    private float stairTeleportGraceTimer = 0f;
    private float pyramidPickupGraceTimer = 0f;
    private float lastRoughLandingNotifyTime = -10f;
    private float lastJumpTime = -10f;
    private float lastLandTime = -10f;
    private int consecutiveJumpCount = 0;
    private float panicSweatTimer = 0f;

    // Events
    public event Action<float, float> OnWobbleChanged; // current, max
    public event Action<Cup> OnCupAdded;
    public event Action<Cup> OnCupDelivered;
    public event Action<Cup> OnCupDamaged;
    public event Action<Cup> OnCupBroken;

    public int MaxSlots => maxSlots;
    public int CupCount => cups.Count;
    public float CurrentWobble => currentWobble;
    public float MaxWobble => maxWobble;
    public float TrayAngle => trayAngleZ;
    public bool HasOddCup => cups.Count > 0 && cups[0].Data != null && cups[0].Data.CupType == CupType.OddCup;
    public bool IsTrayVisible => trayRenderer != null && trayRenderer.enabled;
    public Transform TrayTransform => trayTransform;
    public bool IsPyramidPickupProtected => IsCarryingPyramid && pyramidPickupGraceTimer > 0f;
    public float PyramidPickupGraceTimer => pyramidPickupGraceTimer;
    public int FacingDirection => movement != null ? movement.FacingDirection : lastFacingDir;

    public int UsedSlots
    {
        get
        {
            int total = 0;
            foreach (var cup in cups)
            {
                total += cup.Data != null ? cup.Data.SlotsRequired : 1;
            }
            return total;
        }
    }

    public static PlayerTray Instance { get; private set; }

    public bool HasDrinks => cups.Count > 0;
    public TrayOrder CurrentTrayOrder => currentTrayOrder;
    public IReadOnlyList<Cup> Cups => cups;

    private void Awake()
    {
        Instance = this;
        movement = GetComponent<PlayerMovement>();
        if (movement == null) movement = GetComponentInParent<PlayerMovement>();

        if (audioSource == null)
        {
            audioSource = GetComponent<AudioSource>();
        }

        ResolveHierarchyReferences();
        EnsureVisualSlots();

        if (trayTransform == null)
        {
            Debug.LogError($"[PlayerTray] 'trayTransform' is missing on '{name}'! Drink balancing and tray display will fail.", this);
        }
        if (slotRenderers == null || slotRenderers.Length == 0)
        {
            Debug.LogWarning($"[PlayerTray] 'slotRenderers' is empty on '{name}'. Cups will not render visually on the tray.", this);
        }

        if (trayTransform != null)
        {
            originalTrayRotation = trayTransform.localRotation;
            originalTrayLocalPos = trayTransform.localPosition;
        }

        if (movement != null)
        {
            lastFacingDir = movement.FacingDirection;
            movement.OnJumped += HandlePlayerJumped;
            movement.OnLanded += HandlePlayerLanded;
        }

        UpdateVisualSlots();
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
        if (movement != null)
        {
            movement.OnJumped -= HandlePlayerJumped;
            movement.OnLanded -= HandlePlayerLanded;
        }
    }

    /// <summary>
    /// Called immediately before/after teleporting between floors at a staircase so
    /// teleport position deltas or ceiling contacts never jolt or break cups on the tray.
    /// </summary>
    public void NotifyStairTeleport()
    {
        stairTeleportGraceTimer = 0.45f;
        smoothedVelX = 0f;
        smoothedAccelX = 0f;
        lastPlayerVelY = 0f;
        trayAngularVel *= 0.2f;
        trayBobOffsetY = 0f;
        trayBobVelY = 0f;
        for (int i = 0; i < cups.Count; i++)
        {
            cups[i].SlideVelocity *= 0.2f;
            cups[i].HopOffsetY = 0f;
            cups[i].HopVelocityY = 0f;
            cups[i].AirTiltAngle = 0f;
            cups[i].EdgeTeeterTimer = 0f;
        }
    }

    private void HandlePlayerJumped(bool isDoubleJump)
    {
        if (cups.Count == 0 || stairTeleportGraceTimer > 0f) return;

        float timeSinceLastJump = Time.time - lastJumpTime;
        if (timeSinceLastJump < 0.62f)
        {
            consecutiveJumpCount++;
        }
        else
        {
            consecutiveJumpCount = 1;
        }
        lastJumpTime = Time.time;

        // Repeated jump spam builds destructive angular resonance!
        float spamResonance = 1f + Mathf.Clamp(consecutiveJumpCount - 1, 0, 4) * 0.42f;

        float playerSpeedX = movement != null ? movement.Velocity.x : 0f;
        float absSpeedX = Mathf.Abs(playerSpeedX);
        float speedRatio = Mathf.Clamp01(absSpeedX / 6.5f);

        // Tray dips down briefly on takeoff then springs up
        trayBobVelY = (isDoubleJump ? -0.95f : -0.72f) * spamResonance;

        // Jumping while moving or while the tray is already tilted swings the tray much harder!
        float tiltSide = Mathf.Abs(trayAngleZ) > 3f
            ? Mathf.Sign(trayAngleZ)
            : (Mathf.Abs(playerSpeedX) > 0.4f ? -Mathf.Sign(playerSpeedX) : (movement != null ? -movement.FacingDirection : 1f));

        float existingTiltFactor = 1f + Mathf.Clamp01(Mathf.Abs(trayAngleZ) / 20f) * 0.95f;
        float jumpAngularKick = (isDoubleJump ? 96f : 68f) * (0.65f + 0.65f * speedRatio) * existingTiltFactor * spamResonance;
        trayAngularVel += tiltSide * jumpAngularKick;

        for (int i = 0; i < cups.Count; i++)
        {
            Cup cup = cups[i];
            float cupWeight = cup.Data != null ? Mathf.Max(0.5f, cup.Data.WobbleWeightMultiplier) : 1f;
            float invSqrtWeight = 1f / Mathf.Sqrt(cupWeight);

            // Squash & stretch: stretch vertically on jump takeoff!
            cup.SquashStretchScale = new Vector2(0.82f, 1.25f);

            // Launch cups visibly upward above the tray!
            float baseHopVel = (isDoubleJump
                ? UnityEngine.Random.Range(1.52f, 1.95f)
                : UnityEngine.Random.Range(1.22f, 1.58f)) * (1f + (consecutiveJumpCount - 1) * 0.14f);
            cup.HopVelocityY = Mathf.Max(cup.HopVelocityY, baseHopVel * invSqrtWeight);
            cup.HopOffsetY = Mathf.Max(cup.HopOffsetY, 0.022f);

            // Horizontal drift impulse if jumping at speed or with a tilted tray
            float slopeDrift = -Mathf.Sin(trayAngleZ * Mathf.Deg2Rad) * (isDoubleJump ? 0.46f : 0.32f);
            float inertiaDrift = -Mathf.Clamp(playerSpeedX / 6.5f, -1f, 1f) * (isDoubleJump ? 0.30f : 0.20f);
            float spread = (cups.Count > 1) ? ((i - (cups.Count - 1) * 0.5f) * (isDoubleJump ? 0.18f : 0.11f)) : 0f;
            cup.SlideVelocity += (slopeDrift + inertiaDrift + spread) * invSqrtWeight * spamResonance;

            // Expressive mid-air tilt while floating
            float tiltDir = Mathf.Abs(cup.SlideVelocity) > 0.05f ? -Mathf.Sign(cup.SlideVelocity) : tiltSide;
            cup.AirTiltAngle = Mathf.Clamp(cup.AirTiltAngle + tiltDir * UnityEngine.Random.Range(14f, 25f), -32f, 32f);

            if (consecutiveJumpCount >= 2 && UnityEngine.Random.value < 0.6f)
            {
                SpawnSpillDroplets(GetCupWorldPosition(cup), cup.LiquidColor, UnityEngine.Random.Range(1, 3), new Vector2(cup.SlideVelocity, cup.HopVelocityY));
            }
        }

        if (cups.Count > 0)
        {
            PlayClink(cups[0].Data?.ClinkSound);
        }
    }

    private void HandlePlayerLanded(float fallSpeed)
    {
        if (cups.Count == 0 || stairTeleportGraceTimer > 0f) return;

        lastLandTime = Time.time;
        float landRatio = Mathf.Clamp01((fallSpeed - 2.0f) / 11.5f);
        if (landRatio <= 0.02f) return;

        // Tray compresses downward on landing impact and springs back up
        trayBobVelY -= Mathf.Lerp(0.85f, 2.1f, landRatio);

        float absAngle = Mathf.Abs(trayAngleZ);
        float playerSpeedX = movement != null ? Mathf.Abs(movement.Velocity.x) : 0f;
        bool isCarelessLanding = absAngle > 8.0f || playerSpeedX > 4.2f;

        float tiltSide = absAngle > 2.0f
            ? Mathf.Sign(trayAngleZ)
            : (movement != null && Mathf.Abs(movement.Velocity.x) > 0.3f ? -Mathf.Sign(movement.Velocity.x) : (UnityEngine.Random.value > 0.5f ? 1f : -1f));

        // Caution check: landing while the tray is tilted or while sprinting whips the tray hard
        float landingTorqueMult = isCarelessLanding ? Mathf.Lerp(75f, 175f, landRatio) : Mathf.Lerp(22f, 52f, landRatio);
        trayAngularVel += tiltSide * landingTorqueMult;

        float slopeSin = -Mathf.Sin(trayAngleZ * Mathf.Deg2Rad);

        for (int i = 0; i < cups.Count; i++)
        {
            Cup cup = cups[i];
            float cupWeight = cup.Data != null ? Mathf.Max(0.5f, cup.Data.WobbleWeightMultiplier) : 1f;
            float invSqrtWeight = 1f / Mathf.Sqrt(cupWeight);

            // Squash on landing!
            cup.SquashStretchScale = new Vector2(1.28f, 0.72f);

            // Cups bounce upward off the tray on touchdown!
            float bounceVel = Mathf.Lerp(0.85f, 1.85f, landRatio) * invSqrtWeight * UnityEngine.Random.Range(0.92f, 1.10f);
            cup.HopVelocityY = Mathf.Max(cup.HopVelocityY, bounceVel);
            cup.HopOffsetY = Mathf.Max(cup.HopOffsetY, 0.015f);

            // Downhill slide kick on landing if tray is not level
            float downhillKick = slopeSin * Mathf.Lerp(0.38f, 0.95f, landRatio);
            float offBalanceKick = isCarelessLanding ? (-tiltSide * Mathf.Lerp(0.18f, 0.44f, landRatio)) : 0f;
            cup.SlideVelocity += (downhillKick + offBalanceKick) * invSqrtWeight;
            cup.AirTiltAngle = Mathf.Clamp(-cup.SlideVelocity * 26f + (-tiltSide * 16f * landRatio), -32f, 32f);

            if (Mathf.Abs(cup.LocalX) > 0.30f && absAngle > 10f)
            {
                cup.EdgeTeeterTimer += landRatio * 0.36f;
            }

            if (landRatio > 0.35f)
            {
                SpawnSpillDroplets(GetCupWorldPosition(cup), cup.LiquidColor, UnityEngine.Random.Range(1, 3), new Vector2(cup.SlideVelocity, cup.HopVelocityY));
            }
        }

        if (cups.Count > 0)
        {
            PlayClink(cups[0].Data?.ClinkSound);
        }

        if (absAngle > 15f && landRatio > 0.40f && Time.time - lastRoughLandingNotifyTime > 1.8f)
        {
            lastRoughLandingNotifyTime = Time.time;
            SaloonHUD.ShowNotification("⚠️ ROUGH LANDING! LEVEL YOUR TRAY BEFORE LANDING!", new Color(1f, 0.72f, 0.25f));
        }
    }

    private void ResolveHierarchyReferences()
    {
        if (trayTransform == null)
        {
            Transform found = transform.Find("Tray");
            if (found != null) trayTransform = found;
        }

        if (trayRenderer == null && trayTransform != null)
        {
            trayRenderer = trayTransform.GetComponent<SpriteRenderer>();
        }
    }

    private void EnsureVisualSlots()
    {
        if (trayTransform == null) return;

        int totalSlots = Mathf.Max(6, maxSlots);
        var slotsList = new List<SpriteRenderer>();

        float[] defaultOffsets = new float[] { -0.22f, 0f, 0.22f, -0.11f, 0.11f, 0f };
        int cupSortingOrder = (trayRenderer != null) ? trayRenderer.sortingOrder + 2 : 3;

        for (int i = 0; i < totalSlots; i++)
        {
            string slotName = $"CupSlot_{i}";
            Transform existing = trayTransform.Find(slotName);
            float xOff = i < defaultOffsets.Length ? defaultOffsets[i] : 0f;
            if (existing == null)
            {
                GameObject slotGo = new GameObject(slotName);
                slotGo.transform.SetParent(trayTransform, false);
                slotGo.transform.localPosition = new Vector3(xOff, 0.22f, 0f);
                SpriteRenderer sr = slotGo.AddComponent<SpriteRenderer>();
                sr.sortingOrder = cupSortingOrder;
                slotsList.Add(sr);
            }
            else
            {
                existing.localPosition = new Vector3(xOff, 0.22f, 0f);
                SpriteRenderer sr = existing.GetComponent<SpriteRenderer>();
                if (sr == null) sr = existing.gameObject.AddComponent<SpriteRenderer>();
                sr.sortingOrder = cupSortingOrder;
                slotsList.Add(sr);
            }
        }
        slotRenderers = slotsList.ToArray();

        if (oddCupRenderer == null)
        {
            Transform existingOdd = trayTransform.Find("OddCupSlot");
            if (existingOdd == null)
            {
                GameObject oddGo = new GameObject("OddCupSlot");
                oddGo.transform.SetParent(trayTransform, false);
                oddGo.transform.localPosition = new Vector3(0f, 0.35f, 0f);
                oddCupRenderer = oddGo.AddComponent<SpriteRenderer>();
                oddCupRenderer.sortingOrder = cupSortingOrder;
            }
            else
            {
                oddCupRenderer = existingOdd.GetComponent<SpriteRenderer>();
                if (oddCupRenderer == null) oddCupRenderer = existingOdd.gameObject.AddComponent<SpriteRenderer>();
                oddCupRenderer.sortingOrder = cupSortingOrder;
            }
        }
        else
        {
            oddCupRenderer.sortingOrder = cupSortingOrder;
        }
    }

    private void Update()
    {
        SimulateTrayAndCupsPhysics(Time.deltaTime);
    }

    private void SimulateTrayAndCupsPhysics(float dt)
    {
        if (dt <= 0.0001f) return;

        if (stairTeleportGraceTimer > 0f)
        {
            stairTeleportGraceTimer -= dt;
        }

        if (pyramidPickupGraceTimer > 0f)
        {
            pyramidPickupGraceTimer -= dt;
            if (pyramidPickupGraceTimer < 0f) pyramidPickupGraceTimer = 0f;
        }

        bool isGrounded = movement == null || movement.IsGrounded;
        float targetVelX = movement != null ? movement.Velocity.x : 0f;
        float targetVelY = movement != null ? movement.Velocity.y : 0f;

        if (stairTeleportGraceTimer > 0f)
        {
            smoothedVelX = targetVelX;
            smoothedAccelX = 0f;
            lastPlayerVelY = targetVelY;
        }

        float prevVelX = smoothedVelX;
        smoothedVelX = Mathf.Lerp(smoothedVelX, targetVelX, Mathf.Clamp01(dt * 22f));
        float rawAccelX = stairTeleportGraceTimer > 0f ? 0f : (smoothedVelX - prevVelX) / dt;
        smoothedAccelX = Mathf.Lerp(smoothedAccelX, rawAccelX, Mathf.Clamp01(dt * 18f));

        float deltaVelY = stairTeleportGraceTimer > 0f ? 0f : (targetVelY - lastPlayerVelY);
        float verticalAccelY = deltaVelY / dt;
        lastPlayerVelY = targetVelY;

        // Detect snap turn (player flipping left/right while carrying drinks)
        int currentFacing = movement != null ? movement.FacingDirection : lastFacingDir;
        bool snappedTurn = (currentFacing != lastFacingDir);
        lastFacingDir = currentFacing;

        if (cups.Count == 0)
        {
            trayAngleZ = Mathf.MoveTowards(trayAngleZ, 0f, 160f * dt);
            trayAngularVel = 0f;
            trayBobOffsetY = Mathf.MoveTowards(trayBobOffsetY, 0f, 2f * dt);
            trayBobVelY = 0f;
            if (currentWobble > 0f)
            {
                currentWobble = 0f;
                OnWobbleChanged?.Invoke(0f, maxWobble);
            }
            if (trayTransform != null)
            {
                trayTransform.localRotation = originalTrayRotation;
                trayTransform.localPosition = originalTrayLocalPos;
            }
            return;
        }

        // Simulate vertical spring bob of the tray board itself
        float traySpringAccel = (-trayBobOffsetY * 65f) - (trayBobVelY * 9.5f);
        trayBobVelY += traySpringAccel * dt;
        trayBobOffsetY = Mathf.Clamp(trayBobOffsetY + trayBobVelY * dt, -0.11f, 0.14f);

        // Apply punchy snap-turn jolt when player reverses direction at speed
        if (snappedTurn && Mathf.Abs(targetVelX) > 1.2f && stairTeleportGraceTimer <= 0f)
        {
            float turnDir = -currentFacing;
            float airTurnMult = isGrounded ? 1f : 1.35f;
            trayAngularVel += turnDir * 95f * airTurnMult;
            for (int i = 0; i < cups.Count; i++)
            {
                cups[i].SlideVelocity += -turnDir * 0.36f * airTurnMult;
            }
        }

        // Walking step cadence creates visible, bouncy waiter-tray swing while moving on the ground
        float absSpeed = Mathf.Abs(targetVelX);
        float walkSwayTorque = 0f;
        float walkCupJostle = 0f;
        if (isGrounded && absSpeed > 0.3f)
        {
            float speedRatio = Mathf.Clamp01(absSpeed / 6.5f);
            walkCycleTimer += dt * Mathf.Lerp(7.5f, 13.5f, speedRatio);
            walkSwayTorque = Mathf.Sin(walkCycleTimer) * (78f * speedRatio);
            walkCupJostle = Mathf.Cos(walkCycleTimer) * (0.62f * speedRatio);
        }

        float weightTorqueMult = UpgradeManager.Instance != null ? UpgradeManager.Instance.CupWeightTorqueMultiplier : 1f;
        float slideSpeedMult = UpgradeManager.Instance != null ? UpgradeManager.Instance.CupSlideSpeedMultiplier : 1f;
        float frictionMult = UpgradeManager.Instance != null ? UpgradeManager.Instance.TrayFrictionMultiplier : 1f;

        // 1. Calculate Center of Mass (CoM) of all cups on the tray
        float weightedSumX = 0f;
        for (int i = 0; i < cups.Count; i++)
        {
            float w = (cups[i].Data != null ? cups[i].Data.WobbleWeightMultiplier : 1f) * weightTorqueMult;
            weightedSumX += cups[i].LocalX * w;
        }

        // 2. High-Impact Swinging Tray Physics
        // While airborne (!isGrounded), the player has no solid footing: self-leveling hand spring is weaker
        // and horizontal air-steering destabilizes the tray much more strongly!
        bool isPyramidOrder = cups.Count > 0 && currentTrayOrder != null && currentTrayOrder.OrderType == TrayOrderType.Pyramid;
        bool isPyramidProtected = isPyramidOrder && pyramidPickupGraceTimer > 0f;
        float effectiveMaxAngle = isPyramidOrder ? 28f : Mathf.Max(38f, maxTrayAngle);

        if (isPyramidProtected)
        {
            // Rapidly damp angular velocity and gently pull tray angle level during the 1-second pickup grace
            trayAngularVel = Mathf.MoveTowards(trayAngularVel, 0f, 65f * dt);
            trayAngleZ = Mathf.MoveTowards(trayAngleZ, 0f, 22f * dt);
        }
        else
        {
            float comHeightMult = isPyramidOrder ? 2.15f : 1.0f;
            float comTorque = -weightedSumX * (isGrounded ? 88f : 108f) * comHeightMult;
            float accelTorque = Mathf.Clamp(smoothedAccelX, -35f, 35f) * (isGrounded ? 9.5f : 13.2f) * comHeightMult;
            float handSpringTorque = -trayAngleZ * (isGrounded ? 25f : 13.5f);
            float dampingTorque = -trayAngularVel * (isGrounded ? 2.3f : 1.55f);

            trayAngularVel += (comTorque + accelTorque + walkSwayTorque + handSpringTorque + dampingTorque) * dt;
            trayAngleZ += trayAngularVel * dt;

            if (Mathf.Abs(trayAngleZ) >= effectiveMaxAngle)
            {
                trayAngleZ = Mathf.Sign(trayAngleZ) * effectiveMaxAngle;
                trayAngularVel *= -0.25f;
            }
        }

        if (trayTransform != null)
        {
            trayTransform.localRotation = originalTrayRotation * Quaternion.Euler(0f, 0f, trayAngleZ);
            trayTransform.localPosition = originalTrayLocalPos + new Vector3(0f, trayBobOffsetY, 0f);
        }

        // 3. Simulate Individual Cup Vertical Float (HopOffsetY) & Horizontal Sliding along the Tray
        float slopeGravityAccel = -Mathf.Sin(trayAngleZ * Mathf.Deg2Rad) * 3.4f * slideSpeedMult;
        float inertiaSlideAccel = -Mathf.Clamp(smoothedAccelX, -35f, 35f) * 0.082f * slideSpeedMult;
        float baseViscousDamping = 2.0f * frictionMult;

        const float cupGravity = 4.35f;
        const float maxHopHeight = 0.34f;

        // Zero-G apex lift when player decelerates upward / begins falling in mid-air
        float apexZeroGLift = (!isGrounded && verticalAccelY < -4f && targetVelY > -5.5f && stairTeleportGraceTimer <= 0f)
            ? Mathf.Clamp(-verticalAccelY * 0.045f, 0f, 1.35f)
            : 0f;

        for (int i = 0; i < cups.Count; i++)
        {
            Cup cup = cups[i];
            if (cup.ClinkCooldown > 0f)
            {
                cup.ClinkCooldown -= dt;
            }

            float cupWeight = cup.Data != null ? Mathf.Max(0.5f, cup.Data.WobbleWeightMultiplier) : 1f;
            float invSqrtWeight = 1f / Mathf.Sqrt(cupWeight);

            // --- 3A. Vertical Hop / Float Physics on the Tray ---
            if (apexZeroGLift > 0f)
            {
                cup.HopVelocityY += apexZeroGLift * invSqrtWeight * dt;
            }

            if (cup.HopOffsetY > 0f || cup.HopVelocityY > 0f)
            {
                cup.HopVelocityY -= cupGravity * dt;
                cup.HopOffsetY += cup.HopVelocityY * dt;

                if (cup.HopOffsetY > maxHopHeight)
                {
                    cup.HopOffsetY = maxHopHeight;
                    if (cup.HopVelocityY > 0f) cup.HopVelocityY *= 0.35f;
                }

                // Expressive mid-air wobble tilt while cup is floating above the tray
                float targetAirTilt = Mathf.Clamp((-cup.SlideVelocity * 24f) + (trayAngleZ * 0.45f), -30f, 30f);
                cup.AirTiltAngle = Mathf.Lerp(cup.AirTiltAngle, targetAirTilt, dt * 8f);

                // Cup Smackdown onto the tray board!
                if (cup.HopOffsetY <= 0f)
                {
                    float impactSpeed = -cup.HopVelocityY;
                    cup.HopOffsetY = 0f;

                    if (impactSpeed > 0.45f)
                    {
                        // Squash horizontally on smackdown!
                        cup.SquashStretchScale = new Vector2(1.24f, 0.76f);
                        // Secondary micro-bounce on the wooden tray
                        cup.HopVelocityY = impactSpeed * 0.33f;
                    }
                    else
                    {
                        cup.HopVelocityY = 0f;
                    }

                    // Landing back onto a tilted tray converts vertical impact into downhill slide & tray torque!
                    if (impactSpeed > 0.32f && stairTeleportGraceTimer <= 0f)
                    {
                        float downhillSlideKick = -Mathf.Sin(trayAngleZ * Mathf.Deg2Rad) * impactSpeed * 0.65f;
                        cup.SlideVelocity += downhillSlideKick * invSqrtWeight;

                        // Off-center cup smackdown tilts the tray toward the side it landed on
                        trayAngularVel += -cup.LocalX * impactSpeed * 45f * cupWeight;

                        if (impactSpeed > 0.68f)
                        {
                            SpawnSpillDroplets(GetCupWorldPosition(cup), cup.LiquidColor, UnityEngine.Random.Range(1, 3), new Vector2(cup.SlideVelocity, 0.6f));
                        }

                        if (impactSpeed > 0.85f && cup.ClinkCooldown <= 0f)
                        {
                            cup.ClinkCooldown = 0.32f;
                            PlayClink(cup.Data?.ClinkSound);
                        }

                        // If cup smacks down right on the rim while tray is tilted outward, add teeter danger!
                        if (Mathf.Abs(cup.LocalX) > 0.30f && (-trayAngleZ * Mathf.Sign(cup.LocalX)) > 8f)
                        {
                            cup.EdgeTeeterTimer += impactSpeed * 0.25f;
                        }
                    }
                }
            }
            else
            {
                cup.HopOffsetY = 0f;
                cup.HopVelocityY = 0f;
                cup.AirTiltAngle = Mathf.MoveTowards(cup.AirTiltAngle, 0f, 95f * dt);
            }

            // --- 3B. Horizontal Sliding Physics ---
            // While floating above the tray (IsAirborneOnTray), the cup isn't touching the wood surface:
            // centering groove force vanishes and friction drops drastically so airborne cups drift freely!
            bool cupAirborne = cup.IsAirborneOnTray;
            float targetSlotX;
            if (isPyramidOrder)
            {
                if (cup.LayerIndex == 0)
                {
                    int baseIdx = Mathf.Clamp(i, 0, 2);
                    targetSlotX = (baseIdx - 1) * 0.22f; // -0.22, 0, 0.22
                }
                else if (cup.LayerIndex == 1)
                {
                    float leftBaseX = (cups.Count > 0) ? cups[0].LocalX : -0.22f;
                    float midBaseX = (cups.Count > 1) ? cups[1].LocalX : 0f;
                    float rightBaseX = (cups.Count > 2) ? cups[2].LocalX : 0.22f;
                    targetSlotX = (i == 3) ? (leftBaseX + midBaseX) * 0.5f : (midBaseX + rightBaseX) * 0.5f;
                }
                else
                {
                    float midLeftX = (cups.Count > 3) ? cups[3].LocalX : -0.11f;
                    float midRightX = (cups.Count > 4) ? cups[4].LocalX : 0.11f;
                    targetSlotX = (midLeftX + midRightX) * 0.5f;
                }
            }
            else
            {
                targetSlotX = (cups.Count == 1) ? 0f : ((i - (cups.Count - 1) * 0.5f) * 0.20f);
            }

            float levelFactor = cupAirborne ? 0f : Mathf.Clamp01(1f - (Mathf.Abs(trayAngleZ) / 16f));
            float centeringAccel = (targetSlotX - cup.LocalX) * 1.45f * levelFactor;

            // Counter-Steer Catch Bonus: if cup is near the rim and player accelerates/steers to catch it,
            // give a responsive inward restoring pull & tilt recovery!
            float counterSteerCatch = 0f;
            if (Mathf.Abs(cup.LocalX) > 0.24f)
            {
                float side = Mathf.Sign(cup.LocalX);
                if (inertiaSlideAccel * side < -0.04f)
                {
                    counterSteerCatch = inertiaSlideAccel * 0.78f;
                    trayAngularVel += side * Mathf.Abs(inertiaSlideAccel) * 8f * dt;
                }
            }

            if (isPyramidProtected)
            {
                // Firm formation stabilization during 1-second pickup grace
                cup.HopOffsetY = 0f;
                cup.HopVelocityY = 0f;
                cup.AirTiltAngle = 0f;
                cup.EdgeTeeterTimer = 0f;
                cup.SlideVelocity = Mathf.MoveTowards(cup.SlideVelocity, 0f, 6.0f * dt);
                cup.LocalX = Mathf.MoveTowards(cup.LocalX, targetSlotX, 1.8f * dt);
            }
            else
            {
                float layerInertiaMult = 1.0f + (cup.LayerIndex * 0.55f);
                float effectiveSlopeAccel = cupAirborne ? (slopeGravityAccel * 0.65f) : slopeGravityAccel;
                float effectiveInertiaAccel = (cupAirborne ? (inertiaSlideAccel * 1.25f) : inertiaSlideAccel) * layerInertiaMult;
                float totalCupAccel = effectiveSlopeAccel + centeringAccel + counterSteerCatch + ((effectiveInertiaAccel + walkCupJostle) * invSqrtWeight);

                float effectiveDamping = cupAirborne ? (baseViscousDamping * 0.28f) : baseViscousDamping;
                cup.SlideVelocity += totalCupAccel * dt;
                cup.SlideVelocity *= Mathf.Exp(-effectiveDamping * dt);
                cup.LocalX += cup.SlideVelocity * dt;
            }
        }

        // 4. Resolve Cup-to-Cup Collisions using each cup's actual BoxCollider2D width!
        if (cups.Count > 1)
        {
            for (int i = 0; i < cups.Count - 1; i++)
            {
                for (int j = i + 1; j < cups.Count; j++)
                {
                    Cup cupA = cups[i];
                    Cup cupB = cups[j];

                    // Only collide horizontally with cups in the same layer
                    if (cupA.LayerIndex != cupB.LayerIndex) continue;

                    float deltaX = cupB.LocalX - cupA.LocalX;
                    float absDist = Mathf.Abs(deltaX);

                    float minSpacing = Mathf.Max(0.18f, (cupA.ColliderSize.x + cupB.ColliderSize.x) * 0.46f);

                    if (absDist < minSpacing)
                    {
                        float sign = deltaX >= 0f ? 1f : -1f;
                        float overlap = minSpacing - absDist;
                        cupA.LocalX -= sign * (overlap * 0.5f);
                        cupB.LocalX += sign * (overlap * 0.5f);

                        float relativeSpeed = Mathf.Abs(cupA.SlideVelocity - cupB.SlideVelocity);
                        float avgVel = (cupA.SlideVelocity + cupB.SlideVelocity) * 0.5f;
                        cupA.SlideVelocity = avgVel - sign * relativeSpeed * 0.4f;
                        cupB.SlideVelocity = avgVel + sign * relativeSpeed * 0.4f;

                        if (relativeSpeed >= 0.92f && cupA.ClinkCooldown <= 0f && cupB.ClinkCooldown <= 0f && stairTeleportGraceTimer <= 0f && !isPyramidProtected)
                        {
                            cupA.ClinkCooldown = 0.65f;
                            cupB.ClinkCooldown = 0.65f;

                            Cup victim = Mathf.Abs(cupA.SlideVelocity) >= Mathf.Abs(cupB.SlideVelocity) ? cupA : cupB;
                            InflictPhysicalImpactOnCup(victim, "💥 CUPS CLINKED HARD! GLASS CRACKED!");
                        }
                    }
                }
            }
        }

        // 5. Tray Rim Bumper & Spillover (Airborne cups slide over the rim; grounded cups teeter tightly!)
        float rimLimit = 0.42f;
        float maxTeeterDuration = 0.68f; // Tightened from 1.45f!

        float absAngleZ = Mathf.Abs(trayAngleZ);
        bool isCriticallyTilted = absAngleZ > 33f;

        for (int i = cups.Count - 1; i >= 0; i--)
        {
            Cup cup = cups[i];
            if (cup.IsBroken) continue;

            if (isPyramidProtected)
            {
                // Absolute fall immunity & rim buffer during the 1-second pickup grace!
                cup.EdgeTeeterTimer = 0f;
                cup.LocalX = Mathf.Clamp(cup.LocalX, -rimLimit * 0.90f, rimLimit * 0.90f);
                continue;
            }

            float absX = Mathf.Abs(cup.LocalX);
            float side = Mathf.Sign(cup.LocalX);
            bool isAboveRim = cup.HopOffsetY > 0.030f;

            // If the cup is floating in the air above the rim, the wooden bumper does not hold it!
            if (isAboveRim)
            {
                if (absX >= rimLimit * 1.05f)
                {
                    // Cup flew right over the rim in mid-air!
                    HandleCupFallOffEdge(cup);
                    continue;
                }
            }
            else if (isCriticallyTilted && side == -Mathf.Sign(trayAngleZ) && absX > 0.36f)
            {
                // Extreme tilt: downhill cups rapidly spill over the rim
                cup.EdgeTeeterTimer += dt * 3.5f;
                cup.SlideVelocity += side * 2.2f * dt;
                if (cup.EdgeTeeterTimer >= maxTeeterDuration * 0.65f || absX >= rimLimit * 1.05f)
                {
                    HandleCupFallOffEdge(cup);
                    continue;
                }
            }
            else if (absX >= rimLimit)
            {
                // Clamp cup against the raised wooden tray rim
                cup.LocalX = side * rimLimit;

                // Absorb outward velocity against the rim
                float outwardVel = cup.SlideVelocity * side;
                if (outwardVel > 0f)
                {
                    if (outwardVel > 0.70f && cup.ClinkCooldown <= 0f)
                    {
                        cup.ClinkCooldown = 0.40f;
                        PlayClink(cup.Data?.ClinkSound);
                        cup.EdgeTeeterTimer += 0.22f;
                        SpawnSpillDroplets(GetCupWorldPosition(cup), cup.LiquidColor, 2, new Vector2(cup.SlideVelocity, 1.2f));
                    }
                    cup.SlideVelocity = -side * Mathf.Min(0.12f, outwardVel * 0.20f);
                }

                // Check if tray is actively tipping downward toward this rim
                float outwardTiltDeg = -trayAngleZ * side; // Positive when tray tilts down toward 'side'
                float outwardForce = (slopeGravityAccel + inertiaSlideAccel) * side;

                // If the cup is also airborne right at the rim while the tray is tilted, teeter builds faster!
                float airborneRimBonus = cup.IsAirborneOnTray ? 1.4f : 1.0f;

                if ((outwardTiltDeg > 5.0f || outwardForce > 0.18f) && stairTeleportGraceTimer <= 0f)
                {
                    float tiltSeverity = Mathf.Lerp(0.95f, 2.5f, Mathf.InverseLerp(5.0f, effectiveMaxAngle, Mathf.Max(5.0f, outwardTiltDeg))) * airborneRimBonus;
                    cup.EdgeTeeterTimer += dt * tiltSeverity;
                    float ratio = Mathf.Clamp01(cup.EdgeTeeterTimer / maxTeeterDuration);
                    if (ratio > cup.PeakTeeterRatio) cup.PeakTeeterRatio = ratio;

                    // Spawn frantic panic droplets if teetering on the edge
                    if (ratio > 0.35f && UnityEngine.Random.value < 0.20f)
                    {
                        SpawnSpillDroplets(GetCupWorldPosition(cup), cup.LiquidColor, 1, new Vector2(side * 1.5f, 0.8f));
                    }

                    if (cup.EdgeTeeterTimer >= maxTeeterDuration)
                    {
                        HandleCupFallOffEdge(cup);
                        continue;
                    }
                }
                else
                {
                    // Slower decay so danger accumulates across multiple rapid jumps!
                    cup.EdgeTeeterTimer = Mathf.MoveTowards(cup.EdgeTeeterTimer, 0f, dt * 0.65f);
                    cup.SlideVelocity -= side * 0.22f * dt;
                }
            }
            else
            {
                // Cup is away from the rim -> gradual decay
                if (cup.EdgeTeeterTimer > 0f)
                {
                    cup.EdgeTeeterTimer = Mathf.MoveTowards(cup.EdgeTeeterTimer, 0f, dt * 0.75f);
                    if (cup.EdgeTeeterTimer <= 0.01f && cup.PeakTeeterRatio >= 0.55f)
                    {
                        cup.PeakTeeterRatio = 0f;
                        SaloonHUD.ShowNotification("✨ CLOSE SAVE! TRAY STEADIED!", new Color(0.45f, 1f, 0.65f));
                    }
                }
            }
        }

        // 6. Update Wobble Gauge (0..100) based on edge proximity, teeter danger, and airborne height
        float maxDangerRatio = 0f;
        for (int i = 0; i < cups.Count; i++)
        {
            float posRatio = (Mathf.Abs(cups[i].LocalX) / rimLimit) * 0.62f;
            float teeterRatio = Mathf.Clamp01(cups[i].EdgeTeeterTimer / maxTeeterDuration) * 0.35f;
            float airDanger = Mathf.Clamp01(cups[i].HopOffsetY / maxHopHeight) * 0.18f;
            float cupDanger = Mathf.Clamp01(posRatio + teeterRatio + airDanger);
            if (cupDanger > maxDangerRatio) maxDangerRatio = cupDanger;
        }
        float angleRatio = (Mathf.Abs(trayAngleZ) / Mathf.Max(1f, effectiveMaxAngle)) * 0.75f;
        float dangerRatio = Mathf.Clamp01(Mathf.Max(maxDangerRatio, angleRatio));
        currentWobble = dangerRatio * maxWobble;
        OnWobbleChanged?.Invoke(currentWobble, maxWobble);

        // Visual panic sweat drops popping when tray is in critical danger of tipping
        if (dangerRatio > 0.65f && HasDrinks)
        {
            panicSweatTimer -= Time.deltaTime;
            if (panicSweatTimer <= 0f)
            {
                panicSweatTimer = UnityEngine.Random.Range(0.25f, 0.42f);
                float sweatDir = (movement != null ? movement.FacingDirection : 1f);
                Vector3 headPos = transform.position + Vector3.up * 1.35f;
                ServeJuiceManager.Instance?.SpawnSweatDrop(headPos, sweatDir);
            }
        }
        else
        {
            panicSweatTimer = 0.1f;
        }

        // 7. Update visual positions on tray
        UpdateCupSlotPositionsOnTray(rimLimit, maxTeeterDuration);
    }

    private void UpdateCupSlotPositionsOnTray(float rimLimit, float maxTeeterDuration)
    {
        // Tray surface top is at ~0.0625f above tray center; place each cup flush using half its BoxCollider2D height!
        const float traySurfaceTopY = 0.0625f;
        float dt = Time.deltaTime;

        if (HasOddCup)
        {
            if (oddCupRenderer != null && cups.Count > 0)
            {
                Cup oddCup = cups[0];
                oddCup.SquashStretchScale = Vector2.MoveTowards(oddCup.SquashStretchScale, Vector2.one, dt * 4.2f);
                oddCupRenderer.transform.localScale = new Vector3(oddCup.SquashStretchScale.x, oddCup.SquashStretchScale.y, 1f);

                Transform liqChild = oddCupRenderer.transform.Find("liquid");
                if (liqChild != null)
                {
                    float slosh = Mathf.Clamp((trayAngleZ * 0.35f) + (oddCup.SlideVelocity * 24f), -28f, 28f);
                    liqChild.localRotation = Quaternion.Euler(0f, 0f, slosh);
                }

                float oddBaseY = traySurfaceTopY + (oddCup.ColliderSize.y * 0.5f) + oddCup.HopOffsetY;
                oddCupRenderer.transform.localPosition = new Vector3(oddCup.LocalX, oddBaseY, 0f);
                UpdateCupRendererCrackVisual(oddCupRenderer, oddCup, rimLimit, maxTeeterDuration);
            }
            return;
        }

        if (slotRenderers == null) return;
        int baseOrder = (trayRenderer != null) ? trayRenderer.sortingOrder + 2 : 3;

        for (int i = 0; i < cups.Count && i < slotRenderers.Length; i++)
        {
            SpriteRenderer sr = slotRenderers[i];
            if (sr == null) continue;

            Cup cup = cups[i];
            float layerYOffset = 0f;
            if (cup.LayerIndex == 1) layerYOffset = cup.ColliderSize.y * 0.85f;
            else if (cup.LayerIndex == 2) layerYOffset = cup.ColliderSize.y * 1.70f;

            float baseCupY = traySurfaceTopY + (cup.ColliderSize.y * 0.5f) + layerYOffset;
            sr.sortingOrder = baseOrder + cup.LayerIndex * 2;
            float teeterRatio = Mathf.Clamp01(cup.EdgeTeeterTimer / Mathf.Max(0.1f, maxTeeterDuration));

            // Squash & stretch recovery
            cup.SquashStretchScale = Vector2.MoveTowards(cup.SquashStretchScale, Vector2.one, dt * 4.2f);
            sr.transform.localScale = new Vector3(cup.SquashStretchScale.x, cup.SquashStretchScale.y, 1f);

            // Dynamic liquid slosh inside glass cups
            Transform liquidChild = sr.transform.Find("liquid");
            if (liquidChild != null)
            {
                float slosh = Mathf.Clamp((trayAngleZ * 0.35f) + (cup.SlideVelocity * 24f), -28f, 28f);
                liquidChild.localRotation = Quaternion.Euler(0f, 0f, slosh);
            }

            // Subtle vertical hop when sliding or teetering on the rim + full jump/landing float height (HopOffsetY)!
            float speedHop = Mathf.Abs(Mathf.Sin(Time.time * 18f)) * Mathf.Clamp01(Mathf.Abs(cup.SlideVelocity) * 0.6f) * 0.032f;
            // Dramatic outward hang past the rim when teetering!
            float teeterHangX = (teeterRatio > 0.05f) ? (Mathf.Sign(cup.LocalX) * teeterRatio * 0.088f) : 0f;
            float teeterJitterX = teeterRatio > 0.1f ? Mathf.Sin(Time.time * 48f) * (0.022f * teeterRatio) : 0f;
            float teeterLiftY = teeterRatio * 0.052f;
            sr.transform.localPosition = new Vector3(cup.LocalX + teeterHangX + teeterJitterX, baseCupY + cup.HopOffsetY + speedHop + teeterLiftY, 0f);
            UpdateCupRendererCrackVisual(sr, cup, rimLimit, maxTeeterDuration);
        }
    }

    private void UpdateCupRendererCrackVisual(SpriteRenderer sr, Cup cup, float rimLimit, float maxTeeterDuration = 0.68f)
    {
        if (sr == null || cup == null) return;

        sr.sprite = cup.GetCurrentSprite();

        float edgeFactor = cup.LocalX / Mathf.Max(0.1f, rimLimit);
        float slideTilt = -cup.SlideVelocity * 16f;
        float airTilt = cup.IsAirborneOnTray ? cup.AirTiltAngle : (cup.AirTiltAngle * 0.35f);
        float teeterRatio = Mathf.Clamp01(cup.EdgeTeeterTimer / Mathf.Max(0.1f, maxTeeterDuration));

        float teeterAngle = 0f;
        if (Mathf.Abs(edgeFactor) > 0.70f || teeterRatio > 0.05f)
        {
            float rimProximity = Mathf.Clamp01((Mathf.Abs(edgeFactor) - 0.70f) / 0.30f);
            float combinedTeeter = Mathf.Max(rimProximity * 0.45f, teeterRatio);
            float wobblePulse = teeterRatio > 0.1f ? Mathf.Sin(Time.time * 36f) * (10f * teeterRatio) : 0f;
            teeterAngle = (-Mathf.Sign(cup.LocalX) * combinedTeeter * 48f) + wobblePulse;
        }

        float totalVisualAngle = slideTilt + airTilt + teeterAngle;

        if (teeterRatio > 0.25f)
        {
            // Flash warm orange-red warning when cup is teetering on the rim about to tip over!
            float pulse = 0.5f + 0.5f * Mathf.Sin(Time.time * 24f);
            sr.color = Color.Lerp(Color.white, new Color(1f, 0.42f, 0.28f, 1f), pulse * 0.75f);
            sr.transform.localRotation = Quaternion.Euler(0f, 0f, totalVisualAngle);
        }
        else if (cup.IsCracked)
        {
            sr.color = cup.HasCustomCrackedSprite ? Color.white : new Color(1f, 0.68f, 0.68f, 0.96f);
            float crackTilt = cup.HasCustomCrackedSprite ? 0f : 6f;
            sr.transform.localRotation = Quaternion.Euler(0f, 0f, totalVisualAngle + crackTilt);
        }
        else
        {
            sr.color = Color.white;
            sr.transform.localRotation = Quaternion.Euler(0f, 0f, totalVisualAngle);
        }
    }

    /// <summary>
    /// Loads an entire prepared tray order onto the player's head in 1 click!
    /// Supports Single, Pair, and Pyramid Tower archetypes with distinct layer stacking.
    /// </summary>
    public bool LoadWholeTray(TrayOrder order)
    {
        if (order == null || order.Items.Count == 0) return false;

        cups.Clear();
        currentTrayOrder = order;

        EnsureVisualSlots();

        for (int i = 0; i < order.Items.Count; i++)
        {
            var item = order.Items[i];
            Cup cup = new Cup(item.CupData, item.RelativeLocalX, item.VariantIndex, item.LiquidColor, item.DamageTaken);
            cup.LayerIndex = item.LayerIndex;
            cups.Add(cup);
        }

        bool isPyramid = order.OrderType == TrayOrderType.Pyramid || order.Items.Count >= 6;
        float impulseDir = UnityEngine.Random.value > 0.5f ? 1f : -1f;

        if (isPyramid)
        {
            // Activate 1-second temporary fall protection & stabilization for the delicate pyramid tower
            pyramidPickupGraceTimer = pyramidPickupGraceDuration;
            trayAngularVel = impulseDir * 4.0f;
            trayAngleZ = 0f;
            trayBobVelY -= 0.25f;
        }
        else
        {
            pyramidPickupGraceTimer = 0f;
            trayAngularVel += impulseDir * 42f;
            trayBobVelY -= 0.65f;
        }

        PlayClink(order.PrimaryCupData != null ? order.PrimaryCupData.ClinkSound : defaultClinkSfx);
        UpdateVisualSlots();

        return true;
    }

    /// <summary>
    /// Places the entire tray down from the head back to a counter slot or staging spot.
    /// Preserves surviving cups and damage taken.
    /// </summary>
    public TrayOrder UnloadWholeTray()
    {
        if (cups.Count == 0)
        {
            currentTrayOrder = null;
            return null;
        }

        TrayOrderType type = (currentTrayOrder != null) ? currentTrayOrder.OrderType : (cups.Count >= 6 ? TrayOrderType.Pyramid : (cups.Count == 2 ? TrayOrderType.Pair : TrayOrderType.Single));
        TrayOrder returnedOrder = TrayOrder.CreateFromCups(cups, type);

        cups.Clear();
        currentTrayOrder = null;
        UpdateVisualSlots();

        return returnedOrder;
    }

    /// <summary>
    /// Serves the entire tray to the customer in a single handoff.
    /// </summary>
    public void DeliverWholeTray(out List<Cup> deliveredCups, out int brokenCount)
    {
        deliveredCups = new List<Cup>(cups);
        int originalExpected = (currentTrayOrder != null) ? currentTrayOrder.ItemCount : cups.Count;
        brokenCount = Mathf.Max(0, originalExpected - cups.Count);

        for (int i = 0; i < deliveredCups.Count; i++)
        {
            OnCupDelivered?.Invoke(deliveredCups[i]);
        }

        cups.Clear();
        currentTrayOrder = null;

        // Visceral Juice: Giant upward recoil when whole pyramid tower leaves player's head!
        trayBobVelY += 1.45f;
        trayAngularVel += UnityEngine.Random.Range(-25f, 25f);

        UpdateVisualSlots();
    }

    /// <summary>
    /// Cleans and clears the entire tray state completely.
    /// Useful for new shifts, resets, or clearing broken orders.
    /// </summary>
    public void ClearTray()
    {
        cups.Clear();
        currentTrayOrder = null;
        pyramidPickupGraceTimer = 0f;
        UpdateVisualSlots();
    }

    public bool IsCarryingPyramid => cups.Count > 0 && ((currentTrayOrder != null && currentTrayOrder.OrderType == TrayOrderType.Pyramid) || cups.Count >= 6);

    /// <summary>
    /// Removes and returns one cup from the tray (for placing down onto a counter slot).
    /// </summary>
    public Cup UnloadSingleCup(Cup targetCup = null)
    {
        if (cups.Count == 0) return null;

        Cup unloaded = targetCup;
        if (unloaded == null || !cups.Contains(unloaded))
        {
            unloaded = cups[cups.Count - 1];
        }

        cups.Remove(unloaded);
        if (cups.Count == 0)
        {
            currentTrayOrder = null;
        }
        PlayClink(unloaded.Data?.ClinkSound);
        UpdateVisualSlots();
        return unloaded;
    }

    /// <summary>
    /// Spawns a physical thrown or falling cup that flies through the air and shatters on impact.
    /// </summary>
    public GameObject SpawnThrownCup(Cup cup, Vector3 worldPos, Vector2 initialVelocity, float angularVel)
    {
        if (cup == null || cup.Data == null) return null;
        SpawnSpillDroplets(worldPos, cup.LiquidColor, 4, initialVelocity);
        return SpawnFallingCupBody(cup, worldPos, initialVelocity, angularVel);
    }

    /// <summary>
    /// Flings the top carried drink (or entire pyramid tray) forward with physics.
    /// Used when discarding unwanted or canceled drinks ([Q] key).
    /// </summary>
    public bool ThrowCarriedDrink(Vector2? aimWorldPos = null)
    {
        if (cups.Count == 0) return false;

        Vector3 headPos = trayTransform != null ? trayTransform.position + Vector3.up * 0.25f : transform.position + Vector3.up * 1.5f;
        Vector2 aimDir;
        if (aimWorldPos.HasValue)
        {
            aimDir = (aimWorldPos.Value - (Vector2)headPos).normalized;
            if (aimDir.sqrMagnitude < 0.01f) aimDir = new Vector2(FacingDirection, 0.45f).normalized;
        }
        else
        {
            aimDir = new Vector2(FacingDirection, 0.45f).normalized;
        }

        if (IsCarryingPyramid)
        {
            List<Cup> toThrow = new List<Cup>(cups);
            cups.Clear();
            currentTrayOrder = null;
            UpdateVisualSlots();

            List<Collider2D> thrownColliders = new List<Collider2D>();

            for (int i = 0; i < toThrow.Count; i++)
            {
                Cup cup = toThrow[i];
                float spreadRad = ((i - 2.5f) / 2.5f) * 28f * Mathf.Deg2Rad;
                float cos = Mathf.Cos(spreadRad);
                float sin = Mathf.Sin(spreadRad);
                Vector2 spreadDir = new Vector2(aimDir.x * cos - aimDir.y * sin, aimDir.x * sin + aimDir.y * cos).normalized;
                Vector2 vel = spreadDir * UnityEngine.Random.Range(8.5f, 12f) + Vector2.up * UnityEngine.Random.Range(2.0f, 3.8f);
                Vector3 spawnPos = headPos + new Vector3(cup.LocalX, cup.LayerIndex * 0.22f, 0f);
                GameObject thrownGo = SpawnThrownCup(cup, spawnPos, vel, -Mathf.Sign(spreadDir.x) * UnityEngine.Random.Range(360f, 520f));
                if (thrownGo != null)
                {
                    Collider2D c = thrownGo.GetComponent<Collider2D>();
                    if (c != null) thrownColliders.Add(c);
                }
            }

            // Prevent all thrown pyramid cups from colliding with or knocking each other mid-air
            for (int a = 0; a < thrownColliders.Count; a++)
            {
                for (int b = a + 1; b < thrownColliders.Count; b++)
                {
                    if (thrownColliders[a] != null && thrownColliders[b] != null)
                    {
                        Physics2D.IgnoreCollision(thrownColliders[a], thrownColliders[b], true);
                    }
                }
            }

            trayBobVelY += 1.8f;
            trayAngularVel += UnityEngine.Random.Range(-40f, 40f);
            if (CameraFollow2D.Instance != null)
            {
                CameraFollow2D.Instance.Shake(0.12f, 0.10f);
            }
            PlayClink(defaultBreakSfx);
            SaloonHUD.ShowNotification("💥 YEETED WHOLE PYRAMID TRAY!", new Color(1f, 0.42f, 0.3f));
            return true;
        }
        else
        {
            Cup cup = UnloadSingleCup();
            if (cup == null) return false;

            Vector2 vel = aimDir * 10.5f + Vector2.up * 2.6f;
            SpawnThrownCup(cup, headPos, vel, -Mathf.Sign(aimDir.x) * 480f);

            trayBobVelY += 0.8f;
            trayAngularVel += -Mathf.Sign(aimDir.x) * 20f;
            if (CameraFollow2D.Instance != null)
            {
                CameraFollow2D.Instance.Shake(0.08f, 0.06f);
            }
            SaloonHUD.ShowNotification($"💥 THREW {cup.Data.CupName.ToUpper()}!", new Color(1f, 0.52f, 0.35f));
            return true;
        }
    }

    public bool CanPickUp(CupData cupData)
    {
        if (cupData == null) return false;

        // Auto-heal ghost order if tray has no actual cups
        if (cups.Count == 0 && currentTrayOrder != null)
        {
            currentTrayOrder = null;
        }

        if (HasOddCup) return false;
        if (IsCarryingPyramid) return false;

        if (cupData.CupType == CupType.OddCup || cupData.SlotsRequired >= maxSlots)
        {
            return cups.Count == 0;
        }

        return UsedSlots + cupData.SlotsRequired <= maxSlots;
    }

    public bool PickUpDrink(CupData cupData, int variantIndex = -1, Color? customLiquidColor = null, int initialDamageTaken = 0)
    {
        if (cups.Count == 0 && currentTrayOrder != null)
        {
            currentTrayOrder = null;
        }

        if (!CanPickUp(cupData)) return false;

        float spawnX = FindBalancedSpawnX();
        Cup newCup = new Cup(cupData, spawnX, variantIndex, customLiquidColor, initialDamageTaken);
        // Give a noticeable initial placement swing so the tray reacts immediately when loading drinks
        newCup.SlideVelocity = UnityEngine.Random.Range(-0.22f, 0.22f);
        float impulseSide = Mathf.Abs(spawnX) > 0.02f ? -Mathf.Sign(spawnX) : (UnityEngine.Random.value > 0.5f ? 1f : -1f);
        trayAngularVel += impulseSide * 58f;
        cups.Add(newCup);

        PlayClink(cupData.ClinkSound);
        UpdateVisualSlots();
        OnCupAdded?.Invoke(newCup);

        return true;
    }

    private float FindBalancedSpawnX()
    {
        if (cups.Count == 0) return UnityEngine.Random.Range(-0.04f, 0.04f);
        float[] candidatePositions = new float[] { -0.18f, 0.18f, 0f, -0.30f, 0.30f };
        for (int c = 0; c < candidatePositions.Length; c++)
        {
            float cand = candidatePositions[c];
            bool clear = true;
            for (int i = 0; i < cups.Count; i++)
            {
                if (Mathf.Abs(cups[i].LocalX - cand) < cupCollisionSpacing * 0.85f)
                {
                    clear = false;
                    break;
                }
            }
            if (clear) return cand;
        }
        return UnityEngine.Random.Range(-0.16f, 0.16f);
    }

    public Cup DeliverDrink(Cup targetCup = null)
    {
        if (cups.Count == 0) return null;

        Cup delivered = targetCup;
        if (delivered == null || !cups.Contains(delivered))
        {
            delivered = cups[cups.Count - 1];
        }

        cups.Remove(delivered);
        if (cups.Count == 0)
        {
            currentTrayOrder = null;
        }

        // Visceral Juice: Upward spring recoil as weight is lifted off the tray!
        trayBobVelY += 0.85f;
        trayAngularVel += UnityEngine.Random.Range(-14f, 14f);

        // Remaining cups bounce up with a happy squash-and-stretch
        for (int i = 0; i < cups.Count; i++)
        {
            cups[i].HopVelocityY = Mathf.Max(cups[i].HopVelocityY, 0.42f);
            cups[i].SquashStretchScale = new Vector2(0.82f, 1.22f);
        }

        UpdateVisualSlots();
        OnCupDelivered?.Invoke(delivered);
        return delivered;
    }

    public Cup RemoveCupForCounterReturn(List<CustomerDrinkOrder> activeOrders)
    {
        if (cups.Count == 0) return null;

        Cup chosen = null;

        if (activeOrders != null && activeOrders.Count > 0)
        {
            for (int i = cups.Count - 1; i >= 0; i--)
            {
                if (cups[i] == null || cups[i].Data == null) continue;

                bool matchesAnyOrder = false;
                for (int j = 0; j < activeOrders.Count; j++)
                {
                    if (activeOrders[j].Matches(cups[i].Data, cups[i].VariantIndex))
                    {
                        matchesAnyOrder = true;
                        break;
                    }
                }

                if (!matchesAnyOrder)
                {
                    chosen = cups[i];
                    break;
                }
            }
        }

        if (chosen == null)
        {
            chosen = cups[cups.Count - 1];
        }

        cups.Remove(chosen);
        if (cups.Count == 0)
        {
            currentTrayOrder = null;
        }
        PlayClink(chosen.Data?.ClinkSound);
        UpdateVisualSlots();
        return chosen;
    }

    public Cup RemoveCupForCounterReturn(List<CupData> activeOrders)
    {
        if (cups.Count == 0) return null;

        Cup chosen = null;

        if (activeOrders != null && activeOrders.Count > 0)
        {
            for (int i = cups.Count - 1; i >= 0; i--)
            {
                if (cups[i].Data != null && !activeOrders.Contains(cups[i].Data))
                {
                    chosen = cups[i];
                    break;
                }
            }
        }

        if (chosen == null)
        {
            chosen = cups[cups.Count - 1];
        }

        cups.Remove(chosen);
        if (cups.Count == 0)
        {
            currentTrayOrder = null;
        }
        PlayClink(chosen.Data?.ClinkSound);
        UpdateVisualSlots();
        return chosen;
    }

    public void AddWobble(float baseAmount)
    {
        if (!HasDrinks || stairTeleportGraceTimer > 0f) return;

        float weightMultiplier = GetTotalWeightMultiplier();
        float contractMultiplier = UpgradeManager.Instance != null ? UpgradeManager.Instance.WobbleRateMultiplier : 1.0f;
        float severity = (baseAmount / 28f) * weightMultiplier * contractMultiplier;

        float dir = Mathf.Abs(trayAngleZ) > 2f
            ? Mathf.Sign(trayAngleZ)
            : (movement != null ? -movement.FacingDirection : (UnityEngine.Random.value > 0.5f ? 1f : -1f));

        trayAngularVel += dir * severity * 75f;

        for (int i = 0; i < cups.Count; i++)
        {
            float spread = (i - (cups.Count - 1) * 0.5f) * 0.16f;
            cups[i].SlideVelocity += (-dir * severity * 0.50f) + spread;

            // If cup is already pinned near the rim, external shocks add teeter pressure
            if (Mathf.Abs(cups[i].LocalX) > 0.36f)
            {
                cups[i].EdgeTeeterTimer += severity * 0.38f;
            }
        }

        if (baseAmount >= 28f && cups.Count > 0)
        {
            Cup targetCup = cups[cups.Count - 1];
            InflictPhysicalImpactOnCup(targetCup, "⚡ HARD IMPACT! GLASS CRACKED!");
        }
    }

    private void InflictPhysicalImpactOnCup(Cup targetCup, string crackMessage)
    {
        if (targetCup == null || !cups.Contains(targetCup)) return;

        bool isBroken = targetCup.TakeDamage(1);
        if (isBroken)
        {
            SaloonHUD.ShowNotification("💔 GLASS SHATTERED ON TRAY!", new Color(1f, 0.3f, 0.3f));
            HandleCupBreak(targetCup);
        }
        else
        {
            PlayClink(targetCup.Data?.ClinkSound);
            SaloonHUD.ShowNotification(crackMessage, new Color(1f, 0.78f, 0.25f));
            UpdateVisualSlots();
            OnCupDamaged?.Invoke(targetCup);
        }
    }

    private void HandleCupFallOffEdge(Cup cup)
    {
        if (cup == null || !cups.Contains(cup)) return;
        if (IsCarryingPyramid && pyramidPickupGraceTimer > 0f)
        {
            cup.EdgeTeeterTimer = 0f;
            return;
        }

        float side = Mathf.Sign(cup.LocalX);
        Vector3 dropPos = (trayTransform != null ? trayTransform.position : transform.position + Vector3.up * 1.4f)
                          + new Vector3(cup.LocalX, 0.15f, 0f);
        Vector2 dropVel = new Vector2(
            (movement != null ? movement.Velocity.x * 0.5f : 0f) + side * Mathf.Max(1.4f, Mathf.Abs(cup.SlideVelocity)),
            1.5f
        );

        SpawnSpillDroplets(dropPos, cup.LiquidColor, 4, dropVel);
        SpawnFallingCupBody(cup, dropPos, dropVel, -side * 380f);
        SaloonHUD.ShowNotification("💔 CUP SLID OFF THE TRAY! GO GRAB A NEW ONE!", new Color(1f, 0.32f, 0.28f));

        HandleCupBreak(cup, spawnBreakVfxAtTray: false);
    }

    private GameObject SpawnFallingCupBody(Cup cup, Vector3 worldPos, Vector2 initialVelocity, float angularVel)
    {
        if (cup == null || cup.Data == null) return null;

        GameObject prefab = cup.GetPrefab();
        GameObject fallingGo;

        if (prefab != null)
        {
            fallingGo = Instantiate(prefab, worldPos, Quaternion.identity);
            fallingGo.name = $"FallingCup_{prefab.name}";
            CupPickup pickup = fallingGo.GetComponent<CupPickup>();
            if (pickup != null) pickup.enabled = false;
        }
        else
        {
            fallingGo = new GameObject($"FallingCup_{cup.Data.CupName}");
            fallingGo.transform.position = worldPos;
        }

        SpriteRenderer sr = fallingGo.GetComponent<SpriteRenderer>();
        if (sr == null) sr = fallingGo.AddComponent<SpriteRenderer>();
        sr.sprite = cup.GetCurrentSprite();
        sr.sortingOrder = 25;
        sr.color = (cup.IsCracked && !cup.HasCustomCrackedSprite) ? new Color(1f, 0.68f, 0.68f, 0.96f) : Color.white;

        // Ensure liquid color is valid and vivid
        Color liquidCol = cup.LiquidColor;
        if (liquidCol.a < 0.1f)
        {
            liquidCol.a = 1f;
        }

        // Apply to CupLiquid component and disable it so Start() does not randomize the color
        CupLiquid cupLiq = fallingGo.GetComponent<CupLiquid>() ?? fallingGo.GetComponentInChildren<CupLiquid>(true);
        if (cupLiq != null)
        {
            cupLiq.SetColor(liquidCol);
            cupLiq.enabled = false;
        }

        // Synchronize liquid sprite renderer child
        Transform liquidChild = fallingGo.transform.Find("liquid");
        if (liquidChild == null)
        {
            foreach (Transform t in fallingGo.GetComponentsInChildren<Transform>(true))
            {
                if (t != fallingGo.transform && t.name.IndexOf("liquid", System.StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    liquidChild = t;
                    break;
                }
            }
        }

        if (liquidChild != null)
        {
            SpriteRenderer liqSr = liquidChild.GetComponent<SpriteRenderer>();
            if (liqSr != null)
            {
                liqSr.color = liquidCol;
                liqSr.sortingLayerID = sr.sortingLayerID;
                liqSr.sortingOrder = sr.sortingOrder - 1;
                liqSr.enabled = true;
            }
        }
        else
        {
            // If the instantiated cup didn't have a liquid child, check if the variant prefab defines one
            GameObject variantPrefab = cup.Data != null ? cup.Data.GetVariantPrefab(cup.VariantIndex) : null;
            Transform prefabLiq = variantPrefab != null ? variantPrefab.transform.Find("liquid") : null;
            if (prefabLiq != null)
            {
                SpriteRenderer prefabLiqSr = prefabLiq.GetComponent<SpriteRenderer>();
                if (prefabLiqSr != null && prefabLiqSr.sprite != null)
                {
                    GameObject liqGo = new GameObject("liquid");
                    liqGo.transform.SetParent(fallingGo.transform, false);
                    liqGo.transform.localPosition = prefabLiq.localPosition;
                    liqGo.transform.localRotation = Quaternion.identity;
                    liqGo.transform.localScale = prefabLiq.localScale;

                    SpriteRenderer newLiqSr = liqGo.AddComponent<SpriteRenderer>();
                    newLiqSr.sprite = prefabLiqSr.sprite;
                    newLiqSr.color = liquidCol;
                    newLiqSr.sortingLayerID = sr.sortingLayerID;
                    newLiqSr.sortingOrder = sr.sortingOrder - 1;
                    newLiqSr.enabled = true;
                }
            }
        }

        BoxCollider2D box = fallingGo.GetComponent<BoxCollider2D>();
        if (box == null) box = fallingGo.AddComponent<BoxCollider2D>();
        box.isTrigger = false;
        if (sr.sprite != null)
        {
            float ppu = sr.sprite.pixelsPerUnit > 0f ? sr.sprite.pixelsPerUnit : 16f;
            box.size = new Vector2(sr.sprite.rect.width / ppu, sr.sprite.rect.height / ppu);
            Vector2 pivotOffset = new Vector2(
                (sr.sprite.rect.width * 0.5f - sr.sprite.pivot.x) / ppu,
                (sr.sprite.rect.height * 0.5f - sr.sprite.pivot.y) / ppu
            );
            box.offset = pivotOffset;
        }

        // Ignore collision with the player colliders so the thrown/falling cup leaves the player smoothly
        Collider2D[] playerCols = transform.root.GetComponentsInChildren<Collider2D>();
        foreach (var pCol in playerCols)
        {
            if (pCol != null && pCol.enabled)
            {
                Physics2D.IgnoreCollision(box, pCol, true);
            }
        }

        Rigidbody2D rb = fallingGo.GetComponent<Rigidbody2D>();
        if (rb == null) rb = fallingGo.AddComponent<Rigidbody2D>();
        rb.bodyType = RigidbodyType2D.Dynamic;
        rb.gravityScale = 2.6f;
        rb.linearVelocity = initialVelocity;
        rb.angularVelocity = angularVel;

        AudioClip breakClip = cup.Data.BreakSound != null ? cup.Data.BreakSound : defaultBreakSfx;
        FallingCupImpactShatter shatter = fallingGo.GetComponent<FallingCupImpactShatter>() ?? fallingGo.AddComponent<FallingCupImpactShatter>();
        bool isHazard = (UnityEngine.Random.value < 0.01f); // 1% chance for player-dropped/thrown cups to be slippery
        shatter.Initialize(cup.Data, cup.Data.BreakEffectPrefab, breakClip, liquidCol, isHazard);

        return fallingGo;
    }

    private void HandleCupBreak(Cup cup, bool spawnBreakVfxAtTray = true)
    {
        cups.Remove(cup);
        if (cups.Count == 0)
        {
            currentTrayOrder = null;
        }
        UpdateVisualSlots();

        if (spawnBreakVfxAtTray && cup.Data != null)
        {
            Vector3 breakPos = trayTransform != null ? trayTransform.position + Vector3.up * 0.25f : transform.position + Vector3.up * 1.5f;
            Vector2 playerVel = movement != null ? movement.Velocity : Vector2.zero;

            SpawnSpillDroplets(breakPos, cup.LiquidColor, 5, playerVel);
            bool isHazard = (UnityEngine.Random.value < 0.01f);
            ServeJuiceManager.Instance?.SpawnFloorStain(breakPos, cup.LiquidColor, isHazard);

            if (cup.Data.ShardSprites != null && cup.Data.ShardSprites.Length > 0)
            {
                CupShardSpawner.SpawnFromCupData(breakPos, cup.Data, playerVel);
            }
            else if (cup.Data.BreakEffectPrefab != null)
            {
                Instantiate(cup.Data.BreakEffectPrefab, breakPos, Quaternion.identity);
            }
        }

        AudioClip soundToPlay = cup.Data?.BreakSound != null ? cup.Data.BreakSound : defaultBreakSfx;
        if (soundToPlay != null && audioSource != null)
        {
            audioSource.PlayOneShot(soundToPlay);
        }

        // Micro-hitstop & punchy screen shake for visceral impact (tuned down)
        StartCoroutine(MicroHitstopRoutine(0.045f));
        if (CameraFollow2D.Instance != null)
        {
            CameraFollow2D.Instance.Shake(0.16f, 0.16f);
        }

        OnCupBroken?.Invoke(cup);
    }

    private Vector3 GetCupWorldPosition(Cup cup)
    {
        if (trayTransform != null && cup != null)
        {
            return trayTransform.TransformPoint(new Vector3(cup.LocalX, 0.12f + cup.HopOffsetY, 0f));
        }
        return transform.position + Vector3.up * 1.5f;
    }

    private static Sprite dropletSprite;
    private static Sprite GetOrCreateDropletSprite()
    {
        if (dropletSprite == null)
        {
            Texture2D tex = new Texture2D(2, 2);
            Color[] colors = new Color[] { Color.white, Color.white, Color.white, Color.white };
            tex.SetPixels(colors);
            tex.filterMode = FilterMode.Point;
            tex.Apply();
            dropletSprite = Sprite.Create(tex, new Rect(0, 0, 2, 2), new Vector2(0.5f, 0.5f), 16f);
        }
        return dropletSprite;
    }

    public void SpawnSpillDroplets(Vector3 worldPos, Color liquidColor, int count = 2, Vector2 baseVelocity = default)
    {
        Sprite dropSpr = GetOrCreateDropletSprite();
        for (int i = 0; i < count; i++)
        {
            GameObject dropGo = new GameObject("LiquidDroplet");
            dropGo.layer = 2; // Ignore Raycast
            dropGo.transform.position = worldPos + new Vector3(UnityEngine.Random.Range(-0.06f, 0.06f), UnityEngine.Random.Range(0f, 0.08f), 0f);

            SpriteRenderer sr = dropGo.AddComponent<SpriteRenderer>();
            sr.sprite = dropSpr;
            sr.color = new Color(liquidColor.r, liquidColor.g, liquidColor.b, 0.95f);
            sr.sortingOrder = 24;

            Rigidbody2D rb = dropGo.AddComponent<Rigidbody2D>();
            rb.bodyType = RigidbodyType2D.Dynamic;
            rb.gravityScale = 2.8f;

            float angle = UnityEngine.Random.Range(45f, 135f) * Mathf.Deg2Rad;
            float speed = UnityEngine.Random.Range(1.8f, 3.5f);
            Vector2 vel = new Vector2(Mathf.Cos(angle) * speed, Mathf.Sin(angle) * speed);
            vel += baseVelocity * 0.4f + new Vector2(UnityEngine.Random.Range(-0.6f, 0.6f), 0f);
            rb.linearVelocity = vel;

            StartCoroutine(DropletFadeRoutine(dropGo, sr, UnityEngine.Random.Range(0.25f, 0.40f)));
        }
    }

    private IEnumerator DropletFadeRoutine(GameObject go, SpriteRenderer sr, float lifeTime)
    {
        float timer = lifeTime;
        Color initCol = sr != null ? sr.color : Color.white;
        while (timer > 0f)
        {
            timer -= Time.deltaTime;
            if (sr != null)
            {
                float a = Mathf.Clamp01(timer / lifeTime);
                sr.color = new Color(initCol.r, initCol.g, initCol.b, a);
            }
            yield return null;
        }
        if (go != null) Destroy(go);
    }

    private IEnumerator MicroHitstopRoutine(float duration)
    {
        if (Time.timeScale == 0f) yield break;
        Time.timeScale = 0.05f;
        yield return new WaitForSecondsRealtime(duration);
        // คืนค่าเฉพาะตอนที่เกมไม่ได้หยุดด้วยหน้า Summary หรือ Shop เท่านั้น
        bool isPausedByUI = (DayManager.Instance != null && DayManager.Instance.CurrentPhase == DayPhase.ShiftSummary) ||
                            (SaloonShopUI.Instance != null && SaloonShopUI.Instance.IsOpen);
        if (!isPausedByUI)
        {
            Time.timeScale = 1.0f;
        }
    }

    public float GetTotalWeightMultiplier()
    {
        if (cups.Count == 0) return 1f;

        float totalWeight = 0f;
        foreach (var c in cups)
        {
            totalWeight += c.Data != null ? c.Data.WobbleWeightMultiplier : 1f;
        }
        return totalWeight / cups.Count;
    }

    private void PlayClink(AudioClip customClip)
    {
        AudioClip clip = customClip != null ? customClip : defaultClinkSfx;
        if (clip != null && audioSource != null)
        {
            audioSource.PlayOneShot(clip);
        }
    }

    public void UpdateVisualSlots()
    {
        bool hasDrinks = cups.Count > 0;

        if (trayRenderer != null)
        {
            trayRenderer.enabled = !autoHideWhenEmpty || hasDrinks;
        }

        if (HasOddCup)
        {
            if (oddCupRenderer != null)
            {
                oddCupRenderer.gameObject.SetActive(true);
                Cup.SyncVisualFromPrefab(oddCupRenderer, cups[0].Data, cups[0].VariantIndex, cups[0].LiquidColor, true, cups[0].DamageTaken);
                UpdateCupRendererCrackVisual(oddCupRenderer, cups[0], 0.42f);
            }

            if (slotRenderers != null)
            {
                for (int i = 0; i < slotRenderers.Length; i++)
                {
                    if (slotRenderers[i] != null)
                    {
                        Cup.SyncVisualFromPrefab(slotRenderers[i], null, 0, Color.white, false);
                    }
                }
            }
            return;
        }

        if (oddCupRenderer != null)
        {
            Cup.SyncVisualFromPrefab(oddCupRenderer, null, 0, Color.white, false);
        }

        if (slotRenderers == null || slotRenderers.Length == 0) return;
        int baseOrder = (trayRenderer != null) ? trayRenderer.sortingOrder + 2 : 3;

        for (int i = 0; i < slotRenderers.Length; i++)
        {
            if (slotRenderers[i] == null) continue;

            if (i < cups.Count)
            {
                Cup.SyncVisualFromPrefab(slotRenderers[i], cups[i].Data, cups[i].VariantIndex, cups[i].LiquidColor, true, cups[i].DamageTaken);
                slotRenderers[i].sortingOrder = baseOrder + cups[i].LayerIndex * 2;
                UpdateCupRendererCrackVisual(slotRenderers[i], cups[i], 0.42f);
            }
            else
            {
                Cup.SyncVisualFromPrefab(slotRenderers[i], null, 0, Color.white, false);
            }
        }
    }

    public void IncreaseMaxSlots(int additionalSlots)
    {
        maxSlots = Mathf.Max(1, maxSlots + additionalSlots);
    }
}
