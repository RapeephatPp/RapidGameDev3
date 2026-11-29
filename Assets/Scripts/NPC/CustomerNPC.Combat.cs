using System.Collections;
using UnityEngine;

public partial class CustomerNPC
{
    public void StartKnockback(Vector2 hitDirection, float distance, float duration)
    {
        if (state == CustomerState.Defeated || state == CustomerState.Despawned) return;
        if (knockbackCoroutine != null) StopCoroutine(knockbackCoroutine);
        knockbackCoroutine = StartCoroutine(KnockbackRoutine(hitDirection, distance, duration));
    }

    private IEnumerator KnockbackRoutine(Vector2 hitDirection, float distance, float duration)
    {
        float dirX = Mathf.Sign(hitDirection.x != 0 ? hitDirection.x : 1f);
        float startX = transform.position.x;
        float startY = transform.position.y;
        float targetX = startX + dirX * distance;

        // Check horizontal raycast to not penetrate walls
        int obstacleMask = LayerMask.GetMask("Default", "Ground");
        if (obstacleMask != 0)
        {
            RaycastHit2D hit = Physics2D.Raycast(transform.position + Vector3.up * 0.4f, Vector2.right * dirX, distance, obstacleMask);
            if (hit.collider != null && !hit.collider.isTrigger && !hit.transform.IsChildOf(transform))
            {
                targetX = hit.point.x - dirX * 0.2f;
            }
        }

        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            float easeOut = 1f - Mathf.Pow(1f - t, 2f); // quadratic ease-out

            float curX = Mathf.Lerp(startX, targetX, easeOut);
            float gy = GetGroundedY(curX, startY);
            transform.position = new Vector3(curX, gy, transform.position.z);
            yield return null;
        }

        float finalGy = GetGroundedY(targetX, startY);
        transform.position = new Vector3(targetX, finalGy, transform.position.z);
        knockbackCoroutine = null;
    }

    private void StopAllActiveBehaviorCoroutines()
    {
        CancelStairsTransition();
        StopAllCoroutines();
        knockbackCoroutine = null;
        currentOrder = null;
        currentTrayOrder = null;
    }

    protected void DefeatWithBounty(int totalBounty, string reason, string notificationText, Vector2 hitDir)
    {
        StopAllActiveBehaviorCoroutines();
        state = CustomerState.Defeated;
        ReleaseAssignedSeat();
        SetSortingOrder(4);
        if (orderBubble != null) orderBubble.HideOrder();
        OnBeforeDefeat();

        if (CoinMagnetManager.Instance != null && totalBounty > 0)
        {
            CoinMagnetManager.Instance.SpawnCoins(transform.position, totalBounty);
        }
        DayManager.Instance?.AddBounty(totalBounty, reason);
        OnAfterBountyAwarded();

        if (totalBounty > 0)
        {
            ServeJuiceManager.Instance?.SpawnFloatingText(transform.position + Vector3.up * 1.25f, $"+${totalBounty}", new Color(0.35f, 0.88f, 0.42f), 1.15f);
            SaloonVolumeJuice.Instance?.PulseGoldenGlow(0.75f);
        }
        if (!string.IsNullOrEmpty(notificationText))
        {
            SaloonHUD.ShowNotification(notificationText, new Color(0.35f, 0.95f, 0.45f));
        }
        StartCoroutine(DefeatedRoutine(hitDir));
    }

    /// <summary>
    /// Invoked when a thrown or falling mug physically impacts this NPC.
    /// Deals damage/stagger to hostiles, catches running thieves, or splashes/annoys innocent patrons.
    /// </summary>
    public void TakeCupHit(CupData cup, Vector2 hitVelocity, Color liquidColor)
    {
        if (state == CustomerState.Defeated || state == CustomerState.Despawned) return;

        Vector2 knockDir = hitVelocity.sqrMagnitude > 0.05f ? hitVelocity.normalized : Vector2.right;

        if (visuals != null)
        {
            visuals.PlayHitReaction(knockDir, 0.85f);
        }

        int bountyMult = UpgradeManager.Instance != null ? UpgradeManager.Instance.OutlawBountyMultiplier : 1;
        int extraThiefBounty = UpgradeManager.Instance != null ? UpgradeManager.Instance.ExtraThiefBounty : 0;
        int extraSmokerBounty = UpgradeManager.Instance != null ? UpgradeManager.Instance.ExtraSmokerBounty : 0;

        if (TryHandleCustomCupHit(cup, knockDir, bountyMult, extraThiefBounty, extraSmokerBounty))
        {
            return;
        }

        // Smoking Patron (Breaking Saloon's No Smoking Rule!)
        if (isSmoking)
        {
            EnsureCigaretteProp(false);
            int smokerBounty = (noSmokingBounty * bountyMult) + extraSmokerBounty;
            DefeatWithBounty(smokerBounty, "NO SMOKING ENFORCED", $"NO SMOKING IN THE SALOON! +${smokerBounty} BOUNTY!", knockDir);
            return;
        }

        // Innocent Patrons
        StartKnockback(knockDir, 0.45f, 0.18f);
        ReducePatienceByPercentage(0.30f);
        SaloonHUD.ShowNotification("'HEY! WATCH IT!' (-30% PATIENCE)", new Color(1f, 0.45f, 0.25f));
        BartenderCounter.Instance?.TriggerBartenderApologize(1.8f);
    }

    public void OnShot(Vector2 hitDirection)
    {
        if (state == CustomerState.Defeated || state == CustomerState.Despawned) return;

        if (visuals != null) visuals.PlayHitReaction(hitDirection, 1.25f);
        ServeJuiceManager.Instance?.DoHitstop(0.055f);
        if (CameraFollow2D.Instance != null)
        {
            CameraFollow2D.Instance.Shake(0.14f, 0.18f);
        }

        Vector3 hitPoint = transform.position + Vector3.up * 0.5f;
        int bountyMult = UpgradeManager.Instance != null ? UpgradeManager.Instance.OutlawBountyMultiplier : 1;
        int extraThiefBounty = UpgradeManager.Instance != null ? UpgradeManager.Instance.ExtraThiefBounty : 0;
        int extraSmokerBounty = UpgradeManager.Instance != null ? UpgradeManager.Instance.ExtraSmokerBounty : 0;

        if (TryHandleCustomShot(hitDirection, hitPoint, bountyMult, extraThiefBounty, extraSmokerBounty))
        {
            return;
        }

        // Smoking Patron (Breaking Saloon's No Smoking Rule -> Legal to Shoot!)
        if (isSmoking)
        {
            EnsureCigaretteProp(false);
            ServeJuiceManager.Instance?.SpawnBulletCharacterImpact(hitPoint, hitDirection, true);
            int smokerBounty = (noSmokingBounty * bountyMult) + extraSmokerBounty;
            DefeatWithBounty(smokerBounty, "NO SMOKING ENFORCED", $"NO SMOKING IN THE SALOON! +${smokerBounty} BOUNTY!", hitDirection);
            return;
        }

        // Hit an innocent seated or walking customer!
        BartenderTutorialManager.Instance?.NotifyMischief(MischiefType.CustomerShot);
        ServeJuiceManager.Instance?.SpawnBulletCharacterImpact(hitPoint, hitDirection, false);

        int fineAmount = 0;
        bool wasFined = DayManager.Instance != null && DayManager.Instance.RecordInnocentCustomerShot(out fineAmount);

        if (wasFined)
        {
            ServeJuiceManager.Instance?.SpawnFloatingText(transform.position + Vector3.up * 1.25f, $"-${fineAmount}", new Color(0.95f, 0.28f, 0.22f), 1.15f);
            SaloonHUD.ShowNotification($"SHERIFF FINE! PATRON SHOT! (-${fineAmount})", Color.red);
            SaloonVolumeJuice.Instance?.PulseDamage(0.85f);
        }
        else
        {
            ServeJuiceManager.Instance?.SpawnFloatingText(transform.position + Vector3.up * 1.25f, "WARNING!", new Color(1f, 0.85f, 0.25f), 1.25f);
            SaloonHUD.ShowNotification("SHERIFF: 'WATCH YOUR AIM, ROOKIE!' (FIRST WARNING - NO FINE)", Color.yellow);
            SaloonVolumeJuice.Instance?.PulseDamage(0.5f);
        }

        StopAllActiveBehaviorCoroutines();
        ReleaseAssignedSeat();
        SetSortingOrder(4);
        if (orderBubble != null) orderBubble.HideOrder();

        StartKnockback(hitDirection, 0.65f, 0.20f);

        state = CustomerState.DashingToExit;
        PromoteNextGroupLeaderIfNeeded();
        int exitDir = (exitPosition.x > transform.position.x) ? 1 : -1;
        if (visuals != null)
        {
            visuals.SetFacing(exitDir);
            visuals.SetState(exitDir > 0 ? CustomerVisualState.WalkRight : CustomerVisualState.WalkLeft);
        }

        // Saloon panic: all other waiting patrons lose 25% patience and flinch
        for (int i = 0; i < ActiveNPCs.Count; i++)
        {
            var c = ActiveNPCs[i];
            if (c != this && c != null && c.State == CustomerState.WaitingForDrink)
            {
                c.ReducePatienceByPercentage(0.25f);
                if (c.visuals != null) c.visuals.PlayHitReaction(hitDirection * 0.3f, 0.6f);
            }
        }

        BartenderCounter.Instance?.TriggerBartenderApologize(3.0f);
    }

    private IEnumerator DefeatedRoutine(Vector2 hitDirection)
    {
        if (visuals != null)
        {
            visuals.StopHitReaction();
        }

        ReleaseAssignedSeat();
        SetSortingOrder(4);
        if (orderBubble != null) orderBubble.HideOrder();
        PromoteNextGroupLeaderIfNeeded();

        float dirX = Mathf.Sign(hitDirection.x != 0 ? hitDirection.x : 1f);
        float startX = transform.position.x;
        float startY = transform.position.y;
        float travelDist = 1.35f;
        float targetX = startX + dirX * travelDist;
        float targetGroundY = GetGroundedY(targetX, startY);

        float arcDuration = 0.36f;
        float elapsed = 0f;
        float arcHeight = 0.65f;
        float targetRot = -dirX * 85f;

        ServeJuiceManager.Instance?.SpawnDazedStars(transform, 1.2f);

        while (elapsed < arcDuration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / arcDuration);

            float curX = Mathf.Lerp(startX, targetX, t);
            float curY = Mathf.Lerp(startY, targetGroundY, t) + Mathf.Sin(t * Mathf.PI) * arcHeight;
            transform.position = new Vector3(curX, curY, transform.position.z);
            transform.rotation = Quaternion.Euler(0, 0, Mathf.Lerp(0, targetRot, t));
            yield return null;
        }

        transform.position = new Vector3(targetX, targetGroundY, transform.position.z);
        transform.rotation = Quaternion.identity;

        if (visuals != null)
        {
            visuals.PlayDefeated((int)dirX);
        }

        ServeJuiceManager.Instance?.SpawnDustPuff(transform.position, 4, Vector2.up * 0.4f, 0.85f);
        if (CameraFollow2D.Instance != null)
        {
            CameraFollow2D.Instance.Shake(0.12f, 0.12f);
        }

        float impactDuration = 0.22f;
        float impactElapsed = 0f;

        while (impactElapsed < impactDuration)
        {
            impactElapsed += Time.deltaTime;
            float it = Mathf.Clamp01(impactElapsed / impactDuration);

            float bounceOsc = Mathf.Sin(it * Mathf.PI * 2.5f) * Mathf.Exp(-it * 5f);
            float sX = 1f + (0.32f * bounceOsc);
            float sY = 1f - (0.28f * bounceOsc);
            transform.localScale = new Vector3(sX, sY, 1f);

            float slideSpeed = (1f - it) * 0.45f * Time.deltaTime;
            transform.position += new Vector3(dirX * slideSpeed, 0f, 0f);

            yield return null;
        }
        transform.localScale = Vector3.one;

        yield return new WaitForSeconds(0.35f);

        SpriteRenderer sr = visuals != null ? visuals.GetComponentInChildren<SpriteRenderer>() : GetComponentInChildren<SpriteRenderer>();
        float fadeDuration = 0.75f;
        float fadeElapsed = 0f;
        Color initCol = visuals != null ? visuals.CurrentTint : (sr != null ? sr.color : Color.white);
        if (visuals != null) visuals.SetAngerAmount(0f);

        while (fadeElapsed < fadeDuration)
        {
            fadeElapsed += Time.deltaTime;
            float ft = Mathf.Clamp01(fadeElapsed / fadeDuration);
            if (visuals != null)
            {
                visuals.SetDissolveAmount(ft);
            }
            else if (sr != null)
            {
                sr.color = new Color(initCol.r, initCol.g, initCol.b, Mathf.Lerp(initCol.a, 0f, ft));
            }
            yield return null;
        }

        state = CustomerState.Despawned;
        Destroy(gameObject);
    }
}
