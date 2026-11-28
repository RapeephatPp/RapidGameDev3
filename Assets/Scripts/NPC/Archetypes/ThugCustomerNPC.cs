using System.Collections;
using UnityEngine;

/// <summary>
/// Outlaw brawler: does not order drinks, chases the player across floors to punch their tray,
/// and takes multiple hits (staggering before knockout).
/// </summary>
public class ThugCustomerNPC : CustomerNPC
{
    [Header("Thug Outlaw Settings")]
    [SerializeField] private int thugHealth = 2;
    [SerializeField] private float attackRange = 1.3f;
    [SerializeField] private float punchWindup = 0.35f;
    [SerializeField] private float punchCooldown = 1.35f;
    [SerializeField] private float thugPunchDamage = 50f;

    private Transform playerTarget;
    private float staggerTimer = 0f;
    private Coroutine attackCoroutine;

    public override CustomerArchetype Archetype => CustomerArchetype.Thug;

    protected override Color GetArchetypeTint() => new Color(0.82f, 0.72f, 0.95f, 1f);

    protected override void ApplyArchetypeDefaults()
    {
        thugHealth = Mathf.Max(1, thugHealth);
        walkSpeed = 2.3f;
        PlayerGuideDialogue.Trigger("ThugBrawler", "A thug! Toss mugs with [Q] or shoot him!");
    }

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
            int outlawBounty = 35 * bountyMult;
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
            int outlawBounty = 35 * bountyMult;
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

        if (dist <= attackRange)
        {
            if (attackCoroutine == null)
            {
                attackCoroutine = StartCoroutine(ThugPunchRoutine());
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

        if (visuals != null && playerTarget != null)
        {
            int dir = (playerTarget.position.x > transform.position.x) ? 1 : -1;
            visuals.SetFacing(dir);
            visuals.SetState(dir > 0 ? CustomerVisualState.IdleRight : CustomerVisualState.IdleLeft);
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

        yield return new WaitForSeconds(punchCooldown);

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
