using UnityEngine;

/// <summary>
/// Controls saloon ambient dust motes attached to the Camera:
/// - Fits particle emitter bounds to camera orthographic viewport (dirty-check cached).
/// - 80/20 Dual Emitter: Soft ambient motes (80%) + Golden twinkling specks with Bloom (20%).
/// - Optimized & Softened Player Wake: capped particle speed, gentle repulsion/swirl, high drag.
/// - Day/Night progression: synchronized with saloon shift phases (throttled).
/// </summary>
[ExecuteAlways]
public class CameraAmbientDust : MonoBehaviour
{
    [Header("Viewport Bounds")]
    [Tooltip("ระยะเผื่อขอบจอ (Padding) เพื่อไม่ให้เห็นฝุ่นเกิดที่ขอบจอพอดี")]
    [SerializeField] private Vector2 screenPadding = new Vector2(3.0f, 2.0f);

    [Header("Dual-Emitter Setup (80/20 Rule)")]
    [SerializeField] private bool enableGoldenTwinkles = true;
    [SerializeField] private float ambientMotesRate = 9.0f;
    [SerializeField] private float goldenTwinklesRate = 2.2f;
    [SerializeField] private int maxAmbientParticles = 45;
    [SerializeField] private int maxGoldenParticles = 15;
    [SerializeField] private Vector2 ambientSizeRange = new Vector2(0.035f, 0.07f);
    [SerializeField] private Vector2 goldenSizeRange = new Vector2(0.06f, 0.11f);

    [Header("Player Wake Reaction (Softened)")]
    [SerializeField] private bool enablePlayerWake = true;
    [SerializeField] private float wakeRadius = 1.2f;
    [SerializeField] private float maxRepulsionGravity = -0.40f;
    [SerializeField] private float maxVortexRotation = 0.35f;
    [SerializeField] private float maxDraftStrength = 0.25f;
    [SerializeField] private float maxParticleVelocityCap = 0.60f;
    [SerializeField] private float playerSpeedThreshold = 4.0f;
    [SerializeField] private float wakeRampSpeed = 5.0f;

    [Header("Time of Day Shift")]
    [SerializeField] private bool enableTimeProgression = true;
    [SerializeField] private Color morningDustTint = new Color(1.0f, 0.94f, 0.82f, 0.55f);
    [SerializeField] private Color eveningDustTint = new Color(1.0f, 0.78f, 0.50f, 0.65f);
    [SerializeField] private Color nightDustTint = new Color(1.0f, 0.65f, 0.42f, 0.55f);

    // Golden Twinkle HDR colors (intensity > 1.0 triggers URP Bloom halo)
    private readonly Color morningGoldenTwinkle = new Color(1.45f, 1.15f, 0.70f, 0.85f);
    private readonly Color eveningGoldenTwinkle = new Color(1.65f, 1.25f, 0.75f, 0.95f);
    private readonly Color nightGoldenTwinkle = new Color(1.35f, 0.90f, 0.50f, 0.80f);

    private Camera targetCamera;
    private ParticleSystem rootPS;
    private ParticleSystem twinklePS;
    private ParticleSystem[] cachedParticleSystems;
    private ParticleSystemForceField wakeForceField;
    private PlayerMovement playerMovement;
    private Transform playerTransform;
    private Vector3 lastPlayerPos;
    private float currentWakeStrength;
    private Vector2 currentDraftDirection;
    private Color currentAmbientTint;
    private Color currentGoldenTint;
    private bool isInitialized = false;

    // Performance Caching
    private float lastOrthoSize = -1f;
    private float lastAspect = -1f;
    private float timeOfDayTimer = 0f;
    private const float TimeOfDayInterval = 0.15f;

    private void Awake()
    {
        rootPS = GetComponent<ParticleSystem>();
        ResolveCamera();
        currentAmbientTint = morningDustTint;
        currentGoldenTint = morningGoldenTwinkle;
        CacheParticleSystems();
    }

    private void Start()
    {
        CacheParticleSystems();
        UpdateShapeBounds(true);

        if (Application.isPlaying && !isInitialized)
        {
            isInitialized = true;
            EnsureDualEmitters();
            if (enablePlayerWake)
            {
                EnsureWakeForceField();
            }
        }
    }

    private void OnEnable()
    {
        CacheParticleSystems();
        UpdateShapeBounds(true);
    }

    private void LateUpdate()
    {
        UpdateShapeBounds(false);

        if (Application.isPlaying)
        {
            if (enablePlayerWake)
            {
                UpdatePlayerWake();
            }

            if (enableTimeProgression)
            {
                timeOfDayTimer += Time.deltaTime;
                if (timeOfDayTimer >= TimeOfDayInterval)
                {
                    timeOfDayTimer = 0f;
                    UpdateTimeOfDayShift();
                }
            }
        }
    }

    private void OnDestroy()
    {
        if (wakeForceField != null && wakeForceField.gameObject != gameObject)
        {
            Destroy(wakeForceField.gameObject);
        }
    }

    private void CacheParticleSystems()
    {
        cachedParticleSystems = GetComponentsInChildren<ParticleSystem>(true);
    }

    private void ResolveCamera()
    {
        if (targetCamera == null)
        {
            targetCamera = GetComponentInParent<Camera>();
        }
        if (targetCamera == null)
        {
            targetCamera = Camera.main;
        }
    }

    private void UpdateShapeBounds(bool force)
    {
        ResolveCamera();
        if (targetCamera == null) return;
        if (cachedParticleSystems == null || cachedParticleSystems.Length == 0)
        {
            CacheParticleSystems();
            if (cachedParticleSystems == null || cachedParticleSystems.Length == 0) return;
        }

        float currentOrtho = targetCamera.orthographicSize;
        float currentAspect = targetCamera.aspect;
        if (!force && Mathf.Approximately(currentOrtho, lastOrthoSize) && Mathf.Approximately(currentAspect, lastAspect))
        {
            return; // Bounds unchanged, skip calculation
        }
        lastOrthoSize = currentOrtho;
        lastAspect = currentAspect;

        // Viewport bounds in orthographic world units
        float height = currentOrtho * 2.0f;
        float width = height * currentAspect;
        Vector3 newScale = new Vector3(width + screenPadding.x, height + screenPadding.y, 1.0f);

        for (int i = 0; i < cachedParticleSystems.Length; i++)
        {
            ParticleSystem ps = cachedParticleSystems[i];
            if (ps == null) continue;

            var shape = ps.shape;
            if (shape.scale != newScale)
            {
                shape.scale = newScale;
            }
        }
    }

    private void EnsureDualEmitters()
    {
        if (!enableGoldenTwinkles || rootPS == null) return;

        // Configure Root ParticleSystem as Ambient Motes (80% volume)
        ConfigureAmbientMotes(rootPS);

        // Find or create GoldenTwinkles child
        Transform twinkleChild = transform.Find("GoldenTwinkles");
        if (twinkleChild != null)
        {
            twinklePS = twinkleChild.GetComponent<ParticleSystem>();
        }

        if (twinklePS == null)
        {
            GameObject childObj = new GameObject("GoldenTwinkles");
            childObj.transform.SetParent(transform, false);
            childObj.transform.localPosition = Vector3.zero;
            childObj.transform.localRotation = Quaternion.identity;
            childObj.transform.localScale = Vector3.one;

            twinklePS = childObj.AddComponent<ParticleSystem>();
            ParticleSystemRenderer twinkleRend = childObj.GetComponent<ParticleSystemRenderer>();
            ParticleSystemRenderer rootRend = rootPS.GetComponent<ParticleSystemRenderer>();
            if (twinkleRend != null && rootRend != null)
            {
                twinkleRend.sharedMaterial = rootRend.sharedMaterial;
                twinkleRend.sortingOrder = 15;
            }
        }

        if (twinklePS != null)
        {
            ConfigureGoldenTwinkles(twinklePS);
        }

        CacheParticleSystems();
    }

    private void ConfigureAmbientMotes(ParticleSystem ps)
    {
        var main = ps.main;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = maxAmbientParticles;
        main.startSize = new ParticleSystem.MinMaxCurve(ambientSizeRange.x, ambientSizeRange.y);
        main.startLifetime = new ParticleSystem.MinMaxCurve(4.5f, 6.5f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.10f, 0.28f);

        var emission = ps.emission;
        emission.rateOverTime = new ParticleSystem.MinMaxCurve(ambientMotesRate * 0.8f, ambientMotesRate * 1.2f);

        var colorLife = ps.colorOverLifetime;
        colorLife.enabled = true;
        colorLife.color = new ParticleSystem.MinMaxGradient(CreateAmbientGradient(currentAmbientTint));

        var limitVel = ps.limitVelocityOverLifetime;
        limitVel.enabled = true;
        limitVel.limit = new ParticleSystem.MinMaxCurve(maxParticleVelocityCap);
        limitVel.dampen = 0.45f;

        var extForces = ps.externalForces;
        extForces.enabled = true;
        extForces.multiplierCurve = new ParticleSystem.MinMaxCurve(0.35f);

        ParticleSystemRenderer rend = ps.GetComponent<ParticleSystemRenderer>();
        if (rend != null)
        {
            rend.sortingOrder = 10;
        }
    }

    private void ConfigureGoldenTwinkles(ParticleSystem ps)
    {
        var main = ps.main;
        main.loop = true;
        main.playOnAwake = true;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = maxGoldenParticles;
        main.startSize = new ParticleSystem.MinMaxCurve(goldenSizeRange.x, goldenSizeRange.y);
        main.startLifetime = new ParticleSystem.MinMaxCurve(3.5f, 5.5f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.12f, 0.32f);

        var shape = ps.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Box;

        var emission = ps.emission;
        emission.rateOverTime = new ParticleSystem.MinMaxCurve(goldenTwinklesRate * 0.8f, goldenTwinklesRate * 1.2f);

        var colorLife = ps.colorOverLifetime;
        colorLife.enabled = true;
        colorLife.color = new ParticleSystem.MinMaxGradient(CreateTwinkleGradient(currentGoldenTint));

        var limitVel = ps.limitVelocityOverLifetime;
        limitVel.enabled = true;
        limitVel.limit = new ParticleSystem.MinMaxCurve(maxParticleVelocityCap);
        limitVel.dampen = 0.45f;

        var noise = ps.noise;
        noise.enabled = true;
        noise.frequency = 0.40f;
        noise.strength = 0.14f;

        var extForces = ps.externalForces;
        extForces.enabled = true;
        extForces.multiplierCurve = new ParticleSystem.MinMaxCurve(0.35f);

        ParticleSystemRenderer rend = ps.GetComponent<ParticleSystemRenderer>();
        if (rend != null)
        {
            rend.sortingOrder = 15;
        }
    }

    private static Gradient CreateAmbientGradient(Color tint)
    {
        Gradient g = new Gradient();
        g.SetKeys(
            new GradientColorKey[] {
                new GradientColorKey(tint, 0.0f),
                new GradientColorKey(tint, 1.0f)
            },
            new GradientAlphaKey[] {
                new GradientAlphaKey(0.0f, 0.0f),
                new GradientAlphaKey(tint.a * 0.85f, 0.15f),
                new GradientAlphaKey(tint.a, 0.50f),
                new GradientAlphaKey(tint.a * 0.75f, 0.85f),
                new GradientAlphaKey(0.0f, 1.0f)
            }
        );
        return g;
    }

    private static Gradient CreateTwinkleGradient(Color hdrColor)
    {
        Gradient g = new Gradient();
        g.SetKeys(
            new GradientColorKey[] {
                new GradientColorKey(hdrColor, 0.0f),
                new GradientColorKey(hdrColor, 0.65f),
                new GradientColorKey(new Color(hdrColor.r * 0.85f, hdrColor.g * 0.85f, hdrColor.b * 0.85f), 1.0f)
            },
            new GradientAlphaKey[] {
                new GradientAlphaKey(0.0f, 0.0f),
                new GradientAlphaKey(hdrColor.a * 0.85f, 0.18f),
                new GradientAlphaKey(hdrColor.a * 0.35f, 0.40f),
                new GradientAlphaKey(hdrColor.a, 0.65f), // Golden Bloom sparkle
                new GradientAlphaKey(hdrColor.a * 0.40f, 0.85f),
                new GradientAlphaKey(0.0f, 1.0f)
            }
        );
        return g;
    }

    private void EnsureWakeForceField()
    {
        if (wakeForceField != null) return;

        Transform childField = transform.Find("DustWakeForceField");
        if (childField != null)
        {
            wakeForceField = childField.GetComponent<ParticleSystemForceField>();
        }

        if (wakeForceField == null)
        {
            GameObject ffObj = new GameObject("DustWakeForceField");
            ffObj.hideFlags = HideFlags.DontSave;
            wakeForceField = ffObj.AddComponent<ParticleSystemForceField>();
        }

        wakeForceField.shape = ParticleSystemForceFieldShape.Sphere;
        wakeForceField.startRange = 0f;
        wakeForceField.endRange = wakeRadius;
        wakeForceField.gravity = new ParticleSystem.MinMaxCurve(0f);
        wakeForceField.rotationSpeed = new ParticleSystem.MinMaxCurve(0f);
        wakeForceField.rotationAttraction = 0.2f;
        wakeForceField.drag = 0.90f; // High drag: particles settle rapidly without shooting across screen
    }

    private void ResolvePlayer()
    {
        if (playerMovement != null && playerTransform != null) return;

        playerMovement = FindAnyObjectByType<PlayerMovement>();
        if (playerMovement != null)
        {
            playerTransform = playerMovement.transform;
            lastPlayerPos = playerTransform.position;
            return;
        }

        GameObject playerObj = GameObject.FindWithTag("Player");
        if (playerObj != null)
        {
            playerTransform = playerObj.transform;
            playerMovement = playerObj.GetComponent<PlayerMovement>();
            lastPlayerPos = playerTransform.position;
        }
    }

    private void UpdatePlayerWake()
    {
        ResolvePlayer();
        EnsureWakeForceField();

        if (wakeForceField == null) return;

        if (playerTransform == null)
        {
            if (currentWakeStrength > 0.001f)
            {
                currentWakeStrength = Mathf.MoveTowards(currentWakeStrength, 0f, Time.deltaTime * wakeRampSpeed);
                ApplyForceFieldStrength(Vector2.zero);
            }
            return;
        }

        Vector3 currentPos = playerTransform.position;
        Vector2 velocity;

        if (playerMovement != null)
        {
            velocity = playerMovement.Velocity;
        }
        else
        {
            float dt = Mathf.Max(0.001f, Time.deltaTime);
            velocity = (Vector2)(currentPos - lastPlayerPos) / dt;
        }
        lastPlayerPos = currentPos;

        // Position the force field at the player's core (Z aligns with 2D world plane 0)
        wakeForceField.transform.position = new Vector3(currentPos.x, currentPos.y + 0.35f, 0f);

        float speed = velocity.magnitude;
        float targetStrength = Mathf.Clamp01(speed / Mathf.Max(0.1f, playerSpeedThreshold));

        // Idle check: skip calculations if player is idle and wake is already zero
        if (targetStrength <= 0.001f && currentWakeStrength <= 0.001f && currentDraftDirection.sqrMagnitude <= 0.0001f)
        {
            return;
        }

        currentWakeStrength = Mathf.MoveTowards(currentWakeStrength, targetStrength, Time.deltaTime * wakeRampSpeed);
        ApplyForceFieldStrength(velocity);
    }

    private void ApplyForceFieldStrength(Vector2 velocity)
    {
        if (wakeForceField == null) return;

        wakeForceField.gravity = new ParticleSystem.MinMaxCurve(Mathf.Lerp(0f, maxRepulsionGravity, currentWakeStrength));
        wakeForceField.rotationSpeed = new ParticleSystem.MinMaxCurve(Mathf.Lerp(0f, maxVortexRotation, currentWakeStrength));

        Vector2 targetDraft = Vector2.zero;
        if (velocity.sqrMagnitude > 0.05f && currentWakeStrength > 0.01f)
        {
            targetDraft = velocity.normalized * (maxDraftStrength * currentWakeStrength);
        }

        currentDraftDirection = Vector2.MoveTowards(currentDraftDirection, targetDraft, Time.deltaTime * 5f);
        wakeForceField.directionX = new ParticleSystem.MinMaxCurve(currentDraftDirection.x);
        wakeForceField.directionY = new ParticleSystem.MinMaxCurve(currentDraftDirection.y);
    }

    private void UpdateTimeOfDayShift()
    {
        Color targetAmbient = morningDustTint;
        Color targetGolden = morningGoldenTwinkle;
        float targetSpeed = 1.0f;

        if (DayManager.Instance != null)
        {
            DayPhase phase = DayManager.Instance.CurrentPhase;
            switch (phase)
            {
                case DayPhase.ActiveShift:
                    float total = Mathf.Max(0.01f, DayManager.Instance.TotalShiftDuration);
                    float rem = Mathf.Clamp(DayManager.Instance.ShiftTimeRemaining, 0f, total);
                    float t = 0.5f - 0.5f * Mathf.Cos(Mathf.Clamp01(1f - rem / total) * Mathf.PI);
                    targetAmbient = Color.Lerp(morningDustTint, eveningDustTint, t);
                    targetGolden = Color.Lerp(morningGoldenTwinkle, eveningGoldenTwinkle, t);
                    targetSpeed = Mathf.Lerp(1.0f, 0.85f, t);
                    break;
                case DayPhase.LastCall:
                    targetAmbient = eveningDustTint;
                    targetGolden = eveningGoldenTwinkle;
                    targetSpeed = 0.85f;
                    break;
                case DayPhase.ShiftSummary:
                    targetAmbient = nightDustTint;
                    targetGolden = nightGoldenTwinkle;
                    targetSpeed = 0.70f;
                    break;
            }
        }

        currentAmbientTint = Color.Lerp(currentAmbientTint, targetAmbient, 0.25f);
        currentGoldenTint = Color.Lerp(currentGoldenTint, targetGolden, 0.25f);

        if (rootPS != null)
        {
            var main = rootPS.main;
            main.simulationSpeed = Mathf.MoveTowards(main.simulationSpeed, targetSpeed, 0.1f);
            var colorLife = rootPS.colorOverLifetime;
            colorLife.color = new ParticleSystem.MinMaxGradient(CreateAmbientGradient(currentAmbientTint));
        }

        if (twinklePS != null)
        {
            var main = twinklePS.main;
            main.simulationSpeed = Mathf.MoveTowards(main.simulationSpeed, targetSpeed * 0.95f, 0.1f);
            var colorLife = twinklePS.colorOverLifetime;
            colorLife.color = new ParticleSystem.MinMaxGradient(CreateTwinkleGradient(currentGoldenTint));
        }
    }
}
