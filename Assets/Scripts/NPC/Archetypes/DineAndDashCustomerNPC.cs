using System.Collections;
using UnityEngine;

/// <summary>
/// Dine &amp; Dash thief: looks like a regular patron while ordering, pays $0 on serve,
/// then sprints toward the exit unless stopped by a thrown mug or gunshot.
/// </summary>
public class DineAndDashCustomerNPC : CustomerNPC
{
    private GameObject thiefOverheadBadge;
    private TextMesh thiefBadgeTextMesh;
    private TextMesh thiefBadgeShadowMesh;
    private Coroutine thiefSprintRoutine;

    public override CustomerArchetype Archetype => CustomerArchetype.DineAndDash;

    protected override float GetSmokingChance(bool isSmokySaloon) => 0f;

    protected override bool PaysImmediatelyOnServe => false;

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

        bool wasStanding = IsStandingPatron();
        ReleaseAssignedSeat();
        SetSortingOrder(4);

        if (!wasStanding && visuals != null)
        {
            visuals.SetState(CustomerVisualState.Sit);
            yield return new WaitForSeconds(standUpDuration * 0.5f);
        }

        float groundedY = GetGroundedY(transform.position.x, transform.position.y);
        transform.position = new Vector3(transform.position.x, groundedY, transform.position.z);

        state = CustomerState.DashingToExit;
        SaloonHUD.ShowNotification("DINE & DASH! SHOOT HIM TO STOP HIM!", Color.yellow);
        PlayerGuideDialogue.Trigger("DineAndDashThief", "Thief! [Q] to throw mug or [R-Click] to aim!");
        ShowThiefOverheadIndicator();
        if (thiefSprintRoutine != null) StopCoroutine(thiefSprintRoutine);
        thiefSprintRoutine = StartCoroutine(ThiefSprintEffectsRoutine());
    }

    protected override float GetDashSpeedMultiplier()
    {
        float spreeMult = (UpgradeManager.Instance != null && UpgradeManager.Instance.HasUpgrade(UpgradeCardType.DineAndDashSpree)) ? 1.35f : 1f;
        return dashSpeedMultiplier * spreeMult;
    }

    protected override void OnReachedExitWhileDashing()
    {
        SaloonHUD.ShowNotification($"DINE & DASH ESCAPED! -${pendingDrinkPrice} LOST!", Color.red);
        ServeJuiceManager.Instance?.SpawnFloatingText(
            transform.position + Vector3.up * 1.2f,
            $"-${pendingDrinkPrice} LOST!",
            new Color(0.95f, 0.25f, 0.2f),
            1.35f
        );
        SaloonVolumeJuice.Instance?.PulseDamage(0.6f);
    }

    protected override bool TryHandleCustomCupHit(CupData cup, Vector2 knockDir, int bountyMult, int extraThiefBounty, int extraSmokerBounty)
    {
        int bounty = pendingDrinkPrice + (20 * bountyMult) + extraThiefBounty;
        string label = pendingDrinkPrice > 0
            ? $"THIEF STOPPED BY FLYING MUG! +${bounty} (TAB RECOVERED + BOUNTY)!"
            : $"THIEF STOPPED BY FLYING MUG! +${bounty} BOUNTY!";
        DefeatWithBounty(bounty, "THIEF APPREHENDED", label, knockDir);
        return true;
    }

    protected override bool TryHandleCustomShot(Vector2 hitDirection, Vector3 hitPoint, int bountyMult, int extraThiefBounty, int extraSmokerBounty)
    {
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
        HideThiefOverheadIndicator();
    }

    protected override void OnCleanupBeforeDestroy()
    {
        HideThiefOverheadIndicator();
    }

    private void ShowThiefOverheadIndicator()
    {
        if (thiefOverheadBadge != null) return;

        thiefOverheadBadge = new GameObject("ThiefOverheadBadge");
        thiefOverheadBadge.transform.SetParent(transform, false);
        thiefOverheadBadge.transform.localPosition = new Vector3(0f, 1.85f, 0f);

        GameObject shadowObj = new GameObject("Shadow");
        shadowObj.transform.SetParent(thiefOverheadBadge.transform, false);
        shadowObj.transform.localPosition = new Vector3(0.035f, -0.035f, 0f);
        thiefBadgeShadowMesh = shadowObj.AddComponent<TextMesh>();
        thiefBadgeShadowMesh.text = $"💰 ${pendingDrinkPrice}";
        thiefBadgeShadowMesh.fontSize = 24;
        thiefBadgeShadowMesh.characterSize = 0.065f;
        thiefBadgeShadowMesh.alignment = TextAlignment.Center;
        thiefBadgeShadowMesh.anchor = TextAnchor.MiddleCenter;
        thiefBadgeShadowMesh.color = new Color(0.05f, 0.05f, 0.08f, 0.95f);
        MeshRenderer shadowMr = shadowObj.GetComponent<MeshRenderer>();
        if (shadowMr != null) shadowMr.sortingOrder = 41;

        thiefBadgeTextMesh = thiefOverheadBadge.AddComponent<TextMesh>();
        thiefBadgeTextMesh.text = $"💰 ${pendingDrinkPrice}";
        thiefBadgeTextMesh.fontSize = 24;
        thiefBadgeTextMesh.characterSize = 0.065f;
        thiefBadgeTextMesh.alignment = TextAlignment.Center;
        thiefBadgeTextMesh.anchor = TextAnchor.MiddleCenter;
        thiefBadgeTextMesh.color = new Color(1f, 0.88f, 0.25f);
        MeshRenderer mainMr = thiefOverheadBadge.GetComponent<MeshRenderer>();
        if (mainMr != null) mainMr.sortingOrder = 42;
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
            thiefBadgeShadowMesh = null;
        }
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
