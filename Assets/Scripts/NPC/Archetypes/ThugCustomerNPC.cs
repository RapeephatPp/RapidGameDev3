using System.Collections;
using UnityEngine;

/// <summary>
/// Outlaw brawler & gunman: chases the player across floors to either punch their tray (70%)
/// or aim and fire a jumpable bullet from mid-range (30%), taking multiple hits before knockout.
/// </summary>
public class ThugCustomerNPC : CustomerNPC
{
    [Header("Thug Outlaw Settings")]
    [SerializeField] private int thugHealth = 2;
    [SerializeField] private float attackRange = 1.3f;
    [SerializeField] private float punchWindup = 0.35f;
    [SerializeField] private float punchCooldown = 1.35f;
    [SerializeField] private float thugPunchDamage = 50f;

    [Header("Thug Variant Split")]
    [SerializeField, Range(0f, 1f)] private float gunVariantChance = 0.30f;
    [SerializeField] private int meleeBounty = 35;
    [SerializeField] private int gunBounty = 45;

    [Header("Gun Thug Settings")]
    [SerializeField] private Bullet bulletPrefab;
    [SerializeField] private float shootRange = 5.5f;
    [SerializeField] private float shootWindup = 0.65f;
    [SerializeField] private float shootCooldown = 1.6f;
    [SerializeField] private float enemyBulletSpeed = 10f;
    [SerializeField] private float enemyBulletDamage = 55f;
    [SerializeField] private float enemyBulletSlowMultiplier = 0.55f;
    [SerializeField] private float enemyBulletSlowDuration = 1.25f;
    [SerializeField] private Vector2 muzzleLocalOffset = new Vector2(0.45f, 0.55f);
    [SerializeField] private Color meleeThugTint = new Color(0.82f, 0.72f, 0.95f, 1f);
    [SerializeField] private Color gunThugTint = new Color(0.95f, 0.74f, 0.68f, 1f);
    [SerializeField] private Color enemyBulletTint = new Color(1f, 0.38f, 0.18f, 1f);

    private Transform playerTarget;
    private float staggerTimer = 0f;
    private Coroutine attackCoroutine;
    private bool isGunThug = false;
    private bool variantForced = false;
    private bool missingBulletWarned = false;

    public bool IsGunThug => isGunThug;
    public override CustomerArchetype Archetype => CustomerArchetype.Thug;

    protected override Color GetArchetypeTint() => isGunThug ? gunThugTint : meleeThugTint;

    public void ForceVariant(bool armedWithGun)
    {
        isGunThug = armedWithGun;
        variantForced = true;

        Color archCol = GetArchetypeTint();
        if (visuals != null)
        {
            visuals.BaseColor = archCol;
        }
        else
        {
            var sr = GetComponentInChildren<SpriteRenderer>();
            if (sr != null) sr.color = archCol;
        }
    }

    protected override void ApplyArchetypeDefaults()
    {
        thugHealth = Mathf.Max(1, thugHealth);
        walkSpeed = 2.3f;
        if (!variantForced)
        {
            isGunThug = UnityEngine.Random.value < gunVariantChance;
        }

        if (isGunThug)
        {
            PlayerGuideDialogue.Trigger(
                "ThugGunman",
                LocalizationManager.Get("guide.thug_gunman", "Armed outlaw! Jump his shots or shoot him first!"));
        }
        else
        {
            PlayerGuideDialogue.Trigger(
                "ThugBrawler",
                LocalizationManager.Get("guide.thug_brawler", "A thug! Toss mugs with [Q] or shoot him!"));
        }
    }

    protected override CustomerVisualState GetWalkVisualState(int dir) =>
        isGunThug ? CustomerVisualState.GunWalkRight : base.GetWalkVisualState(dir);

    protected override float GetSmokingChance(bool isSmokySaloon) => 0f;

    public override bool IsActivelyCausingTrouble =>
        state != CustomerState.Defeated
        && state != CustomerState.Despawned
        && (base.IsActivelyCausingTrouble
            || state == CustomerState.ChasingPlayer
            || state == CustomerState.AttackingPlayer
            || state == CustomerState.Staggered);

    public void InitializeThug(Vector3 spawnPos, Vector3 exitPos)
    {
        exitPosition = exitPos;
        isInitialized = true;
        ApplyArchetypeSetup();
        state = CustomerState.ChasingPlayer;

        float groundedY = GetGroundedY(spawnPos.x, spawnPos.y);
        transform.position = new Vector3(spawnPos.x, groundedY, spawnPos.z);
        IgnorePhysicalCollisions();
    }

    protected override void UpdateCustomState()
    {
        switch (state)
        {
            case CustomerState.ChasingPlayer:
                UpdateChasingPlayer();
                break;

            case CustomerState.Staggered:
                UpdateStaggered();
                break;
        }
    }

    protected override void OnBeforeDefeat()
    {
        CancelThugAttack();
    }

    protected override bool TryHandleCustomCupHit(CupData cup, Vector2 knockDir, int bountyMult, int extraThiefBounty, int extraSmokerBounty)
    {
        thugHealth--;
        if (thugHealth == 1)
        {
            CancelThugAttack();
            state = CustomerState.Staggered;
            staggerTimer = 1.0f;
            ServeJuiceManager.Instance?.SpawnDazedStars(transform, staggerTimer);
            StartKnockback(knockDir, 0.85f, 0.22f);

            SaloonHUD.ShowNotification("THUG HIT BY FLYING MUG! STAGGERED!", Color.yellow);
        }
        else if (thugHealth <= 0)
        {
            int outlawBounty = (isGunThug ? gunBounty : meleeBounty) * bountyMult;
            DefeatWithBounty(outlawBounty, "OUTLAW BOUNTY", $"OUTLAW KNOCKED OUT BY FLYING MUG! +${outlawBounty} BOUNTY!", knockDir);
        }
        return true;
    }

    protected override bool TryHandleCustomShot(Vector2 hitDirection, Vector3 hitPoint, int bountyMult, int extraThiefBounty, int extraSmokerBounty)
    {
        thugHealth--;
        if (thugHealth == 1)
        {
            CancelThugAttack();
            state = CustomerState.Staggered;
            staggerTimer = 0.85f;
            ServeJuiceManager.Instance?.SpawnBulletCharacterImpact(hitPoint, hitDirection, false);
            ServeJuiceManager.Instance?.SpawnDazedStars(transform, staggerTimer);
            StartKnockback(hitDirection, 0.75f, 0.22f);
            SaloonHUD.ShowNotification("THUG STAGGERED! SHOOT AGAIN!", Color.yellow);
        }
        else if (thugHealth <= 0)
        {
            ServeJuiceManager.Instance?.SpawnBulletCharacterImpact(hitPoint, hitDirection, true);
            int outlawBounty = (isGunThug ? gunBounty : meleeBounty) * bountyMult;
            DefeatWithBounty(outlawBounty, "OUTLAW BOUNTY", $"OUTLAW DEFEATED! +${outlawBounty} BOUNTY!", hitDirection);
        }
        return true;
    }

    private void CancelThugAttack()
    {
        if (attackCoroutine != null)
        {
            StopCoroutine(attackCoroutine);
            attackCoroutine = null;
        }
        visuals?.SetShaderFlash(0f, Color.white);
    }

    private void UpdateChasingPlayer()
    {
        if (isTransitioningStairs) return;

        if (playerTarget == null)
        {
            GameObject p = GetPlayer();
            if (p != null) playerTarget = p.transform;
            if (playerTarget == null) return;
        }

        if (TryNavigateStairs(playerTarget.position, walkSpeed, 2.2f))
        {
            return;
        }

        // On same floor as player
        float diffX = playerTarget.position.x - transform.position.x;
        float dist = Mathf.Abs(diffX);
        float effectiveRange = isGunThug ? shootRange : attackRange;

        if (dist <= effectiveRange)
        {
            if (attackCoroutine == null)
            {
                attackCoroutine = StartCoroutine(isGunThug ? ThugShootRoutine() : ThugPunchRoutine());
            }
        }
        else
        {
            WalkTowardsX(playerTarget.position.x, walkSpeed * 1.15f);
        }
    }

    private IEnumerator ThugPunchRoutine()
    {
        state = CustomerState.AttackingPlayer;

        int dir = 1;
        if (visuals != null && playerTarget != null)
        {
            dir = (playerTarget.position.x >= transform.position.x) ? 1 : -1;
            visuals.SetFacing(dir);
            visuals.SetState(CustomerVisualState.AttackRight, holdFrame: false, forceRestart: true);
        }

        yield return new WaitForSeconds(punchWindup);

        if (state != CustomerState.AttackingPlayer)
        {
            attackCoroutine = null;
            yield break;
        }

        if (playerTarget != null && Vector2.Distance(transform.position, playerTarget.position) <= attackRange + 0.6f)
        {
            PlayerController pc = playerTarget.GetComponent<PlayerController>();
            if (pc != null)
            {
                pc.TakeEnemyHit(slowMultiplier: 0.5f, slowDuration: 1.5f, trayDestabilization: thugPunchDamage, hitSourcePos: transform.position);
                SaloonHUD.ShowNotification(" PUNCHED BY THUG! TRAY DAMAGED!", Color.red);
            }

            if (visuals != null)
            {
                visuals.PlayCheerBounce();
            }
        }

        yield return new WaitForSeconds(0.22f);
        if (state == CustomerState.AttackingPlayer && visuals != null)
        {
            visuals.SetState(dir > 0 ? CustomerVisualState.IdleRight : CustomerVisualState.IdleLeft);
        }

        yield return new WaitForSeconds(Mathf.Max(0f, punchCooldown - 0.22f));

        attackCoroutine = null;
        if (state == CustomerState.AttackingPlayer)
        {
            state = CustomerState.ChasingPlayer;
        }
    }

    private IEnumerator ThugShootRoutine()
    {
        state = CustomerState.AttackingPlayer;

        int dir = (playerTarget != null && playerTarget.position.x >= transform.position.x) ? 1 : -1;
        if (visuals != null)
        {
            visuals.SetFacing(dir);
            visuals.SetState(CustomerVisualState.ShootRight, holdFrame: true, forceRestart: true);
            visuals.SetShaderFlash(0.65f, new Color(1f, 0.35f, 0.2f, 1f));
        }

        ServeJuiceManager.Instance?.SpawnFloatingText(transform.position + Vector3.up * 1.45f, "!", new Color(1f, 0.28f, 0.2f), 1.15f);
        AudioManager.Play(SoundId.GunSpin);

        yield return new WaitForSeconds(shootWindup);
        visuals?.SetShaderFlash(0f, Color.white);

        if (state != CustomerState.AttackingPlayer)
        {
            attackCoroutine = null;
            yield break;
        }

        if (playerTarget != null)
        {
            dir = (playerTarget.position.x >= transform.position.x) ? 1 : -1;
        }
        if (visuals != null)
        {
            visuals.SetFacing(dir);
            visuals.SetState(CustomerVisualState.ShootRight, holdFrame: false, forceRestart: false);
            visuals.SetFrame(1, holdFrame: true);
        }

        AudioManager.Play(SoundId.GunShot);
        Vector3 muzzlePos = transform.position + new Vector3(dir * muzzleLocalOffset.x, muzzleLocalOffset.y, 0f);
        ServeJuiceManager.Instance?.SpawnBulletImpactSparks(muzzlePos, Vector2.right * dir);

        if (bulletPrefab != null)
        {
            Quaternion rot = dir > 0 ? Quaternion.identity : Quaternion.Euler(0f, 0f, 180f);
            Bullet b = Instantiate(bulletPrefab, muzzlePos, rot);
            b.InitializeAsEnemyBullet(
                enemyBulletSpeed,
                enemyBulletDamage,
                enemyBulletSlowMultiplier,
                enemyBulletSlowDuration,
                enemyBulletTint
            );
        }
        else if (!missingBulletWarned)
        {
            missingBulletWarned = true;
            Debug.LogWarning("[ThugCustomerNPC] bulletPrefab is not assigned! Run RapidGD/Setup Thug Animations & Gun Variant (Prefab).", this);
        }

        yield return new WaitForSeconds(0.22f);
        if (state == CustomerState.AttackingPlayer && visuals != null)
        {
            visuals.SetState(CustomerVisualState.ShootRight, holdFrame: true, forceRestart: true);
        }

        yield return new WaitForSeconds(Mathf.Max(0f, shootCooldown - 0.22f));

        attackCoroutine = null;
        if (state == CustomerState.AttackingPlayer)
        {
            state = CustomerState.ChasingPlayer;
        }
    }

    private void UpdateStaggered()
    {
        if (staggerTimer > 0f)
        {
            staggerTimer -= Time.deltaTime;
            if (staggerTimer <= 0f && state == CustomerState.Staggered)
            {
                state = CustomerState.ChasingPlayer;
            }
        }
    }
}
