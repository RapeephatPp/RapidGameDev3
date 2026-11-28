using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

[DefaultExecutionOrder(-60)]
public class UpgradeManager : MonoBehaviour
{
    private static UpgradeManager _instance;
    public static UpgradeManager Instance
    {
        get
        {
            if (_instance == null)
            {
                _instance = UnityEngine.Object.FindAnyObjectByType<UpgradeManager>();
                if (_instance == null)
                {
                    GameObject go = new GameObject("UpgradeManager");
                    _instance = go.AddComponent<UpgradeManager>();
                }
            }
            return _instance;
        }
    }

    [Header("Card Database (Scriptable Objects)")]
    [Tooltip("List of all available Upgrade Card ScriptableObjects. Designers can add new cards here freely.")]
    [SerializeField] private List<UpgradeCardData> cardPool = new List<UpgradeCardData>();

    [Header("Active Daily Hazard Contract (Replaces Every Day)")]
    [SerializeField] private List<UpgradeCardType> ownedCardsList = new List<UpgradeCardType>();

    [Header("Train Tremors Audio")]
    [Tooltip("Whistle / horn sound played when train warning notification appears")]
    [SerializeField] private AudioClip trainWarningWhistleSfx;
    [Tooltip("Heavy rumbling / tracks sound played when the train rushes past")]
    [SerializeField] private AudioClip trainPassingRumbleSfx;
    [SerializeField] private AudioSource audioSource;

    [Header("Periodic Hazard Timers")]
    [SerializeField] private Vector2 leakyKegIntervalRange = new Vector2(2.0f, 2.8f);
    [SerializeField, Range(0f, 1f)] private float leakyKegDoubleSpawnChance = 0.60f;
    [SerializeField] private Vector2 trainTremorIntervalRange = new Vector2(14.0f, 18.0f);
    [SerializeField] private Vector2 buckshotRaidIntervalRange = new Vector2(20.0f, 24.0f);

    private readonly HashSet<UpgradeCardType> ownedUpgrades = new HashSet<UpgradeCardType>();
    private UpgradeCardData activeContract = null;
    private UpgradeCardType? lastContractType = null;
    private bool bubbleWrapShieldAvailable = false;

    // Periodic hazard timers
    private float leakyKegTimer = 2.0f;
    private float trainTremorTimer = 7.0f;
    private float buckshotRaidTimer = 12.0f;
    private Coroutine trainRoutine = null;

    public event Action<UpgradeCardType> OnUpgradePurchased;
    public event Action<UpgradeCardData> OnDailyContractChanged;

    public UpgradeCardData ActiveContract => activeContract;
    public UpgradeCardType? LastContractType => lastContractType;
    public List<UpgradeCardData> CardPool => cardPool;

    // --- Daily Hazard & Physics Multipliers (Reads directly from Active ScriptableObject Contract) ---
    public float TrayFrictionMultiplier => activeContract != null ? activeContract.trayFrictionMultiplier : (HasUpgrade(UpgradeCardType.SlipperyVarnish) ? 0.30f : 1.0f);
    public float CupSlideSpeedMultiplier => activeContract != null ? activeContract.cupSlideSpeedMultiplier : (
        HasUpgrade(UpgradeCardType.SlipperyVarnish) ? 1.95f :
        (HasUpgrade(UpgradeCardType.CrystalGlassware) ? 1.20f : 1.0f));
    public bool IsCrystalGlassware => activeContract != null ? activeContract.isCrystalGlassware : HasUpgrade(UpgradeCardType.CrystalGlassware);
    public float CupWeightTorqueMultiplier => activeContract != null ? activeContract.cupWeightTorqueMultiplier : (HasUpgrade(UpgradeCardType.HeavyPour) ? 2.20f : 1.0f);
    public int ExtraDrinkFlatBonus => activeContract != null ? activeContract.extraDrinkFlatBonus : (
        (HasUpgrade(UpgradeCardType.CrystalGlassware) ? 3 : 0) +
        (HasUpgrade(UpgradeCardType.HeavyPour) ? 3 : 0) +
        (HasUpgrade(UpgradeCardType.ThirstyRush) ? 3 : 0) +
        (HasUpgrade(UpgradeCardType.LeakyKegs) ? 4 : 0) +
        (HasUpgrade(UpgradeCardType.StickyBoots) ? 3 : 0));

    public float OutlawSpawnMultiplier => activeContract != null ? activeContract.outlawSpawnMultiplier : (
        HasUpgrade(UpgradeCardType.OutlawRaid) ? 3.0f :
        (HasUpgrade(UpgradeCardType.HighProofRecoil) ? 1.6f : 1.0f));
    public int OutlawBountyMultiplier => activeContract != null ? activeContract.outlawBountyMultiplier : (HasUpgrade(UpgradeCardType.OutlawRaid) ? 2 : 1);
    public float CustomerPatienceMultiplier => (activeContract != null ? activeContract.customerPatienceMultiplier : (
        HasUpgrade(UpgradeCardType.ThirstyRush) ? 0.65f :
        (HasUpgrade(UpgradeCardType.HotheadRiot) ? 0.70f :
        (HasUpgrade(UpgradeCardType.SmokySaloon) ? 0.75f : 1.0f)))) * (MerchantShopManager.Instance != null ? MerchantShopManager.Instance.CustomerPatienceMultiplier : 1.0f);

    // --- Shared & Card-Specific Multipliers ---
    public float WobbleRateMultiplier => (activeContract != null ? activeContract.wobbleRateMultiplier : (
        HasUpgrade(UpgradeCardType.HeavyPour) ? 1.70f :
        (HasUpgrade(UpgradeCardType.CursedGoblets) ? 1.30f :
        (HasUpgrade(UpgradeCardType.PartyNight) ? 1.25f : 1.0f)))) * (MerchantShopManager.Instance != null ? MerchantShopManager.Instance.TrayWobbleMultiplier : 1.0f);
    public int BonusTraySlots => 0;
    public float MoveSpeedMultiplier => ((activeContract != null && activeContract.hasExtendedModifiers) ? activeContract.moveSpeedMultiplier : (HasUpgrade(UpgradeCardType.StickyBoots) ? 0.75f : 1.0f)) * (MerchantShopManager.Instance != null ? MerchantShopManager.Instance.BootSpeedMultiplier : 1.0f);
    public float JumpForceMultiplier => (activeContract != null && activeContract.hasExtendedModifiers) ? activeContract.jumpForceMultiplier : (HasUpgrade(UpgradeCardType.StickyBoots) ? 0.82f : 1.0f);
    public float GunKnockbackMultiplier => (activeContract != null && activeContract.hasExtendedModifiers) ? activeContract.gunKnockbackMultiplier : (HasUpgrade(UpgradeCardType.HighProofRecoil) ? 3.2f : 1.0f);

    public int ExtraPyramidBonus => (activeContract != null && activeContract.hasExtendedModifiers) ? activeContract.extraPyramidBonus : (HasUpgrade(UpgradeCardType.PartyNight) ? 20 : 0);
    public int ExtraOddCupBonus => (activeContract != null && activeContract.hasExtendedModifiers) ? activeContract.extraOddCupBonus : (HasUpgrade(UpgradeCardType.CursedGoblets) ? 10 : 0);
    public int ExtraSmokerBounty => (activeContract != null && activeContract.hasExtendedModifiers) ? activeContract.extraSmokerBounty : (HasUpgrade(UpgradeCardType.SmokySaloon) ? 20 : 0);
    public int ExtraThiefBounty => (activeContract != null && activeContract.hasExtendedModifiers) ? activeContract.extraThiefBounty : (HasUpgrade(UpgradeCardType.DineAndDashSpree) ? 25 : 0);

    public float TipMultiplier => (activeContract != null ? activeContract.tipMultiplier : (
        HasUpgrade(UpgradeCardType.HotheadRiot) || HasUpgrade(UpgradeCardType.TrainTremors) ? 1.45f :
        (HasUpgrade(UpgradeCardType.SlipperyVarnish) || HasUpgrade(UpgradeCardType.HighProofRecoil) ? 1.35f :
        (HasUpgrade(UpgradeCardType.ThirstyRush) ? 1.20f : 1.0f)))) * (MerchantShopManager.Instance != null ? MerchantShopManager.Instance.DecorTipMultiplier : 1.0f);
    public float BartenderPrepMultiplier => MerchantShopManager.Instance != null ? MerchantShopManager.Instance.BartenderPrepMultiplier : 1.0f;
    public float RecoilPenaltyMultiplier => activeContract != null ? activeContract.recoilPenaltyMultiplier : (HasUpgrade(UpgradeCardType.HighProofRecoil) ? 2.8f : 1.0f);
    public float EnemySlowDurationMultiplier => 1.0f;

    private void Awake()
    {
        if (_instance == null)
        {
            _instance = this;
        }
        else if (_instance != this)
        {
            Destroy(gameObject);
            return;
        }

        foreach (var card in ownedCardsList)
        {
            ownedUpgrades.Add(card);
        }

        EnsureFullCardPoolLoaded();

        if (audioSource == null)
        {
            audioSource = GetComponent<AudioSource>();
            if (audioSource == null)
            {
                audioSource = gameObject.AddComponent<AudioSource>();
                audioSource.playOnAwake = false;
            }
        }

        DayManager.OnDayStarted += HandleDayStarted;
    }

    private void EnsureFullCardPoolLoaded()
    {
        if (cardPool == null) cardPool = new List<UpgradeCardData>();
        cardPool.RemoveAll(c => c == null);

        var loadedRes = Resources.LoadAll<UpgradeCardData>("Cards");
        if (loadedRes != null)
        {
            foreach (var resCard in loadedRes)
            {
                if (resCard != null && !cardPool.Exists(c => c != null && c.cardType == resCard.cardType))
                {
                    cardPool.Add(resCard);
                }
            }
        }

        // Preserve serialized ScriptableObject values edited in the Inspector.
        // Only fall back to the runtime master pool if no cards are assigned at all.
        if (cardPool.Count == 0)
        {
            Debug.LogWarning("[UpgradeManager] 'cardPool' is empty in Inspector; using runtime fallback master pool.", this);
            List<UpgradeCardData> masterPool = UpgradeCardData.GetMasterCardPool();
            foreach (var masterCard in masterPool)
            {
                if (masterCard != null && !cardPool.Exists(c => c != null && c.cardType == masterCard.cardType))
                {
                    cardPool.Add(masterCard);
                }
            }
        }
    }

    private void OnDestroy()
    {
        if (_instance == this)
        {
            _instance = null;
            if (trainRoutine != null)
            {
                StopCoroutine(trainRoutine);
                trainRoutine = null;
            }
            ownedUpgrades.Clear();
            ownedCardsList.Clear();
            activeContract = null;
            lastContractType = null;
            bubbleWrapShieldAvailable = false;
        }
        DayManager.OnDayStarted -= HandleDayStarted;
    }

    private void Update()
    {
        if (DayManager.Instance == null || DayManager.Instance.CurrentPhase != DayPhase.ActiveShift)
        {
            return;
        }

        // 1. Leaky Kegs: frequently spawn multiple slippery beer puddles across saloon walkways
        if (HasUpgrade(UpgradeCardType.LeakyKegs))
        {
            leakyKegTimer -= Time.deltaTime;
            if (leakyKegTimer <= 0f)
            {
                leakyKegTimer = UnityEngine.Random.Range(leakyKegIntervalRange.x, leakyKegIntervalRange.y);
                SpawnLeakyKegPuddle();
                if (UnityEngine.Random.value < leakyKegDoubleSpawnChance)
                {
                    SpawnLeakyKegPuddle();
                }
            }
        }

        // 2. Train Tremors: multi-phase passing train event (Warning 1s -> Passing 2s -> Departure 0.5s)
        if (HasUpgrade(UpgradeCardType.TrainTremors))
        {
            trainTremorTimer -= Time.deltaTime;
            if (trainTremorTimer <= 0f && trainRoutine == null)
            {
                trainTremorTimer = UnityEngine.Random.Range(trainTremorIntervalRange.x, trainTremorIntervalRange.y);
                trainRoutine = StartCoroutine(TrainPassingRoutine());
            }
        }

        // 3. HighProofRecoil: Raiding Waves every ~20s spawning 2 Dine & Dash thieves together
        if (HasUpgrade(UpgradeCardType.HighProofRecoil))
        {
            buckshotRaidTimer -= Time.deltaTime;
            if (buckshotRaidTimer <= 0f)
            {
                buckshotRaidTimer = UnityEngine.Random.Range(buckshotRaidIntervalRange.x, buckshotRaidIntervalRange.y);
                TriggerBuckshotThiefRaid();
            }
        }
    }

    private void SpawnLeakyKegPuddle()
    {
        if (ServeJuiceManager.Instance == null) return;

        Vector3 spawnOrigin = Vector3.zero;
        bool pickCounter = UnityEngine.Random.value < 0.45f;

        if (pickCounter && BartenderCounter.Instance != null)
        {
            float rndX = BartenderCounter.Instance.transform.position.x + UnityEngine.Random.Range(-2.2f, 2.2f);
            float spawnY = (PlayerTray.Instance != null) ? PlayerTray.Instance.transform.position.y + 0.6f : -2.2f;
            spawnOrigin = new Vector3(rndX, spawnY, 0f);
        }
        else
        {
            var tables = CustomerTable.AllTables;
            if (tables != null && tables.Count > 0)
            {
                CustomerTable rndTable = tables[UnityEngine.Random.Range(0, tables.Count)];
                if (rndTable != null)
                {
                    spawnOrigin = rndTable.transform.position + new Vector3(UnityEngine.Random.Range(-2.0f, 2.0f), 0.6f, 0f);
                }
            }
        }

        if (spawnOrigin == Vector3.zero && PlayerTray.Instance != null)
        {
            spawnOrigin = PlayerTray.Instance.transform.position + new Vector3(UnityEngine.Random.Range(-3.0f, 3.0f), 0.6f, 0f);
        }

        Color aleColor = new Color(0.92f, 0.65f, 0.18f, 0.9f);
        ServeJuiceManager.Instance.SpawnFloorStain(spawnOrigin, aleColor, isSlipperyHazard: true);
    }

    private void PlaySound(AudioClip clip, float volume = 1f)
    {
        if (clip == null) return;
        if (audioSource != null)
        {
            audioSource.PlayOneShot(clip, volume);
        }
        else
        {
            Vector3 pos = Camera.main != null ? Camera.main.transform.position : transform.position;
            AudioSource.PlayClipAtPoint(clip, pos, volume);
        }
    }

    private IEnumerator TrainPassingRoutine()
    {
        // Phase 1: Warning Whistle (เล่นเสียงแตรเตือนล่วงหน้าโดยยังไม่สั่น)
        SaloonHUD.ShowNotification("🚂 INCOMING TRAIN! BRACE YOUR TRAY!", new Color(1f, 0.78f, 0.25f));
        PlaySound(trainWarningWhistleSfx, 0.85f);

        if (PlayerTray.Instance != null && PlayerTray.Instance.HasDrinks)
        {
            ServeJuiceManager.Instance?.SpawnSweatDrop(PlayerTray.Instance.transform.position + Vector3.up * 1.35f, 1f);
        }

        // รอให้เสียงแตรเตือนจบ (หรือใช้เวลาคงที่ 1.0 วินาทีหากไม่มีไฟล์เสียง)
        float warningDuration = trainWarningWhistleSfx != null ? trainWarningWhistleSfx.length : 1.0f;
        yield return new WaitForSeconds(warningDuration);

        // Phase 2: Train Passing & Rumble (เริ่มสั่นหน้าจอเมื่อเสียงรถไฟดังขึ้น)
        PlaySound(trainPassingRumbleSfx, 1.0f);
        if (CameraFollow2D.Instance != null)
        {
            CameraFollow2D.Instance.Shake(2.0f, 0.32f);
        }

        float passingTimer = 0f;
        while (passingTimer < 2.0f)
        {
            passingTimer += 0.33f;
            if (PlayerTray.Instance != null)
            {
                PlayerTray.Instance.AddWobble(11.5f);
                if (PlayerTray.Instance.HasDrinks)
                {
                    ServeJuiceManager.Instance?.SpawnSweatDrop(PlayerTray.Instance.transform.position + Vector3.up * 1.35f, UnityEngine.Random.value > 0.5f ? 1 : -1);
                    if (passingTimer <= 0.34f || UnityEngine.Random.value < 0.6f)
                    {
                        AudioManager.Play(SoundId.GlassWobble);
                    }
                }
            }
            yield return new WaitForSeconds(0.33f);
        }

        // Phase 3: Departure & Smooth Decay (0.5s)
        if (CameraFollow2D.Instance != null)
        {
            CameraFollow2D.Instance.Shake(0.5f, 0.06f);
        }

        yield return new WaitForSeconds(0.5f);
        trainRoutine = null;
    }

    private void TriggerBuckshotThiefRaid()
    {
        if (CustomerSpawner.Instance == null) return;

        SaloonHUD.ShowNotification("🚨 OUTLAW RAID! 2 THIEVES ENTERING!", new Color(1f, 0.35f, 0.35f));

        // Spawn 2 Dine & Dash thieves entering via saloon doors
        CustomerSpawner.Instance.SpawnSpecificArchetypeAtDoor(CustomerArchetype.DineAndDash, 0);
        CustomerSpawner.Instance.SpawnSpecificArchetypeAtDoor(CustomerArchetype.DineAndDash, 1);
    }

    private void HandleDayStarted(int day)
    {
        leakyKegTimer = 2.0f;
        trainTremorTimer = 7.0f;
        buckshotRaidTimer = 12.0f;
        if (trainRoutine != null)
        {
            StopCoroutine(trainRoutine);
            trainRoutine = null;
        }
    }

    public bool HasUpgrade(UpgradeCardType type)
    {
        return ownedUpgrades.Contains(type);
    }

    /// <summary>
    /// Replaces the previous day's contract with the newly drawn Daily Hazard Contract.
    /// </summary>
    public void SetDailyContract(UpgradeCardData card)
    {
        ownedUpgrades.Clear();
        ownedCardsList.Clear();
        activeContract = card;

        if (card != null)
        {
            lastContractType = card.cardType;
            ownedUpgrades.Add(card.cardType);
            ownedCardsList.Add(card.cardType);
            OnUpgradePurchased?.Invoke(card.cardType);

            if (card.cardType == UpgradeCardType.PartyNight && CustomerTable.AllTables != null)
            {
                for (int i = 0; i < CustomerTable.AllTables.Count; i++)
                {
                    var t = CustomerTable.AllTables[i];
                    if (t != null && !t.IsStandingSpot)
                    {
                        t.RandomizeChairs();
                    }
                }
            }
        }

        OnDailyContractChanged?.Invoke(activeContract);
    }

    /// <summary>
    /// Clears any active daily hazard contract so the player plays a standard, safe shift.
    /// </summary>
    public void ClearDailyContract()
    {
        if (trainRoutine != null)
        {
            StopCoroutine(trainRoutine);
            trainRoutine = null;
        }
        activeContract = null;
        ownedUpgrades.Clear();
        ownedCardsList.Clear();
        OnDailyContractChanged?.Invoke(null);
    }

    private static bool IsTroublemakerOrGunContract(UpgradeCardType type)
    {
        return type == UpgradeCardType.HotheadRiot
            || type == UpgradeCardType.DineAndDashSpree
            || type == UpgradeCardType.OutlawRaid
            || type == UpgradeCardType.HighProofRecoil;
    }

    /// <summary>
    /// Draws a random candidate contract without activating it, allowing the player to buy, reroll, or skip.
    /// </summary>
    public UpgradeCardData DrawCandidateContract()
    {
        if (cardPool == null || cardPool.Count < 14)
        {
            EnsureFullCardPoolLoaded();
        }

        List<UpgradeCardData> pool = (cardPool != null && cardPool.Count > 0)
            ? cardPool
            : UpgradeCardData.GetMasterCardPool();
        if (pool == null || pool.Count == 0) return null;

        bool traySupportsPyramid = (PlayerTray.Instance != null && PlayerTray.Instance.MaxSlots >= 3);
        int currentDay = DayManager.Instance != null ? DayManager.Instance.CurrentDay : 1;
        bool allowTroublemakerCards = currentDay >= 3;
        bool gunUnlocked = MerchantShopManager.Instance == null || MerchantShopManager.Instance.IsGunUnlocked;

        List<UpgradeCardData> validPool = new List<UpgradeCardData>();
        List<UpgradeCardData> candidates = new List<UpgradeCardData>();
        foreach (var c in pool)
        {
            if (c == null) continue;
            if (c.cardType == UpgradeCardType.PartyNight && !traySupportsPyramid) continue;
            if (!allowTroublemakerCards && IsTroublemakerOrGunContract(c.cardType)) continue;
            if (!gunUnlocked && c.cardType == UpgradeCardType.HighProofRecoil) continue;

            validPool.Add(c);
            if (!lastContractType.HasValue || c.cardType != lastContractType.Value)
            {
                candidates.Add(c);
            }
        }

        if (candidates.Count > 0) return candidates[UnityEngine.Random.Range(0, candidates.Count)];
        if (validPool.Count > 0) return validPool[UnityEngine.Random.Range(0, validPool.Count)];
        return pool[UnityEngine.Random.Range(0, pool.Count)];
    }

    /// <summary>
    /// Rolls a random daily contract, avoiding repeating yesterday's contract if possible.
    /// </summary>
    public UpgradeCardData RollNewDailyContract()
    {
        UpgradeCardData chosen = DrawCandidateContract();
        if (chosen != null)
        {
            SetDailyContract(chosen);
        }
        return chosen;
    }

    public bool PurchaseUpgrade(UpgradeCardData card)
    {
        if (card == null) return false;
        SetDailyContract(card);
        return true;
    }

    /// <summary>
    /// Debug/Cheat: Instantly equips a specific card by type from the card pool.
    /// </summary>
    public bool EquipCardByType(UpgradeCardType type)
    {
        UpgradeCardData card = GetCardByType(type);
        if (card != null)
        {
            SetDailyContract(card);
            return true;
        }
        return false;
    }

    public UpgradeCardData GetCardByType(UpgradeCardType type)
    {
        if (cardPool == null || cardPool.Count < 14)
        {
            EnsureFullCardPoolLoaded();
        }

        if (cardPool != null)
        {
            UpgradeCardData found = cardPool.Find(c => c != null && c.cardType == type);
            if (found != null) return found;
        }

        var master = UpgradeCardData.GetMasterCardPool();
        return master != null ? master.Find(c => c != null && c.cardType == type) : null;
    }

    public bool TryUseBubbleWrapShield()
    {
        if (bubbleWrapShieldAvailable)
        {
            bubbleWrapShieldAvailable = false;
            return true;
        }
        return false;
    }

    public void ApplyCurrentUpgradesToScene()
    {
    }

    public void ResetAllUpgrades()
    {
        if (trainRoutine != null)
        {
            StopCoroutine(trainRoutine);
            trainRoutine = null;
        }
        ownedUpgrades.Clear();
        ownedCardsList.Clear();
        activeContract = null;
        lastContractType = null;
        bubbleWrapShieldAvailable = false;
        OnDailyContractChanged?.Invoke(null);
    }

#if UNITY_EDITOR
    [ContextMenu("Populate Cards From Project")]
    public void PopulateCardsFromProject()
    {
        string[] guids = UnityEditor.AssetDatabase.FindAssets("t:UpgradeCardData");
        cardPool.Clear();
        foreach (var guid in guids)
        {
            string path = UnityEditor.AssetDatabase.GUIDToAssetPath(guid);
            var card = UnityEditor.AssetDatabase.LoadAssetAtPath<UpgradeCardData>(path);
            if (card != null && !cardPool.Contains(card))
            {
                cardPool.Add(card);
            }
        }
        UnityEditor.EditorUtility.SetDirty(this);
        Debug.Log($"[UpgradeManager] Successfully populated {cardPool.Count} cards from project!");
    }
#endif
}
