using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

/// <summary>
/// Saloon Opening Bell (StartBell) placed on the bartender counter.
/// In the Preparation Phase, the saloon doors remain closed and customers do not spawn
/// until the player rings this bell by pressing [E] or shooting it with their gun.
/// 
/// Physical hit collider (BellHitBox) and player proximity trigger (InteractZone)
/// are completely decoupled so bullets do not collide with the player interaction area.
/// </summary>
[RequireComponent(typeof(SpriteRenderer))]
public class StartBellInteractable : MonoBehaviour
{
    private static StartBellInteractable _instance;
    public static StartBellInteractable Instance => _instance;

    public static event Action OnBellRungEvent;

    [Header("Sprites")]
    [Tooltip("Normal unpressed bell sprite (PROP_11)")]
    [SerializeField] private Sprite normalBellSprite;
    [Tooltip("Pressed bell sprite with button down (PROP_12)")]
    [SerializeField] private Sprite pressedBellSprite;

    [Header("Audio")]
    [Tooltip("Bell chime audio clip (defaults to Assets/Sounds/sfx/bell.mp3)")]
    [SerializeField] private AudioClip bellSoundClip;
    [SerializeField, Range(0f, 1f)] private float soundVolume = 0.95f;

    [Header("Separate Collider Settings")]
    [Tooltip("Tightly fit collider size for gun bullets hitting the bell")]
    [SerializeField] private Vector2 bellHitBoxSize = new Vector2(0.42f, 0.32f);
    [Tooltip("Offset for bell hit collider")]
    [SerializeField] private Vector2 bellHitBoxOffset = new Vector2(0f, 0.06f);

    [Tooltip("Player proximity trigger size for pressing [E]")]
    [SerializeField] private Vector2 interactZoneSize = new Vector2(2.6f, 2.6f);
    [Tooltip("Player proximity trigger offset")]
    [SerializeField] private Vector2 interactZoneOffset = new Vector2(0f, -0.55f);
    [Tooltip("Fallback distance check to detect player nearby")]
    [SerializeField] private float interactionRadius = 2.2f;

    [Header("Visual Juice Colors")]
    [SerializeField] private Color promptGoldColor = new Color(1.0f, 0.88f, 0.35f, 1f);
    [SerializeField] private Color promptSubColor = new Color(0.92f, 0.90f, 0.82f, 1f);
    [SerializeField] private Color shadowColor = new Color(0.08f, 0.05f, 0.03f, 0.92f);

    [Header("Squish Animation")]
    [SerializeField] private float squishDuration = 0.20f;
    [SerializeField] private Vector3 squishScale = new Vector3(1.28f, 0.72f, 1f);

    [Header("Floating Text References (Assignable in Inspector)")]
    [Tooltip("Root GameObject of the floating 3D text (e.g. FloatingText)")]
    [SerializeField] private GameObject floatingTextRoot;
    [Tooltip("Optional interact key icon SpriteRenderer (e.g. child 'E' using Emoji sprite)")]
    [SerializeField] private SpriteRenderer promptIconRenderer;
    [Tooltip("Optional 1px pixel outline SpriteRenderers (children of promptIconRenderer)")]
    [SerializeField] private SpriteRenderer[] promptIconOutlineRenderers;
    [Tooltip("Main prompt TMP text (e.g. MainText)")]
    [SerializeField] private TMP_Text mainTextMesh;
    [Tooltip("Main prompt shadow TMP text (optional)")]
    [SerializeField] private TMP_Text mainShadowMesh;
    [Tooltip("Sub prompt TMP text (e.g. SubText)")]
    [SerializeField] private TMP_Text subTextMesh;
    [Tooltip("Sub prompt shadow TMP text (optional)")]
    [SerializeField] private TMP_Text subShadowMesh;

    [Header("Floating Text Content")]
    [SerializeField] private string mainTextString = "RING BELL";
    [SerializeField] private string subTextString = "Open Saloon Doors";

    [Header("Colliders (Optional Inspector Overrides)")]
    [Tooltip("Optional direct reference to the bullet hit collider")]
    [SerializeField] private BoxCollider2D bellHitCollider;
    [Tooltip("Optional direct reference to the player interaction zone collider")]
    [SerializeField] private BoxCollider2D interactZoneCollider;

    private SpriteRenderer spriteRenderer;
    private AudioSource audioSource;

    private GameObject bellHitBoxGo;
    private GameObject interactZoneGo;

    private Vector3 baseLocalScale = Vector3.one;
    private Vector3 floatingTextBaseLocalPos = Vector3.zero;

    private Color promptIconBaseColor = Color.white;
    private Color[] promptIconOutlineBaseColors;
    private Color mainTextBaseColor = new Color(1.0f, 0.88f, 0.35f, 1f);
    private Color mainShadowBaseColor = new Color(0.08f, 0.05f, 0.03f, 0.92f);
    private Color subTextBaseColor = new Color(0.92f, 0.90f, 0.82f, 1f);
    private Color subShadowBaseColor = new Color(0.08f, 0.05f, 0.03f, 0.92f);
    private bool baseColorsCaptured = false;

    private bool hasRungForShift = false;
    private bool isPlayerInTrigger = false;
    private float currentAlpha = 0f;
    private Coroutine activeSquishRoutine = null;
    private Transform cachedPlayerTransform = null;
    private bool lastDay2GearLockState = false;

    public bool HasRungForShift => hasRungForShift;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void AutoEnsureOnStart()
    {
        if (_instance == null)
        {
            StartBellInteractable found = UnityEngine.Object.FindAnyObjectByType<StartBellInteractable>(FindObjectsInactive.Include);
            if (found == null)
            {
                GameObject bellGo = GameObject.Find("StartBell");
                if (bellGo == null)
                {
                    GameObject[] allGos = Resources.FindObjectsOfTypeAll<GameObject>();
                    for (int i = 0; i < allGos.Length; i++)
                    {
                        if (allGos[i] != null && allGos[i].name == "StartBell" && allGos[i].scene.isLoaded)
                        {
                            bellGo = allGos[i];
                            break;
                        }
                    }
                }

                if (bellGo != null)
                {
                    bellGo.AddComponent<StartBellInteractable>();
                }
            }
        }
    }

    private void Awake()
    {
        if (_instance == null) _instance = this;

        baseLocalScale = transform.localScale;
        spriteRenderer = GetComponent<SpriteRenderer>();

        // Remove any old oversized collider from root to prevent erratic bullet hits
        BoxCollider2D rootCol = GetComponent<BoxCollider2D>();
        if (rootCol != null)
        {
            Destroy(rootCol);
        }

        EnsureSprites();
        EnsureAudioSource();
        EnsureDecoupledColliders();
        EnsureFloatingText();
    }

    private void EnsureSprites()
    {
        if (normalBellSprite != null && pressedBellSprite != null) return;

        Sprite[] allSprites = Resources.FindObjectsOfTypeAll<Sprite>();
        for (int i = 0; i < allSprites.Length; i++)
        {
            if (allSprites[i] == null) continue;
            if (normalBellSprite == null && allSprites[i].name == "PROP_11")
            {
                normalBellSprite = allSprites[i];
            }
            if (pressedBellSprite == null && allSprites[i].name == "PROP_12")
            {
                pressedBellSprite = allSprites[i];
            }
        }

        if (normalBellSprite != null && spriteRenderer.sprite == null)
        {
            spriteRenderer.sprite = normalBellSprite;
        }
        else if (normalBellSprite == null && spriteRenderer.sprite != null)
        {
            normalBellSprite = spriteRenderer.sprite;
        }
    }

    private void EnsureAudioSource()
    {
        audioSource = GetComponent<AudioSource>();
        if (audioSource == null)
        {
            audioSource = gameObject.AddComponent<AudioSource>();
        }
        audioSource.playOnAwake = false;
        audioSource.spatialBlend = 0f;

        if (bellSoundClip == null)
        {
            AudioClip[] allClips = Resources.FindObjectsOfTypeAll<AudioClip>();
            for (int i = 0; i < allClips.Length; i++)
            {
                if (allClips[i] != null && (allClips[i].name.Equals("bell", StringComparison.OrdinalIgnoreCase) ||
                                            allClips[i].name.Equals("DoorBell", StringComparison.OrdinalIgnoreCase)))
                {
                    bellSoundClip = allClips[i];
                    break;
                }
            }
        }
    }

    /// <summary>
    /// Creates dedicated BellHitBox (bullet target) and InteractZone (player trigger) children.
    /// </summary>
    private void EnsureDecoupledColliders()
    {
        // 1. Dedicated Bullet HitBox (Tight around bell sprite)
        if (bellHitCollider != null)
        {
            bellHitBoxGo = bellHitCollider.gameObject;
        }
        else
        {
            Transform hbTrans = transform.Find("BellHitBox");
            if (hbTrans == null)
            {
                bellHitBoxGo = new GameObject("BellHitBox");
                bellHitBoxGo.transform.SetParent(transform, false);
                bellHitBoxGo.transform.localPosition = Vector3.zero;
            }
            else
            {
                bellHitBoxGo = hbTrans.gameObject;
            }

            bellHitCollider = bellHitBoxGo.GetComponent<BoxCollider2D>();
            if (bellHitCollider == null)
            {
                bellHitCollider = bellHitBoxGo.AddComponent<BoxCollider2D>();
            }
            bellHitCollider.isTrigger = true;
            bellHitCollider.offset = bellHitBoxOffset;
            bellHitCollider.size = bellHitBoxSize;
        }

        BellShootTarget shootTarget = bellHitBoxGo.GetComponent<BellShootTarget>();
        if (shootTarget == null)
        {
            shootTarget = bellHitBoxGo.AddComponent<BellShootTarget>();
        }
        shootTarget.Initialize(this);

        // 2. Dedicated Player Proximity Interact Zone (No IShootable, bullets pass right through)
        if (interactZoneCollider != null)
        {
            interactZoneGo = interactZoneCollider.gameObject;
        }
        else
        {
            Transform izTrans = transform.Find("InteractZone");
            if (izTrans == null)
            {
                interactZoneGo = new GameObject("InteractZone");
                interactZoneGo.transform.SetParent(transform, false);
                interactZoneGo.transform.localPosition = Vector3.zero;
            }
            else
            {
                interactZoneGo = izTrans.gameObject;
            }

            interactZoneCollider = interactZoneGo.GetComponent<BoxCollider2D>();
            if (interactZoneCollider == null)
            {
                interactZoneCollider = interactZoneGo.AddComponent<BoxCollider2D>();
            }
            interactZoneCollider.isTrigger = true;
            interactZoneCollider.offset = interactZoneOffset;
            interactZoneCollider.size = interactZoneSize;
        }

        StartBellInteractZone zone = interactZoneGo.GetComponent<StartBellInteractZone>();
        if (zone == null)
        {
            zone = interactZoneGo.AddComponent<StartBellInteractZone>();
        }
        zone.Initialize(this);
    }

    [ContextMenu("Auto-Find References")]
    public void AutoFindReferences()
    {
        if (floatingTextRoot == null)
        {
            Transform existing = transform.Find("FloatingText");
            if (existing == null) existing = transform.Find("SideTextRoot");
            if (existing != null)
            {
                floatingTextRoot = existing.gameObject;
            }
        }

        if (floatingTextRoot != null)
        {
            floatingTextBaseLocalPos = floatingTextRoot.transform.localPosition;

            if (promptIconRenderer == null)
            {
                Transform iconTr = floatingTextRoot.transform.Find("E");
                if (iconTr != null) promptIconRenderer = iconTr.GetComponent<SpriteRenderer>();
            }
            if (promptIconRenderer != null && (promptIconOutlineRenderers == null || promptIconOutlineRenderers.Length == 0))
            {
                SpriteRenderer[] childRenderers = promptIconRenderer.GetComponentsInChildren<SpriteRenderer>(true);
                List<SpriteRenderer> outlines = new List<SpriteRenderer>();
                for (int i = 0; i < childRenderers.Length; i++)
                {
                    if (childRenderers[i] != null && childRenderers[i] != promptIconRenderer)
                    {
                        outlines.Add(childRenderers[i]);
                    }
                }
                promptIconOutlineRenderers = outlines.ToArray();
            }
            if (mainTextMesh == null)
            {
                Transform mt = floatingTextRoot.transform.Find("MainText");
                if (mt != null) mainTextMesh = mt.GetComponent<TMP_Text>();
            }
            if (mainShadowMesh == null)
            {
                Transform ms = floatingTextRoot.transform.Find("MainShadow");
                if (ms != null) mainShadowMesh = ms.GetComponent<TMP_Text>();
            }
            if (subTextMesh == null)
            {
                Transform st = floatingTextRoot.transform.Find("SubText");
                if (st != null) subTextMesh = st.GetComponent<TMP_Text>();
            }
            if (subShadowMesh == null)
            {
                Transform ss = floatingTextRoot.transform.Find("SubShadow");
                if (ss != null) subShadowMesh = ss.GetComponent<TMP_Text>();
            }

            if (!baseColorsCaptured)
            {
                if (promptIconRenderer != null && promptIconRenderer.color.a > 0.05f) promptIconBaseColor = promptIconRenderer.color;
                if (promptIconOutlineRenderers != null && promptIconOutlineRenderers.Length > 0)
                {
                    promptIconOutlineBaseColors = new Color[promptIconOutlineRenderers.Length];
                    for (int i = 0; i < promptIconOutlineRenderers.Length; i++)
                    {
                        SpriteRenderer outlineSr = promptIconOutlineRenderers[i];
                        promptIconOutlineBaseColors[i] = (outlineSr != null && outlineSr.color.a > 0.05f) ? outlineSr.color : Color.white;
                    }
                }
                if (mainTextMesh != null && mainTextMesh.color.a > 0.05f) mainTextBaseColor = mainTextMesh.color;
                if (mainShadowMesh != null && mainShadowMesh.color.a > 0.05f) mainShadowBaseColor = mainShadowMesh.color;
                if (subTextMesh != null && subTextMesh.color.a > 0.05f) subTextBaseColor = subTextMesh.color;
                if (subShadowMesh != null && subShadowMesh.color.a > 0.05f) subShadowBaseColor = subShadowMesh.color;
                baseColorsCaptured = true;
            }
        }

        SyncPromptIconOutlines();

        if (bellHitCollider == null)
        {
            Transform hb = transform.Find("BellHitBox");
            if (hb != null) bellHitCollider = hb.GetComponent<BoxCollider2D>();
        }

        if (interactZoneCollider == null)
        {
            Transform iz = transform.Find("InteractZone");
            if (iz != null) interactZoneCollider = iz.GetComponent<BoxCollider2D>();
        }
    }

    private void SyncPromptIconOutlines()
    {
        if (promptIconRenderer == null || promptIconOutlineRenderers == null) return;

        Sprite iconSprite = promptIconRenderer.sprite;
        bool flipX = promptIconRenderer.flipX;
        bool flipY = promptIconRenderer.flipY;
        int sortingLayerID = promptIconRenderer.sortingLayerID;
        int outlineOrder = promptIconRenderer.sortingOrder - 1;

        for (int i = 0; i < promptIconOutlineRenderers.Length; i++)
        {
            SpriteRenderer outlineSr = promptIconOutlineRenderers[i];
            if (outlineSr == null) continue;

            outlineSr.sprite = iconSprite;
            outlineSr.flipX = flipX;
            outlineSr.flipY = flipY;
            outlineSr.sortingLayerID = sortingLayerID;
            outlineSr.sortingOrder = outlineOrder;
        }
    }

    private void EnsureFloatingText()
    {
        AutoFindReferences();

        if (floatingTextRoot == null)
        {
            GameObject prefab = null;
#if UNITY_EDITOR
            prefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/FloatingText.prefab");
#endif
            if (prefab != null)
            {
                floatingTextRoot = Instantiate(prefab, transform);
                floatingTextRoot.name = "FloatingText";
                floatingTextRoot.transform.localPosition = new Vector3(0f, 0.85f, 0f);
            }
            else
            {
                floatingTextRoot = new GameObject("FloatingText");
                floatingTextRoot.transform.SetParent(transform, false);
                floatingTextRoot.transform.localPosition = new Vector3(0f, 0.85f, 0f);

                // Fallback TextMeshPro components
                GameObject mt = new GameObject("MainText");
                mt.transform.SetParent(floatingTextRoot.transform, false);
                mt.transform.localPosition = Vector3.zero;
                TextMeshPro mainTmp = mt.AddComponent<TextMeshPro>();
                mainTmp.fontSize = 3.85f;
                mainTmp.alignment = TextAlignmentOptions.Center;
                mainTmp.textWrappingMode = TextWrappingModes.NoWrap;
                MeshRenderer mainMr = mt.GetComponent<MeshRenderer>();
                if (mainMr != null) mainMr.sortingOrder = 45;
                mainTextMesh = mainTmp;

                GameObject st = new GameObject("SubText");
                st.transform.SetParent(floatingTextRoot.transform, false);
                st.transform.localPosition = new Vector3(0f, -0.45f, 0f);
                TextMeshPro subTmp = st.AddComponent<TextMeshPro>();
                subTmp.fontSize = 3.0f;
                subTmp.alignment = TextAlignmentOptions.Center;
                subTmp.textWrappingMode = TextWrappingModes.NoWrap;
                MeshRenderer subMr = st.GetComponent<MeshRenderer>();
                if (subMr != null) subMr.sortingOrder = 45;
                subTextMesh = subTmp;

                mainShadowMesh = null;
                subShadowMesh = null;
            }

            AutoFindReferences();
        }

        ApplyTextStrings();
        SetTextAlpha(0f);
    }

    [ContextMenu("Apply Text Strings To Meshes")]
    public void ApplyTextStrings()
    {
        string mainStr = !string.IsNullOrEmpty(mainTextString) ? mainTextString : "RING BELL";
        string subStr = !string.IsNullOrEmpty(subTextString) ? subTextString : "Open Saloon Doors";

        if (mainTextMesh != null) mainTextMesh.text = mainStr;
        if (mainShadowMesh != null) mainShadowMesh.text = mainStr;
        if (subTextMesh != null) subTextMesh.text = subStr;
        if (subShadowMesh != null) subShadowMesh.text = subStr;
    }

#if UNITY_EDITOR
    private void OnValidate()
    {
        EnsureSprites();
        AutoFindReferences();
        ApplyTextStrings();
    }
#endif

    public void ResetForNewDay()
    {
        hasRungForShift = false;
        lastDay2GearLockState = false;
        ApplyTextStrings();
        if (spriteRenderer != null && normalBellSprite != null)
        {
            spriteRenderer.sprite = normalBellSprite;
        }
        transform.localScale = baseLocalScale;
    }

    private void ApplyDay2LockPrompt(bool locked)
    {
        if (!locked)
        {
            ApplyTextStrings();
            return;
        }

        const string lockedMain = "BUY GEAR FIRST";
        const string lockedSub = "Revolver & Quick Toss";
        if (mainTextMesh != null) mainTextMesh.text = lockedMain;
        if (mainShadowMesh != null) mainShadowMesh.text = lockedMain;
        if (subTextMesh != null) subTextMesh.text = lockedSub;
        if (subShadowMesh != null) subShadowMesh.text = lockedSub;
    }

    public void SetPlayerInTrigger(bool inTrigger)
    {
        isPlayerInTrigger = inTrigger;
    }

    private void Update()
    {
        // 1. Proximity Check
        if (cachedPlayerTransform == null)
        {
            PlayerMovement pm = FindAnyObjectByType<PlayerMovement>();
            if (pm != null) cachedPlayerTransform = pm.transform;
            else
            {
                GameObject p = GameObject.FindWithTag("Player");
                if (p != null) cachedPlayerTransform = p.transform;
            }
        }

        bool isNearby = isPlayerInTrigger;
        if (!isNearby && cachedPlayerTransform != null)
        {
            float dist = Vector2.Distance(cachedPlayerTransform.position, transform.position);
            if (dist <= interactionRadius) isNearby = true;
        }

        bool isLockedByTutorial = BartenderTutorialManager.Instance != null && BartenderTutorialManager.Instance.IsTutorialRunning;
        bool blockedByDay2Gear = MerchantShopManager.Instance != null && MerchantShopManager.Instance.IsDay2MandatoryGearRequired;
        if (blockedByDay2Gear != lastDay2GearLockState)
        {
            lastDay2GearLockState = blockedByDay2Gear;
            ApplyDay2LockPrompt(blockedByDay2Gear);
        }

        // Show prompt only during Preparation (after tutorial finishes, before shift begins)
        bool shouldShowPrompt = !isLockedByTutorial && isNearby && !hasRungForShift && (DayManager.Instance == null || DayManager.Instance.CurrentPhase == DayPhase.Preparation);

        float targetAlpha = shouldShowPrompt ? 1f : 0f;
        currentAlpha = Mathf.Lerp(currentAlpha, targetAlpha, Time.deltaTime * 8.5f);
        if (Mathf.Abs(currentAlpha - targetAlpha) < 0.005f) currentAlpha = targetAlpha;
        SetTextAlpha(currentAlpha);

        // 2. Idle Bob & Vertical Glide on Prompt
        if (floatingTextRoot != null && currentAlpha > 0.005f)
        {
            float bob = Mathf.Sin(Time.time * 2.5f) * 0.04f;
            float glide = (currentAlpha - 1f) * 0.12f;
            floatingTextRoot.transform.localPosition = floatingTextBaseLocalPos + new Vector3(0f, bob + glide, 0f);
        }

        // 3. Player Press [E]
        if (!isLockedByTutorial && !DialogueSequen.IsDialogueOpen && !hasRungForShift && isNearby && Input.GetKeyDown(KeyCode.E))
        {
            RingBell(fromGun: false);
        }
    }

    public void RingBell(bool fromGun = false)
    {
        if (BartenderTutorialManager.Instance != null && BartenderTutorialManager.Instance.IsTutorialRunning)
        {
            return;
        }

        if (MerchantShopManager.Instance != null && MerchantShopManager.Instance.IsDay2MandatoryGearRequired)
        {
            AudioManager.Play(SoundId.UiError);
            if (activeSquishRoutine != null)
            {
                StopCoroutine(activeSquishRoutine);
            }
            activeSquishRoutine = StartCoroutine(SquishBounceRoutine(fromGun));

            bool shopOpen = MerchantNPCInteractable.Instance != null && MerchantNPCInteractable.Instance.IsShopOpen;
            if (!DialogueSequen.IsDialogueOpen && !shopOpen)
            {
                if (DialogueSequen.Instance != null)
                {
                    DialogueSequen.Instance.TriggerDay2GearCheckDialogue();
                }
                else
                {
                    SaloonHUD.ShowNotification("Buy Frontier Revolver & Quick Toss from the Merchant first!", new Color(1f, 0.82f, 0.35f));
                }
            }
            return;
        }

        // Play Chime Audio
        PlayBellAudio();

        // Trigger Squish & Bounce animation
        if (activeSquishRoutine != null)
        {
            StopCoroutine(activeSquishRoutine);
        }
        activeSquishRoutine = StartCoroutine(SquishBounceRoutine(fromGun));

        // Spawn Sonic Ripple shockwave
        SpawnSonicRipple();

        // Mark as rung for shift start
        if (!hasRungForShift)
        {
            hasRungForShift = true;
            OnBellRungEvent?.Invoke();
        }
    }

    private void PlayBellAudio()
    {
        if (audioSource != null && bellSoundClip != null)
        {
            audioSource.pitch = UnityEngine.Random.Range(0.97f, 1.04f);
            audioSource.PlayOneShot(bellSoundClip, soundVolume);
        }
        else
        {
            AudioManager.Play(SoundId.DoorBell);
        }
    }

    private IEnumerator SquishBounceRoutine(bool fromGun)
    {
        // Switch to pressed button sprite (PROP_12)
        if (pressedBellSprite != null && spriteRenderer != null)
        {
            spriteRenderer.sprite = pressedBellSprite;
        }

        // Squish punch
        Vector3 targetSquish = Vector3.Scale(baseLocalScale, fromGun ? new Vector3(1.35f, 0.65f, 1f) : squishScale);
        float halfDuration = squishDuration * 0.5f;
        float elapsed = 0f;

        while (elapsed < halfDuration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / halfDuration);
            transform.localScale = Vector3.Lerp(baseLocalScale, targetSquish, t);
            yield return null;
        }

        // Revert sprite back to unpressed (PROP_11)
        if (normalBellSprite != null && spriteRenderer != null)
        {
            spriteRenderer.sprite = normalBellSprite;
        }

        // Spring rebound back to normal scale with slight overshoot
        elapsed = 0f;
        Vector3 overshootScale = Vector3.Scale(baseLocalScale, new Vector3(0.92f, 1.12f, 1f));

        while (elapsed < halfDuration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / halfDuration);
            if (t < 0.5f)
            {
                transform.localScale = Vector3.Lerp(targetSquish, overshootScale, t * 2f);
            }
            else
            {
                transform.localScale = Vector3.Lerp(overshootScale, baseLocalScale, (t - 0.5f) * 2f);
            }
            yield return null;
        }

        transform.localScale = baseLocalScale;
        activeSquishRoutine = null;
    }

    private void SpawnSonicRipple()
    {
        GameObject rippleGo = new GameObject("BellSonicRipple");
        rippleGo.transform.position = transform.position + new Vector3(0f, 0.10f, 0f);

        LineRenderer lr = rippleGo.AddComponent<LineRenderer>();
        lr.useWorldSpace = false;
        lr.loop = true;
        lr.positionCount = 32;
        lr.startWidth = 0.045f;
        lr.endWidth = 0.045f;
        lr.material = new Material(Shader.Find("Sprites/Default"));

        Color gold = promptGoldColor;
        lr.startColor = gold;
        lr.endColor = new Color(gold.r, gold.g, gold.b, 0.2f);
        lr.sortingOrder = 15;

        float radius = 0.1f;
        for (int i = 0; i < 32; i++)
        {
            float angle = (i / 32f) * Mathf.PI * 2f;
            lr.SetPosition(i, new Vector3(Mathf.Cos(angle) * radius, Mathf.Sin(angle) * radius, 0f));
        }

        StartCoroutine(AnimateSonicRipple(rippleGo, lr));
    }

    private IEnumerator AnimateSonicRipple(GameObject rippleGo, LineRenderer lr)
    {
        float duration = 0.38f;
        float elapsed = 0f;
        float maxScale = 1.9f;

        Color startColor = promptGoldColor;

        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / duration);

            float currentScale = Mathf.Lerp(0.8f, maxScale, t);
            if (rippleGo != null)
            {
                rippleGo.transform.localScale = new Vector3(currentScale, currentScale * 0.75f, 1f);
            }

            if (lr != null)
            {
                float alpha = (1f - t) * 0.85f;
                lr.startColor = new Color(startColor.r, startColor.g, startColor.b, alpha);
                lr.endColor = new Color(startColor.r, startColor.g, startColor.b, 0f);
            }

            yield return null;
        }

        if (rippleGo != null)
        {
            Destroy(rippleGo);
        }
    }

    private void SetTextAlpha(float alpha)
    {
        if (promptIconRenderer != null)
        {
            promptIconRenderer.color = new Color(
                promptIconBaseColor.r,
                promptIconBaseColor.g,
                promptIconBaseColor.b,
                promptIconBaseColor.a * alpha);
            promptIconRenderer.enabled = alpha > 0.005f;
        }
        if (promptIconOutlineRenderers != null)
        {
            for (int i = 0; i < promptIconOutlineRenderers.Length; i++)
            {
                SpriteRenderer outlineSr = promptIconOutlineRenderers[i];
                if (outlineSr == null) continue;

                Color baseCol = (promptIconOutlineBaseColors != null && i < promptIconOutlineBaseColors.Length)
                    ? promptIconOutlineBaseColors[i]
                    : Color.white;
                outlineSr.color = new Color(baseCol.r, baseCol.g, baseCol.b, baseCol.a * alpha);
                outlineSr.enabled = alpha > 0.005f;
            }
        }
        if (mainTextMesh != null)
        {
            mainTextMesh.color = new Color(mainTextBaseColor.r, mainTextBaseColor.g, mainTextBaseColor.b, mainTextBaseColor.a * alpha);
        }
        if (mainShadowMesh != null)
        {
            mainShadowMesh.color = new Color(mainShadowBaseColor.r, mainShadowBaseColor.g, mainShadowBaseColor.b, mainShadowBaseColor.a * alpha);
        }
        if (subTextMesh != null)
        {
            subTextMesh.color = new Color(subTextBaseColor.r, subTextBaseColor.g, subTextBaseColor.b, subTextBaseColor.a * alpha);
        }
        if (subShadowMesh != null)
        {
            subShadowMesh.color = new Color(subShadowBaseColor.r, subShadowBaseColor.g, subShadowBaseColor.b, subShadowBaseColor.a * alpha);
        }
    }

    private void OnDrawGizmosSelected()
    {
        // 1. Red Wire Cube = Bullet Hit Target (Tightly matches bell sprite)
        Gizmos.color = new Color(1f, 0.22f, 0.22f, 0.85f);
        Gizmos.DrawWireCube(transform.position + (Vector3)bellHitBoxOffset, bellHitBoxSize);

        // 2. Cyan Wire Cube = Player Proximity Interaction Zone
        Gizmos.color = new Color(0.2f, 0.9f, 0.4f, 0.45f);
        Gizmos.DrawWireCube(transform.position + (Vector3)interactZoneOffset, interactZoneSize);
    }
}

/// <summary>
/// Attached to the child BellHitBox. Implements IShootable so only bullets that
/// actually strike the tiny physical bell sprite trigger the bell!
/// </summary>
public class BellShootTarget : MonoBehaviour, IShootable
{
    [SerializeField] private StartBellInteractable parentBell;

    public void Initialize(StartBellInteractable parent)
    {
        parentBell = parent;
    }

    public void OnShot(Vector2 hitDirection)
    {
        if (parentBell != null)
        {
            parentBell.RingBell(fromGun: true);
        }
    }
}

/// <summary>
/// Attached to the child InteractZone. Handles player [E] proximity detection
/// WITHOUT implementing IShootable so bullets pass cleanly right through.
/// </summary>
public class StartBellInteractZone : MonoBehaviour
{
    [SerializeField] private StartBellInteractable parentBell;

    public void Initialize(StartBellInteractable parent)
    {
        parentBell = parent;
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (IsPlayer(other) && parentBell != null)
        {
            parentBell.SetPlayerInTrigger(true);
        }
    }

    private void OnTriggerStay2D(Collider2D other)
    {
        if (IsPlayer(other) && parentBell != null)
        {
            parentBell.SetPlayerInTrigger(true);
        }
    }

    private void OnTriggerExit2D(Collider2D other)
    {
        if (IsPlayer(other) && parentBell != null)
        {
            parentBell.SetPlayerInTrigger(false);
        }
    }

    private bool IsPlayer(Collider2D other)
    {
        if (other == null) return false;
        return other.CompareTag("Player")
            || other.GetComponentInParent<PlayerMovement>() != null
            || other.GetComponentInParent<PlayerController>() != null
            || other.GetComponentInParent<PlayerTray>() != null;
    }
}
