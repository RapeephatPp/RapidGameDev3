using System.Collections;
using TMPro;
using UnityEngine;

/// <summary>
/// Dine &amp; Dash thief: looks like a regular patron while ordering, pays $0 on serve,
/// optionally steals a chair/table/prop on the way out, shows an Emoji_24 overhead alert,
/// and sprints toward the exit unless stopped by a thrown mug or gunshot.
/// </summary>
public class DineAndDashCustomerNPC : CustomerNPC
{
    [Header("Theft & Chaos")]
    [Range(0f, 1f)]
    [Tooltip("Probability that this Dine & Dash thief grabs a chair, table, or prop when bolting.")]
    [SerializeField] private float stealChance = 0.60f;
    [Tooltip("SpriteRenderer for the Emoji_24 exclamation alert placed on the prefab.")]
    [SerializeField] private SpriteRenderer warningEmojiRenderer;
    [Tooltip("SpriteRenderer child above the thief's head that displays carried stolen loot.")]
    [SerializeField] private SpriteRenderer carriedLootRenderer;
    [Tooltip("Pooled child SpriteRenderers under CarriedLootVisual used for multi-tile props.")]
    [SerializeField] private SpriteRenderer[] carriedLootPieces;
    [Tooltip("Prefab spawned on the floor when a thief carrying loot is stopped.")]
    [SerializeField] private DroppedStolenItem droppedItemPrefab;
    [SerializeField] private Vector3 baseWarningEmojiLocalPos = new Vector3(0f, 2.18125f, 0f);
    [SerializeField] private Vector3 carriedLootLocalOffset = new Vector3(0f, 1.52f, 0f);
    [SerializeField] private float carryWobbleAngle = 11f;
    [SerializeField] private float carryWobbleSpeed = 14f;

    private GameObject thiefOverheadBadge;
    private TMP_Text thiefBadgeTextMesh;
    private Coroutine thiefSprintRoutine;
    private StolenLootRecord carriedLoot;
    private Vector2 lastDefeatHitDir = Vector2.right;
    private Vector3 activeWarningBaseLocalPos;
    private Vector3 activeLootBaseLocalPos;
    private bool hasActiveCarriedPieces;
    private bool isRaidRobber;
    private bool hasRetargetedRaid;
    private Vector3 raidTargetPos;
    private CustomerTable raidTargetTable;
    private float raidWalkTimer;
    private int raidRetryCount;

    public override CustomerArchetype Archetype => CustomerArchetype.DineAndDash;

    public override bool IsActivelyCausingTrouble =>
        state != CustomerState.Defeated
        && state != CustomerState.Despawned
        && (base.IsActivelyCausingTrouble || state == CustomerState.RaidingLoot || state == CustomerState.DashingToExit || carriedLoot != null);

    protected override float GetSmokingChance(bool isSmokySaloon) => 0f;

    protected override bool PaysImmediatelyOnServe => false;

    protected override void Awake()
    {
        base.Awake();
        HideTheftVisuals();
    }

    protected override void Start()
    {
        base.Start();
        if (carriedLoot == null && state != CustomerState.DashingToExit && state != CustomerState.RaidingLoot)
        {
            HideTheftVisuals();
        }
    }

    public void InitializeRaidRobber(Vector3 spawnPos, Vector3 exitPos, bool allowFloor2)
    {
        isRaidRobber = true;
        hasRetargetedRaid = false;
        exitPosition = exitPos;
        pendingDrinkPrice = 0;
        raidWalkTimer = 0f;
        raidRetryCount = 0;
        isInitialized = true;

        ApplyArchetypeSetup();
        IgnorePhysicalCollisions();
        SetSortingOrder(4);

        float groundedY = GetGroundedY(spawnPos.x, spawnPos.y);
        transform.position = new Vector3(spawnPos.x, groundedY, spawnPos.z);

        bool foundTarget = SaloonTheftManager.Instance != null
            && SaloonTheftManager.Instance.TryPickRaidTarget(transform.position, allowFloor2, out raidTargetPos, out raidTargetTable);
        if (!foundTarget)
        {
            raidTargetTable = null;
            raidTargetPos = new Vector3(UnityEngine.Random.Range(-5.5f, 5.5f), transform.position.y, transform.position.z);
        }

        state = CustomerState.RaidingLoot;

        if (warningEmojiRenderer != null)
        {
            warningEmojiRenderer.enabled = true;
            warningEmojiRenderer.transform.localPosition = baseWarningEmojiLocalPos;
            warningEmojiRenderer.transform.localScale = Vector3.one;
            warningEmojiRenderer.sortingOrder = 41;
        }
    }

    protected override void UpdateCustomState()
    {
        if (state == CustomerState.RaidingLoot)
        {
            UpdateRaidingLoot();
        }
    }

    private void UpdateRaidingLoot()
    {
        if (isTransitioningStairs) return;

        raidWalkTimer += Time.deltaTime;

        if (!hasRetargetedRaid && raidTargetTable != null && raidTargetTable.IsTableStolen && SaloonTheftManager.Instance != null)
        {
            hasRetargetedRaid = true;
            bool allowFloor2 = MerchantShopManager.Instance != null && MerchantShopManager.Instance.IsSecondFloorUnlocked;
            if (!SaloonTheftManager.Instance.TryPickRaidTarget(transform.position, allowFloor2, out raidTargetPos, out raidTargetTable))
            {
                raidTargetTable = null;
            }
        }

        float raidSpeed = walkSpeed * 1.15f;
        if (TryNavigateStairs(raidTargetPos, raidSpeed, 2.5f))
        {
            return;
        }

        float dist = Mathf.Abs(raidTargetPos.x - transform.position.x);
        if (dist <= 0.45f || raidWalkTimer >= 18f)
        {
            BeginRaidDashOut();
        }
        else
        {
            WalkTowardsX(raidTargetPos.x, raidSpeed);
        }
    }

    private void BeginRaidDashOut()
    {
        if (state == CustomerState.Defeated || state == CustomerState.Despawned) return;

        if (SaloonTheftManager.Instance != null && carriedLoot == null)
        {
            carriedLoot = SaloonTheftManager.Instance.TryStealLootForRaidThief(transform.position, raidTargetTable, this);
        }

        if (carriedLoot == null && raidRetryCount < 2 && SaloonTheftManager.Instance != null)
        {
            bool allowFloor2 = MerchantShopManager.Instance != null && MerchantShopManager.Instance.IsSecondFloorUnlocked;
            if (SaloonTheftManager.Instance.TryPickRaidTarget(transform.position, allowFloor2, out Vector3 nextPos, out CustomerTable nextTable))
            {
                raidRetryCount++;
                raidWalkTimer = 0f;
                hasRetargetedRaid = false;
                raidTargetPos = nextPos;
                raidTargetTable = nextTable;
                return;
            }
        }

        state = CustomerState.DashingToExit;
        SetupCarryAndWarningVisuals();
        ShowThiefOverheadIndicator();

        if (carriedLoot != null)
        {
            AudioManager.Play(SoundId.ThiefLaugh);
            SaloonHUD.ShowNotification($"THIEF STOLE THE {carriedLoot.displayName}! STOP HIM!", Color.yellow);
            ServeJuiceManager.Instance?.SpawnFloatingText(
                transform.position + Vector3.up * 1.45f,
                $"STOLE {carriedLoot.displayName}!",
                new Color(1f, 0.55f, 0.15f),
                1.15f
            );
        }
        else
        {
            SaloonHUD.ShowNotification("THIEF RAID! STOP HIM!", Color.yellow);
        }

        PlayerGuideDialogue.Trigger(
            "DineAndDashThief",
            LocalizationManager.Get("guide.dine_and_dash", "Thief! [Q] to throw mug or [R-Click] to aim!"));

        if (thiefSprintRoutine != null) StopCoroutine(thiefSprintRoutine);
        thiefSprintRoutine = StartCoroutine(ThiefSprintEffectsRoutine());
    }

    protected override void OnServedUnpaidFeedback(bool isWholeTray)
    {
        ServeJuiceManager.Instance?.SpawnFloatingText(
            transform.position + Vector3.up * 1.0f,
            isWholeTray ? "$0!!!" : "$0!!!!",
            new Color(0.96f, 0.42f, 0.18f),
            1.15f
        );
        PlaySound(serveSound);
    }

    protected override IEnumerator OnFinishedDrinkingRoutine()
    {
        yield return new WaitForSeconds(0.3f);
        if (state == CustomerState.Defeated || state == CustomerState.Despawned) yield break;

        CustomerTable prevTable = assignedTable;
        TableSeatSlot prevSlot = assignedSeatSlot;
        bool wasStanding = IsStandingPatron();
        SetSortingOrder(4);

        if (!wasStanding && visuals != null)
        {
            visuals.SetState(CustomerVisualState.Sit);
            yield return new WaitForSeconds(standUpDuration * 0.5f);
            if (state == CustomerState.Defeated || state == CustomerState.Despawned) yield break;
        }

        ReleaseAssignedSeat();
        float groundedY = GetGroundedY(transform.position.x, transform.position.y);
        transform.position = new Vector3(transform.position.x, groundedY, transform.position.z);

        TryStealLootOnDash(prevTable, prevSlot);

        state = CustomerState.DashingToExit;
        SetupCarryAndWarningVisuals();
        ShowThiefOverheadIndicator();

        if (carriedLoot != null)
        {
            AudioManager.Play(SoundId.ThiefLaugh);
            SaloonHUD.ShowNotification($"THIEF STOLE THE {carriedLoot.displayName}! STOP HIM!", Color.yellow);
            ServeJuiceManager.Instance?.SpawnFloatingText(
                transform.position + Vector3.up * 1.45f,
                $"STOLE {carriedLoot.displayName}!",
                new Color(1f, 0.55f, 0.15f),
                1.15f
            );
        }
        else
        {
            SaloonHUD.ShowNotification("DINE & DASH! SHOOT HIM TO STOP HIM!", Color.yellow);
        }

        PlayerGuideDialogue.Trigger(
            "DineAndDashThief",
            LocalizationManager.Get("guide.dine_and_dash", "Thief! [Q] to throw mug or [R-Click] to aim!"));

        if (thiefSprintRoutine != null) StopCoroutine(thiefSprintRoutine);
        thiefSprintRoutine = StartCoroutine(ThiefSprintEffectsRoutine());
    }

    private void TryStealLootOnDash(CustomerTable prevTable, TableSeatSlot prevSlot)
    {
        if (state == CustomerState.Defeated || state == CustomerState.Despawned) return;
        if (carriedLoot != null || stealChance <= 0f || UnityEngine.Random.value >= stealChance) return;
        if (SaloonTheftManager.Instance == null) return;

        carriedLoot = SaloonTheftManager.Instance.TryStealLootForThief(transform.position, prevTable, prevSlot, this);
    }

    public bool DebugForceStealTableNow(CustomerTable targetTable, Vector3? overrideExitPos = null)
    {
        if (SaloonTheftManager.Instance == null || carriedLoot != null) return false;

        CancelStairsTransition();
        StopAllCoroutines();
        if (orderBubble != null) orderBubble.HideOrder();
        if (overrideExitPos.HasValue) exitPosition = overrideExitPos.Value;

        isInitialized = true;
        IgnorePhysicalCollisions();

        CustomerTable prevTable = targetTable != null ? targetTable : assignedTable;
        ReleaseAssignedSeat();
        SetSortingOrder(4);

        if (targetTable != null)
        {
            float targetX = targetTable.transform.position.x;
            float groundedY = GetGroundedY(targetX, targetTable.transform.position.y);
            transform.position = new Vector3(targetX, groundedY, transform.position.z);
        }
        else
        {
            float groundedY = GetGroundedY(transform.position.x, transform.position.y);
            transform.position = new Vector3(transform.position.x, groundedY, transform.position.z);
        }

        carriedLoot = SaloonTheftManager.Instance.ForceStealTableForThief(transform.position, prevTable, this);
        if (carriedLoot == null) return false;

        AudioManager.Play(SoundId.ThiefLaugh);
        state = CustomerState.DashingToExit;
        SetupCarryAndWarningVisuals();
        ShowThiefOverheadIndicator();

        SaloonHUD.ShowNotification($"[DEBUG] THIEF STOLE THE {carriedLoot.displayName}!", Color.yellow);
        ServeJuiceManager.Instance?.SpawnFloatingText(
            transform.position + Vector3.up * 1.45f,
            $"STOLE {carriedLoot.displayName}!",
            new Color(1f, 0.55f, 0.15f),
            1.15f
        );

        thiefSprintRoutine = StartCoroutine(ThiefSprintEffectsRoutine());
        return true;
    }

    private void SetupCarryAndWarningVisuals()
    {
        activeWarningBaseLocalPos = baseWarningEmojiLocalPos;
        DisableCarriedPieces();

        if (carriedLoot != null && carriedLootRenderer != null)
        {
            Vector3 parentScale = transform.lossyScale;
            float invX = Mathf.Abs(parentScale.x) > 0.001f ? 1f / parentScale.x : 1f;
            float invY = Mathf.Abs(parentScale.y) > 0.001f ? 1f / parentScale.y : 1f;

            if (carriedLoot.tilePieces != null && carriedLoot.tilePieces.Length > 1 && carriedLootPieces != null && carriedLootPieces.Length > 0)
            {
                carriedLootRenderer.enabled = false;
                carriedLootRenderer.transform.localScale = new Vector3(invX, invY, 1f);

                float combinedMinY = float.MaxValue;
                float combinedMaxY = float.MinValue;
                int count = Mathf.Min(carriedLoot.tilePieces.Length, carriedLootPieces.Length);
                for (int i = 0; i < count; i++)
                {
                    StolenTilePiece piece = carriedLoot.tilePieces[i];
                    SpriteRenderer sr = carriedLootPieces[i];
                    if (sr == null || piece.sprite == null) continue;

                    sr.sprite = piece.sprite;
                    sr.color = piece.tileColor;
                    sr.flipX = false;
                    sr.sortingOrder = 12;
                    sr.transform.localPosition = piece.localOffset;
                    sr.transform.localScale = carriedLoot.visualScale;
                    sr.enabled = true;

                    float pieceMinY = piece.localOffset.y + piece.sprite.bounds.min.y * Mathf.Abs(carriedLoot.visualScale.y);
                    float pieceMaxY = piece.localOffset.y + piece.sprite.bounds.max.y * Mathf.Abs(carriedLoot.visualScale.y);
                    if (pieceMinY < combinedMinY) combinedMinY = pieceMinY;
                    if (pieceMaxY > combinedMaxY) combinedMaxY = pieceMaxY;
                }

                if (combinedMinY > combinedMaxY)
                {
                    combinedMinY = 0f;
                    combinedMaxY = 1f;
                }

                activeLootBaseLocalPos = new Vector3(carriedLootLocalOffset.x, carriedLootLocalOffset.y - combinedMinY * Mathf.Abs(invY), 0f);
                carriedLootRenderer.transform.localPosition = activeLootBaseLocalPos;
                carriedLootRenderer.transform.localRotation = Quaternion.identity;
                hasActiveCarriedPieces = true;

                float lootTopY = carriedLootLocalOffset.y + (combinedMaxY - combinedMinY) * Mathf.Abs(invY);
                activeWarningBaseLocalPos = new Vector3(baseWarningEmojiLocalPos.x, Mathf.Max(baseWarningEmojiLocalPos.y, lootTopY + 0.36f), 0f);
            }
            else if (carriedLoot.sprite != null)
            {
                carriedLootRenderer.sprite = carriedLoot.sprite;
                carriedLootRenderer.color = carriedLoot.tint;
                carriedLootRenderer.flipX = carriedLoot.flipX;
                carriedLootRenderer.sortingOrder = 12;

                Vector3 localLootScale = new Vector3(
                    carriedLoot.visualScale.x * invX,
                    carriedLoot.visualScale.y * invY,
                    1f
                );
                carriedLootRenderer.transform.localScale = localLootScale;

                float spriteMinY = carriedLoot.sprite.bounds.min.y * Mathf.Abs(localLootScale.y);
                float spriteHeight = carriedLoot.sprite.bounds.size.y * Mathf.Abs(localLootScale.y);
                activeLootBaseLocalPos = new Vector3(carriedLootLocalOffset.x, carriedLootLocalOffset.y - spriteMinY, 0f);
                carriedLootRenderer.transform.localPosition = activeLootBaseLocalPos;
                carriedLootRenderer.transform.localRotation = Quaternion.identity;
                carriedLootRenderer.enabled = true;

                float lootTopY = carriedLootLocalOffset.y + spriteHeight;
                activeWarningBaseLocalPos = new Vector3(baseWarningEmojiLocalPos.x, Mathf.Max(baseWarningEmojiLocalPos.y, lootTopY + 0.36f), 0f);
            }
            else
            {
                carriedLootRenderer.enabled = false;
            }
        }
        else if (carriedLootRenderer != null)
        {
            carriedLootRenderer.enabled = false;
        }

        if (warningEmojiRenderer != null)
        {
            warningEmojiRenderer.enabled = true;
            warningEmojiRenderer.transform.localPosition = activeWarningBaseLocalPos;
            warningEmojiRenderer.transform.localScale = Vector3.one;
            warningEmojiRenderer.sortingOrder = 41;
        }
    }

    private void DisableCarriedPieces()
    {
        hasActiveCarriedPieces = false;
        if (carriedLootPieces == null) return;
        for (int i = 0; i < carriedLootPieces.Length; i++)
        {
            if (carriedLootPieces[i] != null) carriedLootPieces[i].enabled = false;
        }
    }

    private void HideTheftVisuals()
    {
        if (warningEmojiRenderer != null)
        {
            warningEmojiRenderer.enabled = false;
            warningEmojiRenderer.transform.localPosition = baseWarningEmojiLocalPos;
            warningEmojiRenderer.transform.localScale = Vector3.one;
        }

        DisableCarriedPieces();
        if (carriedLootRenderer != null)
        {
            carriedLootRenderer.enabled = false;
            carriedLootRenderer.transform.localPosition = carriedLootLocalOffset;
            carriedLootRenderer.transform.localRotation = Quaternion.identity;
            carriedLootRenderer.transform.localScale = Vector3.one;
        }
    }

    protected override float GetDashSpeedMultiplier()
    {
        float spreeMult = (UpgradeManager.Instance != null && UpgradeManager.Instance.HasUpgrade(UpgradeCardType.DineAndDashSpree)) ? 1.35f : 1f;
        float carryMult = carriedLoot != null ? Mathf.Clamp(carriedLoot.carrySpeedMultiplier, 0.10f, 1.5f) : 1f;
        return dashSpeedMultiplier * spreeMult * carryMult;
    }

    protected override void OnReachedExitWhileDashing()
    {
        if (carriedLoot != null)
        {
            SaloonTheftManager.Instance?.RecordLootEscaped(carriedLoot);
            int totalLost = pendingDrinkPrice + carriedLoot.escapeFine;
            string lootName = carriedLoot.displayName;
            carriedLoot = null;

            HideThiefOverheadIndicator();
            SaloonHUD.ShowNotification($"THIEF ESCAPED WITH {lootName}! -${totalLost} LOST!", Color.red);
            ServeJuiceManager.Instance?.SpawnFloatingText(
                transform.position + Vector3.up * 1.2f,
                $"-${totalLost} ({lootName} LOST!)",
                new Color(0.95f, 0.25f, 0.2f),
                1.35f
            );
            SaloonVolumeJuice.Instance?.PulseDamage(0.75f);
            return;
        }

        HideThiefOverheadIndicator();
        if (pendingDrinkPrice > 0)
        {
            SaloonHUD.ShowNotification($"DINE & DASH ESCAPED! -${pendingDrinkPrice} LOST!", Color.red);
            ServeJuiceManager.Instance?.SpawnFloatingText(
                transform.position + Vector3.up * 1.2f,
                $"-${pendingDrinkPrice} LOST!",
                new Color(0.95f, 0.25f, 0.2f),
                1.35f
            );
        }
        else
        {
            SaloonHUD.ShowNotification("THIEF ESCAPED!", new Color(1f, 0.55f, 0.2f));
        }
        SaloonVolumeJuice.Instance?.PulseDamage(0.6f);
    }

    protected override bool TryHandleCustomCupHit(CupData cup, Vector2 knockDir, int bountyMult, int extraThiefBounty, int extraSmokerBounty)
    {
        lastDefeatHitDir = knockDir;
        int bounty = pendingDrinkPrice + (20 * bountyMult) + extraThiefBounty;
        string label = pendingDrinkPrice > 0
            ? $"THIEF STOPPED BY FLYING MUG! +${bounty} (TAB RECOVERED + BOUNTY)!"
            : $"THIEF STOPPED BY FLYING MUG! +${bounty} BOUNTY!";
        DefeatWithBounty(bounty, "THIEF APPREHENDED", label, knockDir);
        return true;
    }

    protected override bool TryHandleCustomShot(Vector2 hitDirection, Vector3 hitPoint, int bountyMult, int extraThiefBounty, int extraSmokerBounty)
    {
        lastDefeatHitDir = hitDirection;
        ServeJuiceManager.Instance?.SpawnBulletCharacterImpact(hitPoint, hitDirection, true);
        int bounty = pendingDrinkPrice + (20 * bountyMult) + extraThiefBounty;
        string label = pendingDrinkPrice > 0
            ? $"THIEF CAUGHT! +${bounty} (TAB RECOVERED + BOUNTY)!"
            : $"THIEF CAUGHT! +${bounty} BOUNTY!";
        DefeatWithBounty(bounty, "THIEF APPREHENDED", label, hitDirection);
        return true;
    }

    protected override void OnAfterBountyAwarded()
    {
        DayManager.Instance?.IncrementDrinksServed();
    }

    protected override void OnBeforeDefeat()
    {
        thiefSprintRoutine = null;
        DropCarriedLoot(lastDefeatHitDir);
        HideThiefOverheadIndicator();
    }

    protected override void OnCleanupBeforeDestroy()
    {
        HideThiefOverheadIndicator();

        // Safety net if NPC is destroyed mid-dash without reaching exit or defeat
        if (carriedLoot != null && !carriedLoot.isEscaped && !carriedLoot.isRestored && carriedLoot.activeDroppedItem == null)
        {
            SaloonTheftManager.Instance?.RestoreLoot(carriedLoot);
            carriedLoot = null;
        }
    }

    private void DropCarriedLoot(Vector2 hitDir)
    {
        if (carriedLoot == null || carriedLoot.isRestored || carriedLoot.isEscaped) return;

        StolenLootRecord loot = carriedLoot;
        carriedLoot = null;

        DisableCarriedPieces();
        if (carriedLootRenderer != null)
        {
            carriedLootRenderer.enabled = false;
        }

        if (droppedItemPrefab == null)
        {
            SaloonTheftManager.Instance?.RestoreLoot(loot);
            return;
        }

        Vector3 startPos = carriedLootRenderer != null
            ? carriedLootRenderer.transform.position
            : (transform.position + carriedLootLocalOffset);

        float dirX = Mathf.Sign(hitDir.x != 0f ? hitDir.x : 1f);
        float landX = transform.position.x + dirX * 0.45f;
        float floorSurfaceY = GetGroundedY(landX, transform.position.y) - feetGroundOffset;
        Vector3 landPos = new Vector3(landX, floorSurfaceY + 0.25f, transform.position.z);

        DroppedStolenItem dropped = Instantiate(droppedItemPrefab, startPos, Quaternion.identity);
        loot.activeDroppedItem = dropped;
        dropped.Initialize(loot, startPos, landPos, hitDir);
    }

    private void ShowThiefOverheadIndicator()
    {
        if (thiefOverheadBadge != null) return;

        Vector3 badgeAnchor = warningEmojiRenderer != null
            ? activeWarningBaseLocalPos + new Vector3(0f, 0.42f, 0f)
            : new Vector3(0f, 1.85f, 0f);

        thiefOverheadBadge = new GameObject("ThiefOverheadBadge");
        thiefOverheadBadge.transform.SetParent(transform, false);
        thiefOverheadBadge.transform.localPosition = badgeAnchor;

        TextMeshPro tmp = thiefOverheadBadge.AddComponent<TextMeshPro>();
        int displayValue = pendingDrinkPrice + (carriedLoot != null ? carriedLoot.escapeFine : 0);
        tmp.text = displayValue > 0 ? $"${displayValue}" : "THIEF!";
        tmp.fontSize = 3.6f;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.textWrappingMode = TextWrappingModes.NoWrap;
        tmp.color = new Color(1f, 0.88f, 0.25f);
        if (ServeJuiceManager.Instance != null)
        {
            if (ServeJuiceManager.Instance.FloatingScoreFontAsset != null)
            {
                tmp.font = ServeJuiceManager.Instance.FloatingScoreFontAsset;
            }
            if (ServeJuiceManager.Instance.FloatingScoreMaterial != null)
            {
                tmp.fontSharedMaterial = ServeJuiceManager.Instance.FloatingScoreMaterial;
            }
        }
        MeshRenderer mainMr = thiefOverheadBadge.GetComponent<MeshRenderer>();
        if (mainMr != null) mainMr.sortingOrder = 42;
        thiefBadgeTextMesh = tmp;
    }

    private void HideThiefOverheadIndicator()
    {
        if (thiefSprintRoutine != null)
        {
            StopCoroutine(thiefSprintRoutine);
            thiefSprintRoutine = null;
        }

        if (thiefOverheadBadge != null)
        {
            Destroy(thiefOverheadBadge);
            thiefOverheadBadge = null;
            thiefBadgeTextMesh = null;
        }

        HideTheftVisuals();
    }

    private IEnumerator ThiefSprintEffectsRoutine()
    {
        float dustTimer = 0f;
        Vector3 baseBadgeScale = Vector3.one;

        while (state == CustomerState.DashingToExit)
        {
            dustTimer += Time.deltaTime;
            if (dustTimer >= 0.14f)
            {
                dustTimer = 0f;
                ServeJuiceManager.Instance?.SpawnDustPuff(
                    transform.position + Vector3.up * 0.15f,
                    1,
                    Vector2.up * 0.3f,
                    0.65f
                );
            }

            if (carriedLootRenderer != null && (carriedLootRenderer.enabled || hasActiveCarriedPieces))
            {
                float wobbleSin = Mathf.Sin(Time.time * carryWobbleSpeed);
                float bob = Mathf.Abs(wobbleSin) * 0.06f;
                carriedLootRenderer.transform.localPosition = activeLootBaseLocalPos + new Vector3(0f, bob, 0f);
                carriedLootRenderer.transform.localRotation = Quaternion.Euler(0f, 0f, wobbleSin * carryWobbleAngle);
            }

            if (warningEmojiRenderer != null && warningEmojiRenderer.enabled)
            {
                float alertPulse = (Mathf.Sin(Time.time * 11f) + 1f) * 0.5f;
                warningEmojiRenderer.transform.localPosition = activeWarningBaseLocalPos + new Vector3(0f, alertPulse * 0.08f, 0f);
                warningEmojiRenderer.transform.localScale = Vector3.one * Mathf.Lerp(0.95f, 1.18f, alertPulse);
            }

            if (thiefOverheadBadge != null && thiefBadgeTextMesh != null)
            {
                float pulse = (Mathf.Sin(Time.time * 9f) + 1f) * 0.5f;
                thiefOverheadBadge.transform.localScale = baseBadgeScale * Mathf.Lerp(1.0f, 1.22f, pulse);
                thiefBadgeTextMesh.color = Color.Lerp(
                    new Color(1f, 0.88f, 0.25f),
                    new Color(1f, 0.35f, 0.2f),
                    pulse
                );
            }

            yield return null;
        }

        HideThiefOverheadIndicator();
    }
}
