using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.Rendering.Universal;

[RequireComponent(typeof(Rigidbody2D))]
public class PlayerWeapon : MonoBehaviour
{
    [Header("Input Actions (Optional)")]
    [SerializeField] private InputActionReference attackActionRef;
    [SerializeField] private InputActionReference aimActionRef;

    [Header("Weapon Hierarchy & Visuals")]
    [Tooltip("Pivot transform that rotates towards the cursor")]
    [SerializeField] private Transform gunPivot;
    [Tooltip("SpriteRenderer of the gun to show/hide when drawing/holstering")]
    [SerializeField] private SpriteRenderer gunRenderer;
    [Tooltip("Muzzle position where bullets spawn")]
    [SerializeField] private Transform firePoint;

    [Header("Weapon Configuration")]
    [SerializeField] private GameObject bulletPrefab;
    [SerializeField] private float fireRate = 0.35f;
    [SerializeField] private float recoilForce = 4.5f;
    [Tooltip("Hold right-click to aim, release to holster")]
    [SerializeField] private bool holdToAim = true;
    [Tooltip("Movement speed multiplier while aiming")]
    [SerializeField] private float aimMoveSpeedMultiplier = 1f;

    [Header("Aim Offsets")]
    [Tooltip("Local position of the gun pivot when aiming right (x >= 0)")]
    [SerializeField] private Vector2 rightAimOffset = new Vector2(0.132f, 0.669f);
    [Tooltip("Local position of the gun pivot when aiming left (x < 0)")]
    [SerializeField] private Vector2 leftAimOffset = new Vector2(-0.08f, 0.669f);
    [Tooltip("Fine-tune rotation angle offset in degrees when aiming left")]
    [SerializeField] private float leftAimAngleOffset = 0f;

    [Header("Fragility & Stability Impact")]
    [Tooltip("Amount of tray stability damage inflicted per shot")]
    [SerializeField] private float recoilStabilityPenalty = 20f;

    [Header("Screen Shake")]
    [SerializeField] private float shootScreenShakeDuration = 0.08f;
    [SerializeField] private float shootScreenShakeMagnitude = 0.12f;

    [Header("Audio")]
    [SerializeField] private AudioClip shootSound;
    [SerializeField] private AudioSource audioSource;

    [Header("Juice & Shell Ejection")]
    [Tooltip("Bullet casing sprite (GunnBullet_2) ejected when firing")]
    [SerializeField] private Sprite casingSprite;
    [Tooltip("Muzzle flash sprite (GunnBullet_3)")]
    [SerializeField] private Sprite muzzleFlashSprite;
    [SerializeField] private AudioClip casingClinkSound;

    [Header("Muzzle Flash Light (URP 2D)")]
    [Tooltip("Persistent Point Light2D child under FirePoint (disabled by default)")]
    [SerializeField] private Light2D muzzleFlashLight;
    [SerializeField] private Color muzzleFlashLightColor = new Color(1.0f, 0.76f, 0.34f, 1.0f);
    [SerializeField] private float muzzleFlashPeakIntensity = 3.2f;
    [SerializeField] private float muzzleFlashOuterRadius = 4.2f;
    [SerializeField] private float muzzleFlashLightDuration = 0.09f;

    // References
    private Rigidbody2D rb;
    private Camera mainCam;
    private InputAction fallbackAttackAction;
    private InputAction fallbackAimAction;

    // Runtime state
    private bool isAiming = false;
    private float nextFireTime;
    private Vector2 aimDirection = Vector2.right;
    private Vector2 recoilKickOffset = Vector2.zero;
    private float muzzleLightTimer = 0f;
    private float muzzleLightActiveRadius = 4.2f;

    // Events
    public event Action<float> OnWeaponFired; // passes stability penalty
    public event Action<bool> OnAimStateChanged;

    public bool IsAiming => isAiming;
    public bool IsGunUnlocked => MerchantShopManager.Instance == null || MerchantShopManager.Instance.IsGunUnlocked;
    public float AimMoveSpeedMultiplier => aimMoveSpeedMultiplier;
    public Vector2 AimDirection => aimDirection;
    public Transform FirePoint => firePoint;
    public Transform GunPivot => gunPivot;
    public Vector2 RightAimOffset
    {
        get => rightAimOffset;
        set => rightAimOffset = value;
    }
    public Vector2 LeftAimOffset
    {
        get => leftAimOffset;
        set => leftAimOffset = value;
    }
    public float LeftAimAngleOffset
    {
        get => leftAimAngleOffset;
        set => leftAimAngleOffset = value;
    }

    private void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        mainCam = Camera.main;

        if (audioSource == null)
        {
            audioSource = GetComponent<AudioSource>();
        }

        ResolveHierarchyReferences();
        SetupInput();

        if (bulletPrefab == null)
        {
            Debug.LogError($"[PlayerWeapon] 'bulletPrefab' is not assigned on '{name}'! The player will not be able to shoot.", this);
        }
        if (firePoint == null)
        {
            Debug.LogWarning($"[PlayerWeapon] 'firePoint' is not assigned on '{name}'. Bullets will spawn at gun pivot or player position.", this);
        }
        if (gunPivot == null)
        {
            Debug.LogWarning($"[PlayerWeapon] 'gunPivot' is missing on '{name}'! Aim rotation will not function.", this);
        }

        // Initialize gun position to right offset
        if (gunPivot != null)
        {
            gunPivot.localPosition = new Vector3(rightAimOffset.x, rightAimOffset.y, gunPivot.localPosition.z);
        }

        // Holster gun on start
        SetAimState(false);

        if (muzzleFlashLight != null)
        {
            muzzleFlashLight.intensity = 0f;
            muzzleFlashLight.enabled = false;
        }
    }

    private void ResolveHierarchyReferences()
    {
        // 1. Locate gunPivot
        if (gunPivot == null)
        {
            Transform found = transform.Find("GunPivot");
            if (found == null) found = transform.Find("Gun");
            if (found == null) found = transform.Find("FirePoint");
            gunPivot = found;
        }

        // 2. Locate gunRenderer
        if (gunRenderer == null && gunPivot != null)
        {
            gunRenderer = gunPivot.GetComponent<SpriteRenderer>();
            if (gunRenderer == null)
            {
                gunRenderer = gunPivot.GetComponentInChildren<SpriteRenderer>();
            }
        }
        if (gunRenderer == null)
        {
            gunRenderer = GetComponentInChildren<SpriteRenderer>();
        }

        // 3. Locate firePoint
        if (gunPivot != null && (firePoint == null || firePoint == gunPivot))
        {
            Transform fp = gunPivot.Find("FirePoint");
            if (fp != null) firePoint = fp;
            else if (firePoint == null) firePoint = gunPivot;
        }
    }

    private void SetupInput()
    {
        // 1. Attack action (Left click)
        if (attackActionRef != null)
        {
            attackActionRef.action.Enable();
        }
        else
        {
            fallbackAttackAction = new InputAction(name: "Attack", type: InputActionType.Button);
            fallbackAttackAction.AddBinding("<Mouse>/leftButton");
            fallbackAttackAction.AddBinding("<Gamepad>/rightTrigger");
            fallbackAttackAction.Enable();
        }

        // 2. Aim action (Right click)
        if (aimActionRef != null)
        {
            aimActionRef.action.Enable();
        }
        else
        {
            fallbackAimAction = new InputAction(name: "Aim", type: InputActionType.Button);
            fallbackAimAction.AddBinding("<Mouse>/rightButton");
            fallbackAimAction.AddBinding("<Gamepad>/leftTrigger");
            fallbackAimAction.Enable();
        }
    }

    private void OnDisable()
    {
        if (muzzleFlashLight != null)
        {
            muzzleFlashLight.intensity = 0f;
            muzzleFlashLight.enabled = false;
        }
        muzzleLightTimer = 0f;
    }

    private void OnDestroy()
    {
        fallbackAttackAction?.Dispose();
        fallbackAimAction?.Dispose();
    }

    private void Update()
    {
        if (PauseMenu.GameIsPaused || Time.timeScale <= 0f) return;

        UpdateMuzzleFlashLight();

        bool merchantShopOpen = MerchantNPCInteractable.Instance != null
            && (MerchantNPCInteractable.Instance.IsShopOpen || MerchantNPCInteractable.Instance.IsTransitioning);
        bool blackjackOpen = BlackjackTableUI.Instance != null && BlackjackTableUI.Instance.IsOpen;
        if (DialogueSequen.IsDialogueOpen || merchantShopOpen || blackjackOpen)
        {
            if (isAiming) SetAimState(false);
            return;
        }

        if (!IsGunUnlocked)
        {
            if (isAiming)
            {
                SetAimState(false);
            }
            if (gunRenderer != null && gunRenderer.enabled)
            {
                gunRenderer.enabled = false;
            }
            if (CheckAimInputTriggered() && MerchantShopManager.Instance != null)
            {
                MerchantShopManager.Instance.TryNotifyLockedFeature(
                    LocalizationManager.Get("shop.locked.revolver", "Unlock Revolver at the Merchant first!"));
            }
            return;
        }

        UpdateAiming();
        HandleShooting();
    }

    private void UpdateAiming()
    {
        if (PauseMenu.GameIsPaused || Time.timeScale <= 0f) return;

        bool aimPressed = CheckAimInput();

        if (holdToAim)
        {
            if (aimPressed != isAiming)
            {
                SetAimState(aimPressed);
            }
        }
        else
        {
            // Toggle mode
            if (CheckAimInputTriggered())
            {
                SetAimState(!isAiming);
            }
        }

        // If aiming, orient gun towards mouse cursor
        if (isAiming)
        {
            OrientGunTowardsCursor();
        }
    }

    private bool CheckAimInput()
    {
        if (PauseMenu.GameIsPaused || Time.timeScale <= 0f) return false;
        if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject()) return false;

        if (aimActionRef != null && aimActionRef.action.enabled)
        {
            return aimActionRef.action.IsPressed();
        }
        if (fallbackAimAction != null && fallbackAimAction.enabled)
        {
            return fallbackAimAction.IsPressed();
        }
        if (Mouse.current != null)
        {
            return Mouse.current.rightButton.isPressed;
        }
        return false;
    }

    private bool CheckAimInputTriggered()
    {
        if (PauseMenu.GameIsPaused || Time.timeScale <= 0f) return false;
        if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject()) return false;

        if (aimActionRef != null && aimActionRef.action.enabled)
        {
            return aimActionRef.action.WasPressedThisFrame();
        }
        if (fallbackAimAction != null && fallbackAimAction.enabled)
        {
            return fallbackAimAction.WasPressedThisFrame();
        }
        if (Mouse.current != null)
        {
            return Mouse.current.rightButton.wasPressedThisFrame;
        }
        return false;
    }

    private void SetAimState(bool aiming)
    {
        isAiming = aiming;

        // Show gun when aiming, hide/holster when not aiming
        if (gunRenderer != null)
        {
            gunRenderer.enabled = isAiming;
        }

        OnAimStateChanged?.Invoke(isAiming);
    }

    private void OrientGunTowardsCursor()
    {
        if (mainCam == null)
        {
            mainCam = Camera.main;
            if (mainCam == null) return;
        }

        Vector2 mousePosScreen = Vector2.zero;
        if (Mouse.current != null)
        {
            mousePosScreen = Mouse.current.position.ReadValue();
        }

        Vector3 mouseWorldPos = mainCam.ScreenToWorldPoint(mousePosScreen);
        mouseWorldPos.z = 0f;

        // Determine left vs right aim stance relative to player center
        bool isAimingLeft = mouseWorldPos.x < transform.position.x;
        Vector2 targetOffset = isAimingLeft ? leftAimOffset : rightAimOffset;

        // Apply aim offset to gunPivot before computing pivot-to-cursor diff
        if (gunPivot != null)
        {
            recoilKickOffset = Vector2.MoveTowards(recoilKickOffset, Vector2.zero, Time.deltaTime * 1.5f);
            gunPivot.localPosition = new Vector3(targetOffset.x + recoilKickOffset.x, targetOffset.y + recoilKickOffset.y, gunPivot.localPosition.z);
        }

        Vector2 pivotPos = gunPivot != null ? (Vector2)gunPivot.position : (Vector2)(transform.position + (Vector3)targetOffset);
        Vector2 diff = (Vector2)mouseWorldPos - pivotPos;

        if (diff.sqrMagnitude > 0.001f)
        {
            aimDirection = diff.normalized;
        }

        if (gunPivot != null)
        {
            float angle = Mathf.Atan2(aimDirection.y, aimDirection.x) * Mathf.Rad2Deg;
            if (isAimingLeft)
            {
                angle += leftAimAngleOffset;
            }
            gunPivot.rotation = Quaternion.Euler(0, 0, angle);

            // Flip Y scale so gun sprite is never upside-down when aiming to the left
            Vector3 scale = gunPivot.localScale;
            scale.x = Mathf.Abs(scale.x);
            scale.y = isAimingLeft ? -Mathf.Abs(scale.y) : Mathf.Abs(scale.y);
            gunPivot.localScale = scale;
        }
    }

    private void HandleShooting()
    {
        // Can only shoot when weapon is drawn and aiming!
        if (!IsGunUnlocked) return;
        if (!isAiming) return;
        if (PauseMenu.GameIsPaused || Time.timeScale <= 0f) return;
        if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject()) return;

        bool isAttackPressed = false;
        if (attackActionRef != null && attackActionRef.action.enabled)
        {
            isAttackPressed = attackActionRef.action.IsPressed();
        }
        else if (fallbackAttackAction != null && fallbackAttackAction.enabled)
        {
            isAttackPressed = fallbackAttackAction.IsPressed();
        }
        else if (Mouse.current != null)
        {
            isAttackPressed = Mouse.current.leftButton.isPressed;
        }

        if (isAttackPressed && Time.time >= nextFireTime)
        {
            nextFireTime = Time.time + fireRate;
            Shoot();
        }
    }

    private void Shoot()
    {
        // 1. Spawn bullet
        Transform spawnPoint = firePoint != null ? firePoint : (gunPivot != null ? gunPivot : transform);
        if (bulletPrefab != null && spawnPoint != null)
        {
            Instantiate(bulletPrefab, spawnPoint.position, spawnPoint.rotation);
        }

        // 2. Play Audio
        if (shootSound != null && audioSource != null)
        {
            audioSource.PlayOneShot(shootSound);
        }

        // 3. Apply Recoil Impulse & Buckshot Knockback to Player
        bool isBuckshot = UpgradeManager.Instance != null && UpgradeManager.Instance.HasUpgrade(UpgradeCardType.HighProofRecoil);
        float knockbackMult = UpgradeManager.Instance != null ? UpgradeManager.Instance.GunKnockbackMultiplier : 1f;
        PlayerMovement movement = GetComponent<PlayerMovement>() ?? GetComponentInParent<PlayerMovement>();
        if (movement != null)
        {
            Vector2 recoilVel = -aimDirection.normalized * (recoilForce * (isBuckshot ? knockbackMult : 0.65f));
            movement.ApplyRecoilKnockback(recoilVel, isBuckshot ? 0.28f : 0.08f);
        }
        else if (rb != null)
        {
            rb.AddForce(-aimDirection * recoilForce * knockbackMult, ForceMode2D.Impulse);
        }

        // 4. Trigger Recoil Fragility Penalty
        float penaltyMult = UpgradeManager.Instance != null ? UpgradeManager.Instance.RecoilPenaltyMultiplier : 1f;
        OnWeaponFired?.Invoke(recoilStabilityPenalty * penaltyMult);
        BartenderTutorialManager.Instance?.NotifyMischief(MischiefType.WildGunfire);

        // 5. Trigger Screen Shake
        if (CameraFollow2D.Instance != null)
        {
            float shakeDur = isBuckshot ? 0.20f : shootScreenShakeDuration;
            float shakeMag = isBuckshot ? 0.28f : shootScreenShakeMagnitude;
            CameraFollow2D.Instance.Shake(shakeDur, shakeMag);
        }

        // 6. Visual Gun Slide Kickback
        recoilKickOffset = -aimDirection.normalized * (isBuckshot ? 0.32f : 0.14f);

        // 7. Muzzle Flash Pop (GunnBullet_3) & Buckshot Sparks
        SpawnMuzzleFlash(spawnPoint.position, aimDirection);
        if (isBuckshot && ServeJuiceManager.Instance != null)
        {
            ServeJuiceManager.Instance.SpawnBulletImpactSparks(spawnPoint.position, aimDirection);
        }

        // 8. Eject Brass Shell Casing (GunnBullet_2) from breach/cylinder
        Vector3 breachPos = (gunPivot != null ? gunPivot.position : transform.position) - (Vector3)aimDirection.normalized * 0.12f + Vector3.up * 0.05f;
        EjectCasing(breachPos, aimDirection);
    }

    private bool missingWeaponVfxWarned = false;

    private void WarnIfMissingWeaponVfxSprites()
    {
        if (casingSprite == null || muzzleFlashSprite == null)
        {
            if (!missingWeaponVfxWarned)
            {
                missingWeaponVfxWarned = true;
                Debug.LogWarning($"[PlayerWeapon] 'casingSprite' or 'muzzleFlashSprite' is not assigned on '{name}'.", this);
            }
        }
    }

    private void SpawnMuzzleFlash(Vector3 pos, Vector2 aimDir)
    {
        WarnIfMissingWeaponVfxSprites();
        GameObject flashGo = new GameObject("MuzzleFlash");
        flashGo.layer = 2; // Ignore Raycast
        flashGo.transform.position = pos;

        float angle = Mathf.Atan2(aimDir.y, aimDir.x) * Mathf.Rad2Deg;
        flashGo.transform.rotation = Quaternion.Euler(0, 0, angle);

        SpriteRenderer sr = flashGo.AddComponent<SpriteRenderer>();
        sr.sprite = (muzzleFlashSprite != null) ? muzzleFlashSprite : (ServeJuiceManager.Instance != null ? ServeJuiceManager.Instance.ProceduralStarSprite : null);
        if (sr.sprite != null)
        {
            sr.color = Color.white; // GunnBullet_3 bright yellow pixel colors
            sr.sortingOrder = 32;
            float scaleY = (aimDir.x < 0f) ? -1f : 1f;
            float scaleRnd = UnityEngine.Random.Range(1.15f, 1.45f);
            flashGo.transform.localScale = new Vector3(scaleRnd, scaleY * scaleRnd, 1f);
        }

        TriggerMuzzleFlashLight(pos);
        Destroy(flashGo, 0.05f);
    }

    private void TriggerMuzzleFlashLight(Vector3 worldPos)
    {
        if (muzzleFlashLight == null) return;
        muzzleFlashLight.transform.position = worldPos;
        muzzleFlashLight.color = muzzleFlashLightColor;
        muzzleLightActiveRadius = muzzleFlashOuterRadius * UnityEngine.Random.Range(0.92f, 1.12f);
        muzzleFlashLight.pointLightOuterRadius = muzzleLightActiveRadius;
        muzzleFlashLight.intensity = muzzleFlashPeakIntensity;
        muzzleFlashLight.enabled = true;
        muzzleLightTimer = Mathf.Max(0.02f, muzzleFlashLightDuration);
    }

    private void UpdateMuzzleFlashLight()
    {
        if (muzzleLightTimer <= 0f || muzzleFlashLight == null) return;

        muzzleLightTimer -= Time.deltaTime;
        if (muzzleLightTimer <= 0f)
        {
            muzzleLightTimer = 0f;
            muzzleFlashLight.intensity = 0f;
            muzzleFlashLight.enabled = false;
            return;
        }

        float ratio = Mathf.Clamp01(muzzleLightTimer / Mathf.Max(0.01f, muzzleFlashLightDuration));
        muzzleFlashLight.intensity = muzzleFlashPeakIntensity * ratio * ratio;
        muzzleFlashLight.pointLightOuterRadius = muzzleLightActiveRadius * Mathf.Lerp(0.65f, 1f, ratio);
    }

    private void EjectCasing(Vector3 origin, Vector2 aimDir)
    {
        WarnIfMissingWeaponVfxSprites();
        if (casingSprite == null) return;

        GameObject casingGo = new GameObject("BulletCasing");
        casingGo.layer = 2; // Ignore Raycast so bullets never hit it!
        casingGo.transform.position = origin;

        SpriteRenderer sr = casingGo.AddComponent<SpriteRenderer>();
        sr.sprite = casingSprite;
        sr.sortingOrder = 22;

        CircleCollider2D col = casingGo.AddComponent<CircleCollider2D>();
        col.radius = 0.05f;

        // Ensure casing ONLY collides with ground floor planks, never bullets or players
        int groundMask = LayerMask.GetMask("Ground");
        if (groundMask == 0) groundMask = 1 << 6;
        col.includeLayers = groundMask;
        col.excludeLayers = ~groundMask;

        // Ignore collision with all player colliders
        Collider2D[] pCols = transform.root.GetComponentsInChildren<Collider2D>();
        foreach (var pCol in pCols)
        {
            if (pCol != null && pCol.enabled)
            {
                Physics2D.IgnoreCollision(col, pCol, true);
            }
        }

        Rigidbody2D casingRb = casingGo.AddComponent<Rigidbody2D>();
        casingRb.gravityScale = 3.2f;

        // Eject up and backward relative to player aim
        float ejectAngleOffset = UnityEngine.Random.Range(100f, 140f) * Mathf.Sign(aimDir.x != 0 ? -aimDir.x : -1f);
        float baseAngle = Mathf.Atan2(aimDir.y, aimDir.x) * Mathf.Rad2Deg + ejectAngleOffset;
        float rad = baseAngle * Mathf.Deg2Rad;
        Vector2 ejectDir = new Vector2(Mathf.Cos(rad), Mathf.Sin(rad));
        float ejectSpeed = UnityEngine.Random.Range(3.5f, 5.2f);

        casingRb.linearVelocity = ejectDir * ejectSpeed + Vector2.up * UnityEngine.Random.Range(1.2f, 2.2f);
        casingRb.angularVelocity = UnityEngine.Random.Range(-900f, 900f);

        BulletCasingJuice juice = casingGo.AddComponent<BulletCasingJuice>();
        juice.Initialize(casingClinkSound);
    }
}

public class BulletCasingJuice : MonoBehaviour
{
    private AudioClip clinkSfx;
    private int bounceCount = 0;

    public void Initialize(AudioClip sfx)
    {
        clinkSfx = sfx;
        StartCoroutine(LifeRoutine());
    }

    private void OnCollisionEnter2D(Collision2D collision)
    {
        bounceCount++;
        if (bounceCount == 1)
        {
            if (clinkSfx != null)
            {
                AudioSource.PlayClipAtPoint(clinkSfx, transform.position, 0.35f);
            }
            else
            {
                ServeJuiceManager.Instance?.PlayProceduralClink(transform.position, 0.3f);
            }
        }
    }

    private System.Collections.IEnumerator LifeRoutine()
    {
        yield return new WaitForSeconds(1.8f);
        Collider2D col = GetComponent<Collider2D>();
        if (col != null) col.enabled = false;
        Rigidbody2D rb = GetComponent<Rigidbody2D>();
        if (rb != null) rb.bodyType = RigidbodyType2D.Kinematic;

        SpriteRenderer sr = GetComponent<SpriteRenderer>();
        Color startCol = sr != null ? sr.color : Color.white;
        float fadeDuration = 0.5f;
        float t = 0f;

        while (t < fadeDuration)
        {
            t += Time.deltaTime;
            if (sr != null)
            {
                sr.color = new Color(startCol.r, startCol.g, startCol.b, Mathf.Lerp(1f, 0f, t / fadeDuration));
            }
            yield return null;
        }

        Destroy(gameObject);
    }
}
