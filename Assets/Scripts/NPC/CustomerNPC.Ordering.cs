using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public partial class CustomerNPC
{
    public void SetupAsGroupMember(List<CustomerNPC> group, bool isLeader)
    {
        isPartOfGroup = true;
        isGroupLeader = isLeader;
        groupMembers = group;

        if (!isGroupLeader && orderBubble != null)
        {
            orderBubble.HideOrder();
        }
    }

    protected void PlayDrinkingVisuals()
    {
        if (visuals == null) return;
        visuals.PlayCheerBounce();
        if (IsStandingPatron())
        {
            bool faceAway = (assignedTable != null && assignedTable.SeatedFacingDirection == 0);
            visuals.SetState(faceAway ? CustomerVisualState.BackStandingDrink : CustomerVisualState.FrontStandingDrink);
        }
        else
        {
            visuals.SetState(CustomerVisualState.SittingDrink);
        }
    }

    public void OnGroupPyramidServed(List<Cup> cups)
    {
        state = CustomerState.Drinking;
        if (orderBubble != null) orderBubble.HideOrder();
        PlayDrinkingVisuals();
        StartCoroutine(DrinkingRoutine());
    }

    private void UpdateWaitingForDrink()
    {
        // Companions in a group wait together with their leader; only the leader's patience timer runs
        if (isPartOfGroup && !isGroupLeader)
        {
            CustomerNPC leader = GetActiveGroupLeader();
            if (leader != null)
            {
                return;
            }
            // If leader is gone or leaving without serving, companion leaves too
            if (orderBubble != null) orderBubble.HideOrder();
            StartCoroutine(StandUpAndExitRoutine());
            return;
        }

        if (patienceTimer > 0f)
        {
            float patienceMult = UpgradeManager.Instance != null ? UpgradeManager.Instance.CustomerPatienceMultiplier : 1f;
            patienceTimer -= Time.deltaTime / Mathf.Max(0.25f, patienceMult);

            float maxPatience = Mathf.Max(1f, EffectivePatienceDuration);
            float patienceRatio = Mathf.Clamp01(patienceTimer / maxPatience);
            if (visuals != null)
            {
                float anger = patienceRatio < 0.32f ? Mathf.Clamp01((0.32f - patienceRatio) / 0.32f) : 0f;
                visuals.SetAngerAmount(anger);
            }

            OnPatienceTick(patienceRatio);
        }
        else
        {
            if (visuals != null) visuals.SetAngerAmount(0f);
            HandlePatienceExpired();
        }
    }

    private CustomerNPC GetActiveGroupLeader()
    {
        if (groupMembers == null) return null;
        for (int i = 0; i < groupMembers.Count; i++)
        {
            CustomerNPC member = groupMembers[i];
            if (member != null && member.gameObject.scene.IsValid() && member.gameObject.activeInHierarchy && !member.IsLeaving && member.isGroupLeader)
            {
                return member;
            }
        }
        return null;
    }

    protected void PromoteNextGroupLeaderIfNeeded()
    {
        if (!isPartOfGroup || !isGroupLeader || groupMembers == null) return;

        for (int i = 0; i < groupMembers.Count; i++)
        {
            CustomerNPC member = groupMembers[i];
            if (member != null && member != this && member.gameObject.scene.IsValid() && member.gameObject.activeInHierarchy && !member.IsLeaving)
            {
                member.isGroupLeader = true;
                if (member.state == CustomerState.WaitingForDrink || member.state == CustomerState.Deciding)
                {
                    member.ChooseNewOrder();
                }
                break;
            }
        }
    }

    private void HandlePatienceExpired()
    {
        if (isCardTableGambler)
        {
            if (orderBubble != null) orderBubble.HideOrder();
            currentOrder = null;
            currentTrayOrder = null;
            if (visuals != null) visuals.SetAngerAmount(0f);
            StartCoroutine(DecideNextOrderRoutine(nextOrderDelay));
            return;
        }

        OnPatienceExpiredReaction();

        if (orderBubble != null) orderBubble.HideOrder();

        // If the group leader's patience expired, all companions in the group leave together!
        if (isPartOfGroup && isGroupLeader && groupMembers != null)
        {
            for (int i = 0; i < groupMembers.Count; i++)
            {
                CustomerNPC companion = groupMembers[i];
                if (companion != null && companion != this && companion.gameObject.scene.IsValid() && companion.gameObject.activeInHierarchy && !companion.IsLeaving)
                {
                    if (companion.orderBubble != null) companion.orderBubble.HideOrder();
                    companion.StartCoroutine(companion.StandUpAndExitRoutine());
                }
            }
        }

        StartCoroutine(StandUpAndExitRoutine());
    }

    public void ReducePatienceByPercentage(float pct)
    {
        if (state == CustomerState.WaitingForDrink)
        {
            patienceTimer = Mathf.Max(1f, patienceTimer - (EffectivePatienceDuration * pct));
            if (orderBubble != null) orderBubble.PlayMismatchFeedback();
        }
    }

    protected IEnumerator DecideNextOrderRoutine(float delay)
    {
        state = CustomerState.Deciding;
        if (orderBubble != null) orderBubble.HideOrder();

        yield return new WaitForSeconds(delay);

        ChooseNewOrder();
    }

    protected void ChooseNewOrder()
    {
        // 0. If part of a dining group: ONLY the group leader orders a Pyramid Tower (requires 3-slot tray); companions wait for it!
        bool canCarryPyramid = PlayerTray.Instance != null && PlayerTray.Instance.MaxSlots >= 3;
        if (isPartOfGroup && canCarryPyramid)
        {
            if (isGroupLeader)
            {
                int index = (availableDrinks != null && availableDrinks.Length > 0) ? UnityEngine.Random.Range(0, availableDrinks.Length) : 0;
                currentOrder = (availableDrinks != null && availableDrinks.Length > 0) ? availableDrinks[index] : null;
                currentTrayOrder = TrayOrder.CreatePyramid(currentOrder);

                if (currentOrder != null && currentTrayOrder != null)
                {
                    currentOrderVariantIndex = currentTrayOrder.PrimaryVariantIndex;
                    currentOrderLiquidColor = currentTrayOrder.PrimaryLiquidColor;
                    state = CustomerState.WaitingForDrink;
                    patienceTimer = EffectivePatienceDuration;

                    if (orderBubble != null)
                    {
                        orderBubble.ShowOrder(currentTrayOrder);
                    }

                    Debug.Log($"[CustomerNPC] Group Leader Pyramid Order: {currentTrayOrder.OrderName} for table {assignedTable?.name}");
                    return;
                }
            }
            else
            {
                // Companion: do not show separate order; wait for the group's Pyramid Tower
                currentOrder = null;
                currentTrayOrder = null;
                patienceTimer = EffectivePatienceDuration;
                state = CustomerState.WaitingForDrink;
                if (orderBubble != null) orderBubble.HideOrder();
                return;
            }
        }

        // 1. Check Odd Cup chance (Cursed Goblets boosts chance to 50%)
        float effOddCupChance = (UpgradeManager.Instance != null && UpgradeManager.Instance.HasUpgrade(UpgradeCardType.CursedGoblets))
            ? Mathf.Max(oddCupChance, 0.50f)
            : oddCupChance;
        if (allowOddCup && oddCupData != null && UnityEngine.Random.value < effOddCupChance)
        {
            currentOrder = oddCupData;
            currentTrayOrder = TrayOrder.CreateSingle(oddCupData);
        }
        else if (availableDrinks != null && availableDrinks.Length > 0)
        {
            int index = UnityEngine.Random.Range(0, availableDrinks.Length);
            currentOrder = availableDrinks[index];

            // Solo customers always order standard individual cups; only Group Leaders order Pyramid Towers!
            currentTrayOrder = TrayOrder.CreateSingle(currentOrder);
        }

        if (currentOrder != null && currentTrayOrder != null)
        {
            currentOrderVariantIndex = currentTrayOrder.PrimaryVariantIndex;
            currentOrderLiquidColor = currentTrayOrder.PrimaryLiquidColor;
            state = CustomerState.WaitingForDrink;
            patienceTimer = EffectivePatienceDuration;

            if (orderBubble != null)
            {
                orderBubble.ShowOrder(currentTrayOrder);
            }

            Debug.Log($"[CustomerNPC] New Tray Order: {currentTrayOrder.OrderName} (Base: ${currentTrayOrder.BaseReward})");
        }
        else
        {
            // Fallback retry
            StartCoroutine(DecideNextOrderRoutine(2f));
        }
    }

    /// <summary>
    /// Forces an immediate order of the specified type for instant debug testing.
    /// </summary>
    public void ForceTestOrder(TrayOrderType orderType, CupData specificDrink = null)
    {
        CupData drink = specificDrink;
        if (drink == null && availableDrinks != null && availableDrinks.Length > 0)
        {
            drink = availableDrinks[UnityEngine.Random.Range(0, availableDrinks.Length)];
        }
        if (drink == null) return;

        currentOrder = drink;
        switch (orderType)
        {
            case TrayOrderType.Pyramid:
                currentTrayOrder = TrayOrder.CreatePyramid(drink);
                break;
            case TrayOrderType.Pair:
                currentTrayOrder = TrayOrder.CreatePair(drink);
                break;
            case TrayOrderType.OddCup:
                CupData oddCup = oddCupData != null ? oddCupData : drink;
                currentOrder = oddCup;
                currentTrayOrder = TrayOrder.CreateSingle(oddCup);
                break;
            default:
                currentTrayOrder = TrayOrder.CreateSingle(drink);
                break;
        }

        currentOrderVariantIndex = currentTrayOrder.PrimaryVariantIndex;
        currentOrderLiquidColor = currentTrayOrder.PrimaryLiquidColor;
        state = CustomerState.WaitingForDrink;
        patienceTimer = patienceDuration;

        if (orderBubble != null)
        {
            orderBubble.ShowOrder(currentTrayOrder);
        }

        Debug.Log($"[CustomerNPC]  Force Test Order: {currentTrayOrder.OrderName} (Type: {orderType})");
    }

    public void ForceTutorialOrder(CupData forcedDrink, int variantIndex = 0, Color? customLiquidColor = null)
    {
        if (forcedDrink == null) return;
        currentOrder = forcedDrink;
        currentOrderVariantIndex = variantIndex;
        currentOrderLiquidColor = customLiquidColor ?? Cup.GetRandomLiquidColor();
        currentTrayOrder = TrayOrder.CreateSingle(forcedDrink, variantIndex, currentOrderLiquidColor);
        state = CustomerState.WaitingForDrink;
        patienceTimer = Mathf.Max(patienceDuration, 120f); // 2 minutes generous patience during tutorial

        if (orderBubble != null)
        {
            orderBubble.ShowOrder(currentTrayOrder);
        }

        Debug.Log($"[CustomerNPC]  Tutorial Order set: {currentOrder.CupName}");
    }

    public bool MatchesOrder(CupData drink, int variantIndex, Color? liquidColor = null)
    {
        if (!HasActiveOrder || drink == null || currentOrder == null) return false;
        bool typeMatches = drink == currentOrder || drink.CupType == currentOrder.CupType;
        // Strict exact variant matching: cup must match the exact variant shown in order bubble
        bool variantMatches = currentOrderVariantIndex < 0 || variantIndex == currentOrderVariantIndex;
        if (!typeMatches || !variantMatches) return false;

        if (liquidColor.HasValue && Cup.HasVisibleLiquid(drink, variantIndex))
        {
            return Cup.AreLiquidColorsSimilar(liquidColor.Value, currentOrderLiquidColor);
        }
        return true;
    }

    public bool IsExactVariantMatch(Cup cup)
    {
        if (cup == null || cup.Data == null) return false;
        return MatchesOrder(cup.Data, cup.VariantIndex, cup.LiquidColor);
    }

    public bool CanAcceptDrink(Cup cup)
    {
        if (cup == null || cup.Data == null) return false;
        return MatchesOrder(cup.Data, cup.VariantIndex, cup.LiquidColor);
    }

    public bool TryDeliverFromTray(PlayerTray tray, GameObject playerObj)
    {
        if (!HasActiveOrder || tray == null || !tray.HasDrinks) return false;

        bool isPyramidOrder = (currentTrayOrder != null && currentTrayOrder.OrderType == TrayOrderType.Pyramid);

        // CASE 1: Whole Pyramid Tray Delivery (For Group / Party Table)
        if (isPyramidOrder)
        {
            // Must have whole pyramid tray or majority surviving cups
            bool hasPyramidQuantity = (tray.CurrentTrayOrder != null && tray.CurrentTrayOrder.OrderType == TrayOrderType.Pyramid) ||
                                      tray.Cups.Count >= 4;

            if (!hasPyramidQuantity)
            {
                if (orderBubble != null)
                {
                    orderBubble.PlayMismatchFeedback();
                }
                if (Time.time - lastMismatchNotifyTime >= 1.25f)
                {
                    lastMismatchNotifyTime = Time.time;
                    SaloonHUD.ShowNotification("❌ THIS GROUP TABLE REQUIRES A WHOLE PYRAMID TRAY (x6)!", new Color(1f, 0.45f, 0.35f));
                }
                return false;
            }

            // Must also match the exact drink type and cup variant shown in this group's order bubble!
            Cup sampleCup = tray.Cups.Count > 0 ? tray.Cups[0] : null;
            bool pyramidMatchesOrder = acceptAnyDrink || (sampleCup != null && CanAcceptDrink(sampleCup));

            if (pyramidMatchesOrder)
            {
                tray.DeliverWholeTray(out List<Cup> deliveredCups, out int brokenCount);
                ExecuteWholeTrayDeliverySuccess(deliveredCups, brokenCount, playerObj);
                return true;
            }
            else
            {
                if (orderBubble != null)
                {
                    orderBubble.PlayMismatchFeedback();
                }
                if (Time.time - lastMismatchNotifyTime >= 1.25f)
                {
                    lastMismatchNotifyTime = Time.time;
                    bool colorMismatchOnly = sampleCup != null && MatchesOrder(sampleCup.Data, sampleCup.VariantIndex);
                    string orderDesc = (currentOrder != null) ? currentOrder.CupName : "matching pyramid";
                    string msg = colorMismatchOnly
                        ? "❌ WRONG PYRAMID COLOR! MATCH THE ORDER BUBBLE!"
                        : $"❌ WRONG PYRAMID! GROUP WANTS: {orderDesc.ToUpper()}!";
                    SaloonHUD.ShowNotification(msg, new Color(1f, 0.38f, 0.32f));
                }
                return false;
            }
        }

        // CASE 2: Single Cup Delivery (For Normal Customers / Standing Cowboys - แยกแก้วแบบปกติ)
        Cup matchedCup = null;
        if (acceptAnyDrink)
        {
            matchedCup = tray.Cups[tray.Cups.Count - 1];
        }
        else
        {
            // Strict exact match: Cup must match drink type AND exact visual variant!
            for (int i = 0; i < tray.Cups.Count; i++)
            {
                if (CanAcceptDrink(tray.Cups[i]))
                {
                    matchedCup = tray.Cups[i];
                    break;
                }
            }
        }

        if (matchedCup != null)
        {
            // Deliver just this one single cup, keeping remaining cups on player tray!
            tray.DeliverDrink(matchedCup);
            ExecuteDeliverySuccess(matchedCup, playerObj);
            return true;
        }
        else
        {
            if (orderBubble != null)
            {
                orderBubble.PlayMismatchFeedback();
            }
            if (Time.time - lastMismatchNotifyTime >= 1.25f)
            {
                lastMismatchNotifyTime = Time.time;
                bool colorMismatchOnly = false;
                for (int i = 0; i < tray.Cups.Count; i++)
                {
                    Cup c = tray.Cups[i];
                    if (c != null && c.Data != null && MatchesOrder(c.Data, c.VariantIndex))
                    {
                        colorMismatchOnly = true;
                        break;
                    }
                }
                string orderDesc = (currentOrder != null) ? currentOrder.CupName : "matching drink";
                string msg = colorMismatchOnly
                    ? "❌ WRONG DRINK COLOR! MATCH THE ORDER BUBBLE!"
                    : $"❌ PATRON WANTS: {orderDesc.ToUpper()}!";
                SaloonHUD.ShowNotification(msg, new Color(1f, 0.38f, 0.32f));
            }
            return false;
        }
    }

    private void ExecuteWholeTrayDeliverySuccess(List<Cup> cupsDelivered, int brokenCount, GameObject playerObj)
    {
        if (cupsDelivered == null || cupsDelivered.Count == 0) return;

        // 1. Calculate Earnings (Base + Contract Bonus + Speed Tip + Quickdraw Bonus + Pyramid Bonus)
        int flatBonus = UpgradeManager.Instance != null ? UpgradeManager.Instance.ExtraDrinkFlatBonus : 0;
        int totalBase = 0;
        foreach (var c in cupsDelivered)
        {
            totalBase += (c.Data != null ? c.Data.BasePrice : 20) + flatBonus;
        }

        float speedRatio = Mathf.Clamp01(patienceTimer / Mathf.Max(1f, EffectivePatienceDuration));
        float tipMultiplier = UpgradeManager.Instance != null ? UpgradeManager.Instance.TipMultiplier : 1.0f;
        int tip = Mathf.RoundToInt(totalBase * maxTipPercentage * speedRatio * tipMultiplier);

        bool isQuickdraw = speedRatio >= 0.55f;
        int quickdrawBonus = isQuickdraw ? Mathf.RoundToInt(totalBase * quickdrawBonusPercentage) : 0;

        // Perfect Pyramid Tower Bonus + Party Night Contract Bonus!
        int pyramidBonus = UpgradeManager.Instance != null ? UpgradeManager.Instance.ExtraPyramidBonus : 0;
        if (currentTrayOrder != null && currentTrayOrder.OrderType == TrayOrderType.Pyramid && cupsDelivered.Count >= 6 && brokenCount == 0)
        {
            pyramidBonus += 25;
            SaloonHUD.ShowNotification("PERFECT PYRAMID TOWER! +$25 BONUS!", new Color(1f, 0.88f, 0.25f));
        }

        int totalEarned = totalBase + tip + quickdrawBonus + pyramidBonus;
        pendingDrinkPrice = totalEarned;
        state = CustomerState.Drinking;

        if (PaysImmediatelyOnServe)
        {
            if (CoinMagnetManager.Instance != null)
            {
                CoinMagnetManager.Instance.SpawnCoins(transform.position, totalEarned);
            }
            totalDeliveredCount += cupsDelivered.Count;
            totalCoinsEarned += totalEarned;

            CupData mainData = cupsDelivered[0].Data;
            OnOrderServed?.Invoke(mainData, totalEarned);
            OnAnyCustomerServed?.Invoke(mainData, totalBase, tip, quickdrawBonus + pyramidBonus, totalEarned);

            Debug.Log($"[CustomerNPC] {(isQuickdraw ? "QUICKDRAW! " : "")}Served Whole Tray ({cupsDelivered.Count} cups)! Base: ${totalBase}, Tip: ${tip}, Bonus: ${quickdrawBonus + pyramidBonus} (Total: ${totalEarned})");
        }
        else
        {
            Debug.Log($"[CustomerNPC] Served suspicious patron whole tray... they look ready to run!");
        }

        // 2. Visual & Audio Reactions
        if (orderBubble != null) orderBubble.HideOrder();

        if (assignedTable != null)
        {
            assignedTable.PlaceServedCups(cupsDelivered);
        }

        // If this customer is part of a dining group, celebrate and drink together with companions
        if (isPartOfGroup && groupMembers != null)
        {
            for (int i = 0; i < groupMembers.Count; i++)
            {
                CustomerNPC companion = groupMembers[i];
                if (companion != null && companion != this && companion.State == CustomerState.WaitingForDrink)
                {
                    companion.OnGroupPyramidServed(cupsDelivered);
                }
            }
        }

        PlayDrinkingVisuals();

        if (playerObj != null)
        {
            PlayerVisuals pVis = playerObj.GetComponent<PlayerVisuals>() ?? playerObj.GetComponentInChildren<PlayerVisuals>();
            if (pVis != null)
            {
                pVis.PlayServeAnimation(0.35f);
            }
        }

        // 2b. Delivery Feedback
        if (!PaysImmediatelyOnServe)
        {
            OnServedUnpaidFeedback(isWholeTray: true);
        }
        else
        {
            ServeJuiceManager.Instance?.SpawnDeliveryJuice(
                origin: transform.position + Vector3.up * 0.8f,
                moneyEarned: totalEarned,
                isQuickdraw: isQuickdraw,
                isExactVariant: true,
                isPyramidTower: true
            );

            PlaySound(serveSound);
            PlaySound(cheerSound);
        }

        // 3. Drinking Routine
        StartCoroutine(DrinkingRoutine());
    }

    public static int CalculateTrickShotBonus(
        float throwDistance,
        float minDistance = 3.5f,
        float maxBonusDistance = 11.5f,
        int minBonus = 5,
        int maxBonus = 15)
    {
        if (throwDistance < minDistance) return 0;
        float t = Mathf.Clamp01((throwDistance - minDistance) / Mathf.Max(0.01f, maxBonusDistance - minDistance));
        return Mathf.RoundToInt(Mathf.Lerp(minBonus, maxBonus, t));
    }

    public bool TryDeliverThrownCup(Cup cup, float throwDistance, GameObject playerObj)
    {
        if (!HasActiveOrder || cup == null || cup.Data == null) return false;
        if (currentTrayOrder != null && currentTrayOrder.OrderType == TrayOrderType.Pyramid) return false;
        if (!acceptAnyDrink && !CanAcceptDrink(cup)) return false;

        int trickShotBonus = CalculateTrickShotBonus(
            throwDistance,
            trickShotMinDistance,
            trickShotMaxBonusDistance,
            trickShotMinBonus,
            trickShotMaxBonus
        );
        ExecuteDeliverySuccess(cup, playerObj, trickShotBonus, isTrickShot: true);
        return true;
    }

    private void ExecuteDeliverySuccess(Cup cup, GameObject playerObj, int trickShotBonus = 0, bool isTrickShot = false)
    {
        // 1. Calculate Earnings (Base + Contract Bonus + Speed Tip + Quickdraw Bonus + Exact Match Bonus + Trick Shot Bonus)
        int flatBonus = UpgradeManager.Instance != null ? UpgradeManager.Instance.ExtraDrinkFlatBonus : 0;
        int basePrice = (cup.Data != null ? cup.Data.BasePrice : 20) + flatBonus;
        float speedRatio = Mathf.Clamp01(patienceTimer / Mathf.Max(1f, EffectivePatienceDuration));
        float tipMultiplier = UpgradeManager.Instance != null ? UpgradeManager.Instance.TipMultiplier : 1.0f;
        int tip = Mathf.RoundToInt(basePrice * maxTipPercentage * speedRatio * tipMultiplier);

        bool isQuickdraw = speedRatio >= 0.55f;
        int quickdrawBonus = isQuickdraw ? Mathf.RoundToInt(basePrice * quickdrawBonusPercentage) : 0;
        bool isExactVariant = IsExactVariantMatch(cup);
        int exactBonus = isExactVariant ? 3 : 0;
        int oddCupContractBonus = (cup.Data != null && cup.Data.CupType == CupType.OddCup && UpgradeManager.Instance != null)
            ? UpgradeManager.Instance.ExtraOddCupBonus
            : 0;
        int totalEarned = basePrice + tip + quickdrawBonus + exactBonus + oddCupContractBonus + trickShotBonus;

        pendingDrinkPrice = totalEarned;
        state = CustomerState.Drinking;

        if (PaysImmediatelyOnServe)
        {
            if (CoinMagnetManager.Instance != null)
            {
                CoinMagnetManager.Instance.SpawnCoins(transform.position, totalEarned);
            }
            totalDeliveredCount++;
            totalCoinsEarned += totalEarned;
            OnOrderServed?.Invoke(cup.Data, totalEarned);
            OnAnyCustomerServed?.Invoke(cup.Data, basePrice, tip, quickdrawBonus + exactBonus + trickShotBonus, totalEarned);
            Debug.Log($"[CustomerNPC] {(isQuickdraw ? " QUICKDRAW! " : "")}{(isExactVariant ? "⭐ PERFECT! " : "")}{(isTrickShot ? "TRICK SHOT! " : "")}Served {cup.Data?.CupName}! Base: ${basePrice}, Tip: ${tip}, Quickdraw: ${quickdrawBonus}, Exact: ${exactBonus}, TrickShot: ${trickShotBonus} (Total: ${totalEarned})");
        }
        else
        {
            Debug.Log($"[CustomerNPC] Served suspicious patron {cup.Data?.CupName}... they look ready to run!");
        }

        // 2. Visual & Audio Reactions
        if (orderBubble != null) orderBubble.HideOrder();

        if (assignedTable != null)
        {
            assignedTable.PlaceServedDrinkForCustomer(this, cup);
        }

        PlayDrinkingVisuals();

        if (playerObj != null)
        {
            PlayerVisuals pVis = playerObj.GetComponent<PlayerVisuals>() ?? playerObj.GetComponentInChildren<PlayerVisuals>();
            if (pVis != null)
            {
                pVis.PlayServeAnimation(0.35f);
            }
        }

        // 2b. Delivery Feedback
        if (!PaysImmediatelyOnServe)
        {
            OnServedUnpaidFeedback(isWholeTray: false);
        }
        else
        {
            ServeJuiceManager.Instance?.SpawnDeliveryJuice(
                origin: transform.position + Vector3.up * 0.8f,
                moneyEarned: totalEarned,
                isQuickdraw: isQuickdraw,
                isExactVariant: isExactVariant,
                isPyramidTower: false
            );

            if (isTrickShot && trickShotBonus > 0)
            {
                ServeJuiceManager.Instance?.SpawnFloatingText(
                    transform.position + Vector3.up * 1.65f,
                    $"TRICK SHOT! +${trickShotBonus}",
                    new Color(1f, 0.88f, 0.25f),
                    1.25f
                );
                SaloonHUD.ShowNotification($"TRICK SHOT! +${trickShotBonus} BONUS!", new Color(1f, 0.86f, 0.25f));
            }

            PlaySound(serveSound);
            PlaySound(cheerSound);
        }

        // 3. Drinking Routine
        StartCoroutine(DrinkingRoutine());
    }

    private IEnumerator DrinkingRoutine()
    {
        AudioManager.Play(SoundId.Drink);
        float duration = Mathf.Max(0.1f, drinkingDuration);
        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            if (assignedTable != null)
            {
                assignedTable.SetServedDrinkLiquidRatioForCustomer(this, 1f - Mathf.Clamp01(elapsed / duration));
            }
            yield return null;
        }

        if (state == CustomerState.Defeated || state == CustomerState.Despawned) yield break;

        if (assignedTable != null)
        {
            assignedTable.SetServedDrinkLiquidRatioForCustomer(this, 0f);
        }

        state = CustomerState.Satisfied;

        if (visuals != null)
        {
            visuals.SetState(IsStandingPatron() ? CustomerVisualState.Idle : CustomerVisualState.IdleSit);
        }

        yield return StartCoroutine(OnFinishedDrinkingRoutine());
    }
}
