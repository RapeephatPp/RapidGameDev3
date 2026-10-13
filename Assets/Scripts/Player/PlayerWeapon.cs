using System;
using UnityEngine;
using UnityEngine.InputSystem;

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

    // References
    private Rigidbody2D rb;
    private Camera mainCam;
    private InputAction fallbackAttackAction;
    private InputAction fallbackAimAction;

    // Runtime state
    private bool isAiming = false;
    private float nextFireTime;
    private Vector2 aimDirection = Vector2.right;

    // Events
    public event Action<float> OnWeaponFired; // passes stability penalty
    public event Action<bool> OnAimStateChanged;

    public bool IsAiming => isAiming;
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

        // Initialize gun position to right offset
        if (gunPivot != null)
        {
            gunPivot.localPosition = new Vector3(rightAimOffset.x, rightAimOffset.y, gunPivot.localPosition.z);
        }

        // Holster gun on start
        SetAimState(false);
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

    private void OnDestroy()
    {
        fallbackAttackAction?.Dispose();
        fallbackAimAction?.Dispose();
    }

    private void Update()
    {
        UpdateAiming();
        HandleShooting();
    }

    private void UpdateAiming()
    {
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
            gunPivot.localPosition = new Vector3(targetOffset.x, targetOffset.y, gunPivot.localPosition.z);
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
        if (!isAiming) return;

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

        // 3. Apply Recoil Impulse to Player
        if (rb != null)
        {
            rb.AddForce(-aimDirection * recoilForce, ForceMode2D.Impulse);
        }

        // 4. Trigger Recoil Fragility Penalty
        float penaltyMult = UpgradeManager.Instance != null ? UpgradeManager.Instance.RecoilPenaltyMultiplier : 1f;
        OnWeaponFired?.Invoke(recoilStabilityPenalty * penaltyMult);

        // 5. Trigger Screen Shake
        if (CameraFollow2D.Instance != null)
        {
            CameraFollow2D.Instance.Shake(shootScreenShakeDuration, shootScreenShakeMagnitude);
        }
    }
}
