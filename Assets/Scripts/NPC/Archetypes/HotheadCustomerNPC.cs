using UnityEngine;

/// <summary>
/// Hothead customer: shorter patience, flashes red when about to lose temper,
/// can spawn smoking under No Smoking rules, and slams tables when patience expires.
/// </summary>
public class HotheadCustomerNPC : CustomerNPC
{
    [Header("Hothead Settings")]
    [Tooltip("Chance that a spawned Hothead NPC is smoking a cigarette (Shootable under the Saloon's No Smoking rule!)")]
    [Range(0f, 1f)]
    [SerializeField] private float hotheadSmokingChance = 0.55f;

    private float troubleAlertUntil = -1f;

    public override CustomerArchetype Archetype => CustomerArchetype.Hothead;

    public override bool IsActivelyCausingTrouble =>
        state != CustomerState.Defeated
        && state != CustomerState.Despawned
        && (base.IsActivelyCausingTrouble || Time.time < troubleAlertUntil);

    protected override Color GetArchetypeTint() => new Color(1f, 0.94f, 0.90f, 1f);

    protected override void ApplyArchetypeDefaults()
    {
        patienceDuration = 12f;
    }

    protected override float GetSmokingChance(bool isSmokySaloon)
    {
        return isSmokySaloon ? Mathf.Max(hotheadSmokingChance, 0.75f) : hotheadSmokingChance;
    }

    protected override void OnPatienceTick(float patienceRatio)
    {
        if (patienceTimer < 5f && visuals != null && !visuals.IsHitReacting)
        {
            float t = Mathf.PingPong(Time.time * 6f, 1f);
            Color angryColor = Color.Lerp(visuals.BaseColor, new Color(1f, 0.35f, 0.35f), t);
            visuals.SetCurrentColor(angryColor);
        }
    }

    protected override void OnPatienceExpiredReaction()
    {
        troubleAlertUntil = Time.time + 4.5f;
        SaloonHUD.ShowNotification(" TABLE SLAM! PATRONS AGITATED! ", Color.red);

        // Hothead angrily splashes a drink hazard onto the floor (100% Slippery Hazard!)
        int faceDir = (assignedTable != null && assignedTable.SeatedFacingDirection != 0) ? assignedTable.SeatedFacingDirection : 1;
        Vector3 spillPos = transform.position + new Vector3(faceDir * 0.75f, 0.4f, 0f);
        Color drinkColor = (currentOrder != null) ? currentOrderLiquidColor : new Color(0.85f, 0.55f, 0.2f, 0.9f);
        ServeJuiceManager.Instance?.SpawnFloorStain(spillPos, drinkColor, isSlipperyHazard: true);

        // Spook nearby customers within 4.5m
        for (int i = 0; i < ActiveNPCs.Count; i++)
        {
            var other = ActiveNPCs[i];
            if (other != this && other != null && other.State == CustomerState.WaitingForDrink)
            {
                float dist = Vector2.Distance(transform.position, other.transform.position);
                if (dist <= 4.5f)
                {
                    other.ReducePatienceByPercentage(0.35f);
                }
            }
        }

        BartenderCounter.Instance?.TriggerBartenderSurprise(2.0f);
    }
}
