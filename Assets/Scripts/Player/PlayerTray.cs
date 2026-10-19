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

    [Header("Legacy / UI Wobble Gauge Mapping")]
    [SerializeField] private float maxWobble = 100f;

    [Header("Audio (Optional)")]
    [SerializeField] private AudioSource audioSource;
    [SerializeField] private AudioClip defaultBreakSfx;
    [SerializeField] private AudioClip defaultClinkSfx;

    // References
    private PlayerMovement movement;
    private Quaternion originalTrayRotation = Quaternion.identity;

    // Runtime state
    private readonly List<Cup> cups = new List<Cup>();
    private float currentWobble = 0f;
    private float trayAngleZ = 0f;          // Positive = tilted Left, Negative = tilted Right
    private float trayAngularVel = 0f;      // Degrees per second
    private float smoothedVelX = 0f;
    private float smoothedAccelX = 0f;
    private float lastPlayerVelY = 0f;
    private float walkCycleTimer = 0f;
    private int lastFacingDir = 1;
    private float stairTeleportGraceTimer = 0f;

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

    public bool HasDrinks => cups.Count > 0;
    public IReadOnlyList<Cup> Cups => cups;

    private void Awake()
    {
        movement = GetComponent<PlayerMovement>();
        if (movement == null) movement = GetComponentInParent<PlayerMovement>();

        if (audioSource == null)
        {
            audioSource = GetComponent<AudioSource>();
        }

        ResolveHierarchyReferences();
        EnsureVisualSlots();

        if (trayTransform != null)
        {
            originalTrayRotation = trayTransform.localRotation;
        }

        if (movement != null)
        {
            lastFacingDir = movement.FacingDirection;
        }

        UpdateVisualSlots();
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
        for (int i = 0; i < cups.Count; i++)
        {
            cups[i].SlideVelocity *= 0.2f;
            cups[i].EdgeTeeterTimer = 0f;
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

        int totalSlots = Mathf.Max(3, maxSlots);
        var slotsList = new List<SpriteRenderer>();

        float[] defaultOffsets = new float[] { -0.22f, 0f, 0.22f, 0.36f };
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
        lastPlayerVelY = targetVelY;

        // Detect snap turn (player flipping left/right while carrying drinks)
        int currentFacing = movement != null ? movement.FacingDirection : lastFacingDir;
        bool snappedTurn = (currentFacing != lastFacingDir);
        lastFacingDir = currentFacing;

        if (cups.Count == 0)
        {
            trayAngleZ = Mathf.MoveTowards(trayAngleZ, 0f, 160f * dt);
            trayAngularVel = 0f;
            if (currentWobble > 0f)
            {
                currentWobble = 0f;
                OnWobbleChanged?.Invoke(0f, maxWobble);
            }
            if (trayTransform != null)
            {
                trayTransform.localRotation = originalTrayRotation;
            }
            return;
        }

        // Apply punchy snap-turn jolt when player reverses direction at speed
        if (snappedTurn && Mathf.Abs(targetVelX) > 1.2f && stairTeleportGraceTimer <= 0f)
        {
            float turnDir = -currentFacing;
            trayAngularVel += turnDir * 95f;
            for (int i = 0; i < cups.Count; i++)
            {
                cups[i].SlideVelocity += -turnDir * 0.36f;
            }
        }

        // Vertical jump / landing impulse tilts the tray dramatically for impactful feedback
        if (Mathf.Abs(deltaVelY) > 2.2f && stairTeleportGraceTimer <= 0f)
        {
            float tiltSide = Mathf.Abs(trayAngleZ) > 1.5f
                ? Mathf.Sign(trayAngleZ)
                : (movement != null ? -movement.FacingDirection : 1f);
            float vertShock = Mathf.Clamp(Mathf.Abs(deltaVelY), 2.2f, 14f);
            trayAngularVel += tiltSide * vertShock * 8.5f;
        }

        // Walking step cadence creates visible, bouncy waiter-tray swing while moving
        float absSpeed = Mathf.Abs(targetVelX);
        float walkSwayTorque = 0f;
        float walkCupJostle = 0f;
        if (absSpeed > 0.3f)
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
        // Strong acceleration & CoM torque with lighter damping so the tray swings visibly and dramatically (±25°..44°),
        // while the Rim Bumper + Teeter Save Window below protects cups from unfairly dying on the first swing!
        float comTorque = -weightedSumX * 88f;
        float accelTorque = Mathf.Clamp(smoothedAccelX, -35f, 35f) * 9.5f;
        float handSpringTorque = -trayAngleZ * 25f;
        float dampingTorque = -trayAngularVel * 2.3f;

        trayAngularVel += (comTorque + accelTorque + walkSwayTorque + handSpringTorque + dampingTorque) * dt;
        trayAngleZ += trayAngularVel * dt;

        float effectiveMaxAngle = Mathf.Max(38f, maxTrayAngle);
        if (Mathf.Abs(trayAngleZ) >= effectiveMaxAngle)
        {
            trayAngleZ = Mathf.Sign(trayAngleZ) * effectiveMaxAngle;
            trayAngularVel *= -0.25f;
        }

        if (trayTransform != null)
        {
            trayTransform.localRotation = originalTrayRotation * Quaternion.Euler(0f, 0f, trayAngleZ);
        }

        // 3. Simulate Individual Cup Sliding along the Tray
        // When trayAngleZ < 0 (tilted Right), -Sin(trayAngleZ) > 0 -> cups slide Right (+X)
        float slopeGravityAccel = -Mathf.Sin(trayAngleZ * Mathf.Deg2Rad) * 3.4f * slideSpeedMult;
        // Starting/braking inertia pushes cups along the tray surface
        float inertiaSlideAccel = -Mathf.Clamp(smoothedAccelX, -35f, 35f) * 0.082f * slideSpeedMult;
        float viscousDamping = 2.0f * frictionMult;

        float rimLimit = 0.42f;
        float maxTeeterDuration = 1.45f;

        for (int i = 0; i < cups.Count; i++)
        {
            Cup cup = cups[i];
            if (cup.ClinkCooldown > 0f)
            {
                cup.ClinkCooldown -= dt;
            }

            float cupWeight = cup.Data != null ? Mathf.Max(0.5f, cup.Data.WobbleWeightMultiplier) : 1f;

            // Gentle centering groove force when tray is nearly level so cups settle nicely
            float targetSlotX = (cups.Count == 1) ? 0f : ((i - (cups.Count - 1) * 0.5f) * 0.20f);
            float levelFactor = Mathf.Clamp01(1f - (Mathf.Abs(trayAngleZ) / 16f));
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
                    // Also help whip the tray angle back toward level when counter-steering
                    trayAngularVel += side * Mathf.Abs(inertiaSlideAccel) * 8f * dt;
                }
            }

            float totalCupAccel = slopeGravityAccel + centeringAccel + counterSteerCatch + ((inertiaSlideAccel + walkCupJostle) / Mathf.Sqrt(cupWeight));

            cup.SlideVelocity += totalCupAccel * dt;
            cup.SlideVelocity *= Mathf.Exp(-viscousDamping * dt);
            cup.LocalX += cup.SlideVelocity * dt;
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

                        if (relativeSpeed >= 0.92f && cupA.ClinkCooldown <= 0f && cupB.ClinkCooldown <= 0f && stairTeleportGraceTimer <= 0f)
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

        // 5. Tray Rim Bumper & Teeter-Save Window (Cups catch on the rim first instead of instantly dying!)
        for (int i = cups.Count - 1; i >= 0; i--)
        {
            Cup cup = cups[i];
            if (cup.IsBroken) continue;

            float absX = Mathf.Abs(cup.LocalX);
            if (absX >= rimLimit)
            {
                float side = Mathf.Sign(cup.LocalX);
                // Clamp cup against the raised wooden tray rim
                cup.LocalX = side * rimLimit;

                // Absorb outward velocity against the rim
                float outwardVel = cup.SlideVelocity * side;
                if (outwardVel > 0f)
                {
                    if (outwardVel > 0.85f && cup.ClinkCooldown <= 0f)
                    {
                        cup.ClinkCooldown = 0.45f;
                        PlayClink(cup.Data?.ClinkSound);
                        cup.EdgeTeeterTimer += 0.24f;
                    }
                    cup.SlideVelocity = -side * Mathf.Min(0.14f, outwardVel * 0.22f);
                }

                // Check if tray is actively tipping downward toward this rim
                float outwardTiltDeg = -trayAngleZ * side; // Positive when tray tilts down toward 'side'
                float outwardForce = (slopeGravityAccel + inertiaSlideAccel) * side;

                if ((outwardTiltDeg > 10f || outwardForce > 0.42f) && stairTeleportGraceTimer <= 0f)
                {
                    float tiltSeverity = Mathf.Lerp(0.60f, 1.35f, Mathf.InverseLerp(10f, effectiveMaxAngle, Mathf.Max(10f, outwardTiltDeg)));
                    cup.EdgeTeeterTimer += dt * tiltSeverity;
                    float ratio = Mathf.Clamp01(cup.EdgeTeeterTimer / maxTeeterDuration);
                    if (ratio > cup.PeakTeeterRatio) cup.PeakTeeterRatio = ratio;

                    if (cup.EdgeTeeterTimer >= maxTeeterDuration)
                    {
                        HandleCupFallOffEdge(cup);
                        continue;
                    }
                }
                else
                {
                    // Tray is level or tilting back inward -> cup recovers from the rim!
                    cup.EdgeTeeterTimer = Mathf.MoveTowards(cup.EdgeTeeterTimer, 0f, dt * 2.4f);
                    cup.SlideVelocity -= side * 0.28f * dt;
                }
            }
            else
            {
                // Cup is away from the rim -> rapidly decay teeter timer
                if (cup.EdgeTeeterTimer > 0f)
                {
                    cup.EdgeTeeterTimer = Mathf.MoveTowards(cup.EdgeTeeterTimer, 0f, dt * 3.0f);
                    if (cup.EdgeTeeterTimer <= 0.01f && cup.PeakTeeterRatio >= 0.55f)
                    {
                        cup.PeakTeeterRatio = 0f;
                        SaloonHUD.ShowNotification("✨ CLOSE SAVE! TRAY STEADIED!", new Color(0.45f, 1f, 0.65f));
                    }
                }
            }
        }

        // 6. Update Wobble Gauge (0..100) based on edge proximity and teeter danger
        float maxDangerRatio = 0f;
        for (int i = 0; i < cups.Count; i++)
        {
            float posRatio = (Mathf.Abs(cups[i].LocalX) / rimLimit) * 0.65f;
            float teeterRatio = Mathf.Clamp01(cups[i].EdgeTeeterTimer / maxTeeterDuration) * 0.35f;
            float cupDanger = Mathf.Clamp01(posRatio + teeterRatio);
            if (cupDanger > maxDangerRatio) maxDangerRatio = cupDanger;
        }
        float angleRatio = (Mathf.Abs(trayAngleZ) / Mathf.Max(1f, effectiveMaxAngle)) * 0.75f;
        float dangerRatio = Mathf.Clamp01(Mathf.Max(maxDangerRatio, angleRatio));
        currentWobble = dangerRatio * maxWobble;
        OnWobbleChanged?.Invoke(currentWobble, maxWobble);

        // 7. Update visual positions on tray
        UpdateCupSlotPositionsOnTray(rimLimit, maxTeeterDuration);
    }

    private void UpdateCupSlotPositionsOnTray(float rimLimit, float maxTeeterDuration)
    {
        // Tray surface top is at ~0.0625f above tray center; place each cup flush using half its BoxCollider2D height!
        const float traySurfaceTopY = 0.0625f;

        if (HasOddCup)
        {
            if (oddCupRenderer != null && cups.Count > 0)
            {
                Cup oddCup = cups[0];
                float oddBaseY = traySurfaceTopY + (oddCup.ColliderSize.y * 0.5f);
                oddCupRenderer.transform.localPosition = new Vector3(oddCup.LocalX, oddBaseY, 0f);
                UpdateCupRendererCrackVisual(oddCupRenderer, oddCup, rimLimit, maxTeeterDuration);
            }
            return;
        }

        if (slotRenderers == null) return;
        for (int i = 0; i < cups.Count && i < slotRenderers.Length; i++)
        {
            SpriteRenderer sr = slotRenderers[i];
            if (sr == null) continue;

            Cup cup = cups[i];
            float baseCupY = traySurfaceTopY + (cup.ColliderSize.y * 0.5f);
            float teeterRatio = Mathf.Clamp01(cup.EdgeTeeterTimer / Mathf.Max(0.1f, maxTeeterDuration));
            // Add subtle vertical hop when sliding or teetering on the rim
            float speedHop = Mathf.Abs(Mathf.Sin(Time.time * 18f)) * Mathf.Clamp01(Mathf.Abs(cup.SlideVelocity) * 0.6f) * 0.032f;
            float teeterJitterX = teeterRatio > 0.1f ? Mathf.Sin(Time.time * 42f) * (0.018f * teeterRatio) : 0f;
            float teeterLiftY = teeterRatio * 0.045f;
            sr.transform.localPosition = new Vector3(cup.LocalX + teeterJitterX, baseCupY + speedHop + teeterLiftY, 0f);
            UpdateCupRendererCrackVisual(sr, cup, rimLimit, maxTeeterDuration);
        }
    }

    private void UpdateCupRendererCrackVisual(SpriteRenderer sr, Cup cup, float rimLimit, float maxTeeterDuration = 1.45f)
    {
        if (sr == null || cup == null) return;

        sr.sprite = cup.GetCurrentSprite();

        float edgeFactor = cup.LocalX / Mathf.Max(0.1f, rimLimit);
        float slideTilt = -cup.SlideVelocity * 16f;
        float teeterRatio = Mathf.Clamp01(cup.EdgeTeeterTimer / Mathf.Max(0.1f, maxTeeterDuration));

        float teeterAngle = 0f;
        if (Mathf.Abs(edgeFactor) > 0.72f || teeterRatio > 0.05f)
        {
            float rimProximity = Mathf.Clamp01((Mathf.Abs(edgeFactor) - 0.72f) / 0.28f);
            float combinedTeeter = Mathf.Max(rimProximity * 0.45f, teeterRatio);
            float wobblePulse = teeterRatio > 0.1f ? Mathf.Sin(Time.time * 32f) * (8f * teeterRatio) : 0f;
            teeterAngle = (-Mathf.Sign(cup.LocalX) * combinedTeeter * 38f) + wobblePulse;
        }

        if (teeterRatio > 0.25f)
        {
            // Flash warm orange-red warning when cup is teetering on the rim about to tip over!
            float pulse = 0.5f + 0.5f * Mathf.Sin(Time.time * 24f);
            sr.color = Color.Lerp(Color.white, new Color(1f, 0.42f, 0.28f, 1f), pulse * 0.75f);
            sr.transform.localRotation = Quaternion.Euler(0f, 0f, slideTilt + teeterAngle);
        }
        else if (cup.IsCracked)
        {
            sr.color = new Color(1f, 0.68f, 0.68f, 0.96f);
            sr.transform.localRotation = Quaternion.Euler(0f, 0f, slideTilt + teeterAngle + 8f);
        }
        else
        {
            sr.color = Color.white;
            sr.transform.localRotation = Quaternion.Euler(0f, 0f, slideTilt + teeterAngle);
        }
    }

    public bool CanPickUp(CupData cupData)
    {
        if (cupData == null) return false;
        if (HasOddCup) return false;

        if (cupData.CupType == CupType.OddCup || cupData.SlotsRequired >= maxSlots)
        {
            return cups.Count == 0;
        }

        return UsedSlots + cupData.SlotsRequired <= maxSlots;
    }

    public bool PickUpDrink(CupData cupData, int variantIndex = -1, Color? customLiquidColor = null)
    {
        if (!CanPickUp(cupData)) return false;

        float spawnX = FindBalancedSpawnX();
        Cup newCup = new Cup(cupData, spawnX, variantIndex, customLiquidColor);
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
        UpdateVisualSlots();
        OnCupDelivered?.Invoke(delivered);
        return delivered;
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

        float side = Mathf.Sign(cup.LocalX);
        Vector3 dropPos = (trayTransform != null ? trayTransform.position : transform.position + Vector3.up * 1.4f)
                          + new Vector3(cup.LocalX, 0.15f, 0f);
        Vector2 dropVel = new Vector2(
            (movement != null ? movement.Velocity.x * 0.5f : 0f) + side * Mathf.Max(1.4f, Mathf.Abs(cup.SlideVelocity)),
            1.5f
        );

        SpawnFallingCupBody(cup, dropPos, dropVel, -side * 380f);
        SaloonHUD.ShowNotification("💔 CUP SLID OFF THE TRAY! GO GRAB A NEW ONE!", new Color(1f, 0.32f, 0.28f));

        HandleCupBreak(cup, spawnBreakVfxAtTray: false);
    }

    private void SpawnFallingCupBody(Cup cup, Vector3 worldPos, Vector2 initialVelocity, float angularVel)
    {
        if (cup == null || cup.Data == null) return;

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
        if (cup.IsCracked) sr.color = new Color(1f, 0.68f, 0.68f, 0.96f);

        Transform liquidChild = fallingGo.transform.Find("liquid");
        if (liquidChild != null)
        {
            SpriteRenderer liqSr = liquidChild.GetComponent<SpriteRenderer>();
            if (liqSr != null)
            {
                liqSr.color = cup.LiquidColor;
                liqSr.sortingOrder = 24;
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

        // Ignore collision with the player so the falling cup tumbles cleanly to the floor
        int groundMask = LayerMask.GetMask("Ground");
        if (groundMask == 0) groundMask = 1 << 6;
        CupShardSpawner.ConfigureGroundOnlyCollider(box, groundMask);

        Rigidbody2D rb = fallingGo.GetComponent<Rigidbody2D>();
        if (rb == null) rb = fallingGo.AddComponent<Rigidbody2D>();
        rb.bodyType = RigidbodyType2D.Dynamic;
        rb.gravityScale = 2.6f;
        rb.linearVelocity = initialVelocity;
        rb.angularVelocity = angularVel;

        AudioClip breakClip = cup.Data.BreakSound != null ? cup.Data.BreakSound : defaultBreakSfx;
        FallingCupImpactShatter shatter = fallingGo.AddComponent<FallingCupImpactShatter>();
        shatter.Initialize(cup.Data, cup.Data.BreakEffectPrefab, breakClip);
    }

    private void HandleCupBreak(Cup cup, bool spawnBreakVfxAtTray = true)
    {
        cups.Remove(cup);
        UpdateVisualSlots();

        if (spawnBreakVfxAtTray && cup.Data != null)
        {
            Vector3 breakPos = trayTransform != null ? trayTransform.position + Vector3.up * 0.25f : transform.position + Vector3.up * 1.5f;
            Vector2 playerVel = movement != null ? movement.Velocity : Vector2.zero;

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

        if (CameraFollow2D.Instance != null)
        {
            CameraFollow2D.Instance.Shake(0.2f, 0.25f);
        }

        OnCupBroken?.Invoke(cup);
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
                Cup.SyncVisualFromPrefab(oddCupRenderer, cups[0].Data, cups[0].VariantIndex, cups[0].LiquidColor, true);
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

        for (int i = 0; i < slotRenderers.Length; i++)
        {
            if (slotRenderers[i] == null) continue;

            if (i < cups.Count)
            {
                Cup.SyncVisualFromPrefab(slotRenderers[i], cups[i].Data, cups[i].VariantIndex, cups[i].LiquidColor, true);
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
