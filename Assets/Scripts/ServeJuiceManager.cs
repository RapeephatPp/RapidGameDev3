using System.Collections;
using UnityEngine;

/// <summary>
/// Handles visceral game feel and juice for drink delivery:
/// - Floating score & tip text with bounce and drop shadow (+$35, +$50 QUICKDRAW!, +$180 TOWER!)
/// - Celebratory pixel star & sparkle fountain burst
/// - Micro-hitstop frame pause for snappy tactile impact
/// - Screen micro-shake via CameraFollow2D
/// - Procedural audio chime fallback when audio clips are not assigned
/// </summary>
public class ServeJuiceManager : MonoBehaviour
{
    private static ServeJuiceManager instance;
    public static ServeJuiceManager Instance
    {
        get
        {
            if (instance == null)
            {
                instance = FindAnyObjectByType<ServeJuiceManager>();
                if (instance == null)
                {
                    GameObject go = new GameObject("ServeJuiceManager");
                    instance = go.AddComponent<ServeJuiceManager>();
                }
            }
            return instance;
        }
    }

    [Header("Audio (Optional Overrides)")]
    [SerializeField] private AudioClip customServeChime;
    [SerializeField] private AudioClip customPyramidFanfare;

    [Header("Sprite References (GunnBullet_3, Cups_60..Cups_64)")]
    [Tooltip("Sparks / muzzle flash sprite from GunnBullet_3")]
    [SerializeField] private Sprite bulletSparkSprite;
    [Tooltip("Spill puddle sprite 1 from Cups_60 (legacy fallback)")]
    [SerializeField] private Sprite puddleSprite60;
    [Tooltip("Spill puddle sprite 2 from Cups_61 (legacy fallback)")]
    [SerializeField] private Sprite puddleSprite61;
    [Tooltip("Array of all spill puddle sprites (Cups_60, Cups_61, Cups_62, Cups_63, Cups_64)")]
    [SerializeField] private Sprite[] puddleSprites;

    // Cached procedural assets
    private Sprite proceduralStarSprite;
    private Sprite proceduralDustSprite;
    private Sprite proceduralSweatSprite;
    private Sprite proceduralStainSprite;
    private Sprite proceduralDropletSprite;
    private AudioClip proceduralServeChime;
    private AudioClip proceduralPyramidChime;
    private AudioClip proceduralCounterThunk;
    private AudioClip proceduralClinkSound;
    private AudioClip proceduralSlipSound;
    private bool proceduralAssetsReady = false;

    public Sprite ProceduralStarSprite
    {
        get
        {
            InitProceduralAssets();
            return proceduralStarSprite;
        }
    }

    private void Awake()
    {
        if (instance != null && instance != this)
        {
            Destroy(gameObject);
            return;
        }
        instance = this;
        InitProceduralAssets();
    }

    public void EnsureExternalSpritesLoaded()
    {
#if UNITY_EDITOR
        if (bulletSparkSprite == null)
        {
            var assets = UnityEditor.AssetDatabase.LoadAllAssetsAtPath("Assets/Sprites/GunnBullet.aseprite");
            if (assets != null)
            {
                foreach (var a in assets)
                {
                    if (a is Sprite s && s.name == "GunnBullet_3")
                    {
                        bulletSparkSprite = s;
                        break;
                    }
                }
            }
        }

        if (puddleSprites == null || puddleSprites.Length == 0 || puddleSprites[0] == null || puddleSprite60 == null || puddleSprite61 == null)
        {
            var cupAssets = UnityEditor.AssetDatabase.LoadAllAssetsAtPath("Assets/Sprites/Cups.aseprite");
            if (cupAssets != null)
            {
                var list = new System.Collections.Generic.List<Sprite>();
                foreach (var a in cupAssets)
                {
                    if (a is Sprite s)
                    {
                        if (s.name == "Cups_60") puddleSprite60 = s;
                        else if (s.name == "Cups_61") puddleSprite61 = s;

                        if (s.name == "Cups_60" || s.name == "Cups_61" || s.name == "Cups_62" || s.name == "Cups_63" || s.name == "Cups_64")
                        {
                            list.Add(s);
                        }
                    }
                }
                list.Sort((x, y) => string.Compare(x.name, y.name, System.StringComparison.Ordinal));
                if (list.Count > 0)
                {
                    puddleSprites = list.ToArray();
                }
            }
        }
#endif
    }

#if UNITY_EDITOR
    private void OnValidate()
    {
        EnsureExternalSpritesLoaded();
    }
#endif

    private void InitProceduralAssets()
    {
        if (proceduralAssetsReady) return;

        EnsureExternalSpritesLoaded();

        proceduralStarSprite = GeneratePixelStarSprite();
        proceduralDustSprite = GeneratePixelDustSprite();
        proceduralSweatSprite = GeneratePixelSweatSprite();
        proceduralStainSprite = GeneratePixelStainSprite();
        proceduralServeChime = GenerateProceduralChime(587.33f, 880.00f, 0.22f); // D5 -> A5 upbeat chime
        proceduralPyramidChime = GenerateProceduralFanfare();
        proceduralClinkSound = GenerateMetallicClink(2800f, 0.08f);
        proceduralSlipSound = GenerateProceduralSlipSound();
        proceduralAssetsReady = true;
    }

    /// <summary>
    /// Spawns visceral audio, visual and physical juice for a successful drink delivery.
    /// </summary>
    public void SpawnDeliveryJuice(Vector3 origin, int moneyEarned, bool isQuickdraw, bool isExactVariant, bool isPyramidTower)
    {
        InitProceduralAssets();

        // 1. Floating Score & Tip Text
        string text;
        Color textColor;

        if (isPyramidTower)
        {
            text = $"+${moneyEarned} TOWER BONUS!";
            textColor = new Color(1f, 0.88f, 0.25f);
        }
        else if (isQuickdraw && isExactVariant)
        {
            text = $"+${moneyEarned} QUICK & PERFECT!";
            textColor = new Color(1f, 0.95f, 0.35f);
        }
        else if (isQuickdraw)
        {
            text = $"+${moneyEarned} QUICKDRAW!";
            textColor = new Color(1f, 0.85f, 0.2f);
        }
        else if (isExactVariant)
        {
            text = $"+${moneyEarned} PERFECT!";
            textColor = new Color(0.4f, 1f, 0.45f);
        }
        else
        {
            text = $"+${moneyEarned}";
            textColor = new Color(1f, 0.90f, 0.30f);
        }

        SpawnFloatingText(origin + new Vector3(0f, 0.85f, 0f), text, textColor, isPyramidTower ? 1.35f : 1.0f);

        // 2. Celebratory Star Sparkles
        int sparkleCount = isPyramidTower ? 10 : (isQuickdraw ? 7 : 5);
        SpawnSparkleBurst(origin + new Vector3(0f, 0.5f, 0f), sparkleCount, isPyramidTower);

        // 3. Camera Shake (Polished & tuned down)
        if (CameraFollow2D.Instance != null)
        {
            if (isPyramidTower)
            {
                CameraFollow2D.Instance.Shake(0.12f, 0.12f);
            }
            else
            {
                CameraFollow2D.Instance.Shake(0.06f, 0.05f);
            }
        }

        // 4. Micro-Hitstop (Crisp 35ms tactile frame pause)
        DoHitstop(isPyramidTower ? 0.055f : 0.032f);

        // 5. Sound Feedback
        PlayChime(isPyramidTower);
    }

    private void SpawnFloatingText(Vector3 worldPos, string text, Color color, float scaleMultiplier)
    {
        GameObject textObj = new GameObject("ServeScorePopup");
        textObj.transform.position = worldPos;

        // Shadow / Outline Text (Dark backing for high-contrast crisp readability)
        GameObject shadowObj = new GameObject("Shadow");
        shadowObj.transform.SetParent(textObj.transform, false);
        shadowObj.transform.localPosition = new Vector3(0.035f, -0.035f, 0f);
        TextMesh shadowMesh = shadowObj.AddComponent<TextMesh>();
        shadowMesh.text = text;
        shadowMesh.fontSize = 24;
        shadowMesh.characterSize = 0.07f * scaleMultiplier;
        shadowMesh.alignment = TextAlignment.Center;
        shadowMesh.anchor = TextAnchor.MiddleCenter;
        shadowMesh.color = new Color(0.05f, 0.05f, 0.08f, 0.9f);
        MeshRenderer shadowMr = shadowObj.GetComponent<MeshRenderer>();
        if (shadowMr != null) shadowMr.sortingOrder = 34;

        // Foreground Main Text
        TextMesh mainMesh = textObj.AddComponent<TextMesh>();
        mainMesh.text = text;
        mainMesh.fontSize = 24;
        mainMesh.characterSize = 0.07f * scaleMultiplier;
        mainMesh.alignment = TextAlignment.Center;
        mainMesh.anchor = TextAnchor.MiddleCenter;
        mainMesh.color = color;
        MeshRenderer mainMr = textObj.GetComponent<MeshRenderer>();
        if (mainMr != null) mainMr.sortingOrder = 35;

        // Animate floating text
        StartCoroutine(AnimateFloatingTextRoutine(textObj, mainMesh, shadowMesh));
    }

    private IEnumerator AnimateFloatingTextRoutine(GameObject root, TextMesh mainMesh, TextMesh shadowMesh)
    {
        if (root == null) yield break;

        float duration = 0.85f;
        float elapsed = 0f;
        Vector3 startPos = root.transform.position;
        Vector3 endPos = startPos + new Vector3(Random.Range(-0.15f, 0.15f), 1.15f, 0f);

        Color mainStartCol = mainMesh != null ? mainMesh.color : Color.white;
        Color shadowStartCol = shadowMesh != null ? shadowMesh.color : Color.black;

        while (elapsed < duration)
        {
            if (root == null) yield break;
            elapsed += Time.unscaledDeltaTime; // Use unscaled so hitstop doesn't stall popup
            float t = Mathf.Clamp01(elapsed / duration);

            // Punchy scale pop: fast overshoot up to 1.35x, then settles
            float scale;
            if (t < 0.15f)
            {
                scale = Mathf.Lerp(0.3f, 1.35f, t / 0.15f);
            }
            else if (t < 0.32f)
            {
                scale = Mathf.Lerp(1.35f, 1.0f, (t - 0.15f) / 0.17f);
            }
            else
            {
                scale = 1.0f;
            }
            root.transform.localScale = Vector3.one * scale;

            // Smooth upward ease-out floating
            float easeOut = 1f - Mathf.Pow(1f - t, 2.5f);
            root.transform.position = Vector3.Lerp(startPos, endPos, easeOut);

            // Fade out in last 40% of lifetime
            if (t > 0.58f)
            {
                float fadeT = (t - 0.58f) / 0.42f;
                float alpha = Mathf.Lerp(1f, 0f, fadeT);
                if (mainMesh != null) mainMesh.color = new Color(mainStartCol.r, mainStartCol.g, mainStartCol.b, alpha);
                if (shadowMesh != null) shadowMesh.color = new Color(shadowStartCol.r, shadowStartCol.g, shadowStartCol.b, alpha * 0.9f);
            }

            yield return null;
        }

        if (root != null)
        {
            Destroy(root);
        }
    }

    private void SpawnSparkleBurst(Vector3 origin, int count, bool isPyramid)
    {
        for (int i = 0; i < count; i++)
        {
            GameObject starGo = new GameObject($"Sparkle_{i}");
            starGo.transform.position = origin + new Vector3(Random.Range(-0.25f, 0.25f), Random.Range(-0.1f, 0.2f), 0f);

            SpriteRenderer sr = starGo.AddComponent<SpriteRenderer>();
            sr.sprite = proceduralStarSprite;
            sr.sortingOrder = 36;
            Color starCol = isPyramid ?
                (Random.value > 0.5f ? new Color(1f, 0.85f, 0.2f) : new Color(0.4f, 0.9f, 1f)) :
                new Color(1f, 0.92f, 0.35f);
            sr.color = starCol;

            float angle = Random.Range(40f, 140f) * Mathf.Deg2Rad;
            float speed = Random.Range(2.2f, 4.6f);
            Vector2 burstVel = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * speed;
            float life = Random.Range(0.42f, 0.65f);

            StartCoroutine(AnimateSparkleRoutine(starGo, sr, burstVel, life));
        }
    }

    /// <summary>
    /// Spawns a punchy foam/sparkle splash when a prepared drink is placed onto the counter bar.
    /// </summary>
    public void SpawnCounterDropSparks(Vector3 worldPos, Color liquidColor, bool isPyramid)
    {
        InitProceduralAssets();
        int count = isPyramid ? 8 : 4;
        Color frothColor = new Color(Mathf.Lerp(liquidColor.r, 1f, 0.6f), Mathf.Lerp(liquidColor.g, 1f, 0.6f), Mathf.Lerp(liquidColor.b, 1f, 0.6f), 1f);

        for (int i = 0; i < count; i++)
        {
            GameObject sparkGo = new GameObject($"CounterSpark_{i}");
            sparkGo.transform.position = worldPos + new Vector3(Random.Range(-0.16f, 0.16f), Random.Range(-0.02f, 0.08f), 0f);

            SpriteRenderer sr = sparkGo.AddComponent<SpriteRenderer>();
            sr.sprite = proceduralStarSprite;
            sr.sortingOrder = 32;
            sr.color = frothColor;

            float angle = Random.Range(50f, 130f) * Mathf.Deg2Rad;
            float speed = Random.Range(1.8f, 3.8f);
            Vector2 burstVel = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * speed;
            float life = Random.Range(0.25f, 0.40f);

            StartCoroutine(AnimateSparkleRoutine(sparkGo, sr, burstVel, life));
        }

        PlayCounterThunkSFX();
    }

    private void PlayCounterThunkSFX()
    {
        if (proceduralCounterThunk == null)
        {
            proceduralCounterThunk = GenerateCounterThunk(220f, 0.15f);
        }
        if (proceduralCounterThunk != null)
        {
            GameObject audioGo = new GameObject("CounterThunkSFX");
            audioGo.transform.position = transform.position;
            AudioSource src = audioGo.AddComponent<AudioSource>();
            src.clip = proceduralCounterThunk;
            src.pitch = Random.Range(0.95f, 1.08f);
            src.volume = 0.65f;
            src.Play();
            Destroy(audioGo, proceduralCounterThunk.length + 0.1f);
        }
    }

    private AudioClip GenerateCounterThunk(float freq, float duration)
    {
        int sampleRate = 44100;
        int sampleCount = Mathf.RoundToInt(sampleRate * duration);
        float[] samples = new float[sampleCount];

        for (int i = 0; i < sampleCount; i++)
        {
            float t = (float)i / sampleRate;
            float envelope = Mathf.Exp(-t * 28.0f); // Fast percussive thunk
            float sine = Mathf.Sin(2f * Mathf.PI * freq * t);
            float ping = Mathf.Sin(2f * Mathf.PI * freq * 3.5f * t) * 0.45f;
            samples[i] = (sine + ping) * envelope * 0.55f;
        }

        AudioClip clip = AudioClip.Create("CounterThunk", sampleCount, 1, sampleRate, false);
        clip.SetData(samples, 0);
        return clip;
    }

    private IEnumerator AnimateSparkleRoutine(GameObject star, SpriteRenderer sr, Vector2 initialVel, float lifetime)
    {
        if (star == null) yield break;

        float elapsed = 0f;
        Vector2 vel = initialVel;
        float rotSpeed = Random.Range(-240f, 240f);
        float baseScale = Random.Range(0.7f, 1.25f);
        Color startCol = sr != null ? sr.color : Color.white;

        while (elapsed < lifetime)
        {
            if (star == null) yield break;
            elapsed += Time.unscaledDeltaTime;
            float t = elapsed / lifetime;

            vel += new Vector2(0f, -6.5f) * Time.unscaledDeltaTime; // Gravity
            star.transform.position += (Vector3)(vel * Time.unscaledDeltaTime);
            star.transform.Rotate(0f, 0f, rotSpeed * Time.unscaledDeltaTime);

            float scale = Mathf.Lerp(baseScale, 0.1f, t);
            star.transform.localScale = Vector3.one * scale;

            if (sr != null)
            {
                float alpha = Mathf.Clamp01(1f - (t * t));
                sr.color = new Color(startCol.r, startCol.g, startCol.b, alpha);
            }

            yield return null;
        }

        if (star != null)
        {
            Destroy(star);
        }
    }

    public void DoHitstop(float duration)
    {
        if (duration <= 0f) return;
        StartCoroutine(HitstopRoutine(duration));
    }

    private IEnumerator HitstopRoutine(float duration)
    {
        float prevScale = Time.timeScale;
        // Subtle micro-slowdown so inputs and movement feel physical
        Time.timeScale = 0.08f;
        yield return new WaitForSecondsRealtime(duration);
        Time.timeScale = prevScale;
    }

    private void PlayChime(bool isPyramid)
    {
        AudioClip clipToPlay = isPyramid ?
            (customPyramidFanfare != null ? customPyramidFanfare : proceduralPyramidChime) :
            (customServeChime != null ? customServeChime : proceduralServeChime);

        if (clipToPlay != null)
        {
            // Play through temporary audio source with random pitch variance
            GameObject audioGo = new GameObject("ServeJuiceSFX");
            audioGo.transform.position = transform.position;
            AudioSource src = audioGo.AddComponent<AudioSource>();
            src.clip = clipToPlay;
            src.pitch = Random.Range(0.96f, 1.05f);
            src.volume = 0.75f;
            src.Play();
            Destroy(audioGo, clipToPlay.length + 0.1f);
        }
    }

    private Sprite GeneratePixelStarSprite()
    {
        Texture2D tex = new Texture2D(7, 7);
        tex.filterMode = FilterMode.Point;
        Color gold = new Color(1f, 0.88f, 0.22f, 1f);
        Color white = new Color(1f, 1f, 0.95f, 1f);

        for (int y = 0; y < 7; y++)
        {
            for (int x = 0; x < 7; x++)
            {
                tex.SetPixel(x, y, Color.clear);
            }
        }

        // 7x7 diamond / star shape
        tex.SetPixel(3, 6, white);
        tex.SetPixel(3, 5, gold);
        tex.SetPixel(3, 4, gold);
        tex.SetPixel(3, 3, white); // Center bright
        tex.SetPixel(3, 2, gold);
        tex.SetPixel(3, 1, gold);
        tex.SetPixel(3, 0, white);

        tex.SetPixel(6, 3, white);
        tex.SetPixel(5, 3, gold);
        tex.SetPixel(4, 3, gold);
        tex.SetPixel(2, 3, gold);
        tex.SetPixel(1, 3, gold);
        tex.SetPixel(0, 3, white);

        tex.SetPixel(2, 2, gold);
        tex.SetPixel(4, 4, gold);
        tex.SetPixel(2, 4, gold);
        tex.SetPixel(4, 2, gold);

        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, 7, 7), new Vector2(0.5f, 0.5f), 16f);
    }

    private AudioClip GenerateProceduralChime(float freq1, float freq2, float duration)
    {
        int sampleRate = 44100;
        int sampleCount = Mathf.RoundToInt(sampleRate * duration);
        float[] samples = new float[sampleCount];

        for (int i = 0; i < sampleCount; i++)
        {
            float t = (float)i / sampleRate;
            float currentFreq = (t < duration * 0.4f) ? freq1 : freq2;
            float envelope = Mathf.Exp(-t * 9.0f); // Quick exponential fade
            float sine = Mathf.Sin(2f * Mathf.PI * currentFreq * t);
            float harmonic = Mathf.Sin(2f * Mathf.PI * currentFreq * 2f * t) * 0.35f;
            samples[i] = (sine + harmonic) * envelope * 0.45f;
        }

        AudioClip clip = AudioClip.Create("ProceduralChime", sampleCount, 1, sampleRate, false);
        clip.SetData(samples, 0);
        return clip;
    }

    private AudioClip GenerateProceduralFanfare()
    {
        int sampleRate = 44100;
        float duration = 0.48f;
        int sampleCount = Mathf.RoundToInt(sampleRate * duration);
        float[] samples = new float[sampleCount];

        // 3-note upbeat fanfare: C5 -> E5 -> G5
        float[] notes = new float[] { 523.25f, 659.25f, 783.99f, 1046.50f };

        for (int i = 0; i < sampleCount; i++)
        {
            float t = (float)i / sampleRate;
            int noteIdx = Mathf.Clamp(Mathf.FloorToInt(t / (duration / notes.Length)), 0, notes.Length - 1);
            float freq = notes[noteIdx];
            float noteTime = t % (duration / notes.Length);
            float envelope = Mathf.Exp(-noteTime * 7.5f) * Mathf.Clamp01(1f - (t / duration));
            float sine = Mathf.Sin(2f * Mathf.PI * freq * t);
            float harmonic = Mathf.Sin(2f * Mathf.PI * freq * 2f * t) * 0.4f;
            samples[i] = (sine + harmonic) * envelope * 0.5f;
        }

        AudioClip clip = AudioClip.Create("ProceduralFanfare", sampleCount, 1, sampleRate, false);
        clip.SetData(samples, 0);
        return clip;
    }

    /// <summary>
    /// Spawns soft footstep/landing dust particles at character feet.
    /// </summary>
    public void SpawnDustPuff(Vector3 position, int count = 3, Vector2 baseVelocity = default)
    {
        InitProceduralAssets();
        for (int i = 0; i < count; i++)
        {
            GameObject dustGo = new GameObject($"DustPuff_{i}");
            dustGo.transform.position = position + new Vector3(Random.Range(-0.15f, 0.15f), Random.Range(-0.04f, 0.04f), 0f);

            SpriteRenderer sr = dustGo.AddComponent<SpriteRenderer>();
            sr.sprite = proceduralDustSprite;
            sr.sortingOrder = 18;
            sr.color = new Color(0.92f, 0.88f, 0.80f, 0.82f);

            float angle = Random.Range(30f, 150f) * Mathf.Deg2Rad;
            float speed = Random.Range(0.8f, 2.2f);
            Vector2 vel = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * speed + baseVelocity;
            float life = Random.Range(0.24f, 0.38f);

            StartCoroutine(AnimateDustRoutine(dustGo, sr, vel, life));
        }
    }

    private IEnumerator AnimateDustRoutine(GameObject go, SpriteRenderer sr, Vector2 initialVel, float lifetime)
    {
        if (go == null) yield break;
        float elapsed = 0f;
        Vector2 vel = initialVel;
        Vector3 startScale = Vector3.one * Random.Range(0.45f, 0.7f);
        Vector3 endScale = startScale * 1.6f;
        Color col = sr != null ? sr.color : Color.white;

        while (elapsed < lifetime)
        {
            if (go == null) yield break;
            elapsed += Time.deltaTime;
            float t = elapsed / lifetime;

            vel = Vector2.Lerp(vel, Vector2.zero, Time.deltaTime * 6.0f);
            go.transform.position += (Vector3)(vel * Time.deltaTime);
            go.transform.localScale = Vector3.Lerp(startScale, endScale, t);

            if (sr != null)
            {
                sr.color = new Color(col.r, col.g, col.b, Mathf.Lerp(col.a, 0f, t * t));
            }
            yield return null;
        }

        if (go != null) Destroy(go);
    }

    /// <summary>
    /// Spawns cartoon panic sweat droplets popping off the player's head when tray is severely unbalanced.
    /// </summary>
    public void SpawnSweatDrop(Vector3 headPos, float dir = 1f)
    {
        InitProceduralAssets();
        GameObject sweatGo = new GameObject("PanicSweat");
        sweatGo.transform.position = headPos + new Vector3(dir * 0.18f, 0.12f, 0f);

        SpriteRenderer sr = sweatGo.AddComponent<SpriteRenderer>();
        sr.sprite = proceduralSweatSprite;
        sr.sortingOrder = 28;
        sr.color = new Color(0.45f, 0.82f, 1f, 0.95f);

        Vector2 vel = new Vector2(dir * Random.Range(1.2f, 2.4f), Random.Range(2.4f, 3.8f));
        StartCoroutine(AnimateSweatRoutine(sweatGo, sr, vel, 0.42f));
    }

    private IEnumerator AnimateSweatRoutine(GameObject go, SpriteRenderer sr, Vector2 initialVel, float lifetime)
    {
        if (go == null) yield break;
        float elapsed = 0f;
        Vector2 vel = initialVel;
        Color col = sr != null ? sr.color : Color.white;

        while (elapsed < lifetime)
        {
            if (go == null) yield break;
            elapsed += Time.deltaTime;
            float t = elapsed / lifetime;

            vel += Vector2.down * 12.0f * Time.deltaTime; // Heavy cartoon gravity
            go.transform.position += (Vector3)(vel * Time.deltaTime);

            if (sr != null)
            {
                sr.color = new Color(col.r, col.g, col.b, Mathf.Lerp(col.a, 0f, t));
            }
            yield return null;
        }

        if (go != null) Destroy(go);
    }

    /// <summary>
    /// Spawns a spilled liquid puddle strictly on the ground floor.
    /// If worldPos is in mid-air, liquid droplets fall down to the floor first before the puddle appears.
    /// Randomly uses puddle sprites Cups_60 or Cups_61.
    /// Can be a harmless cosmetic stain or a hazardous slippery puddle.
    /// </summary>
    public void SpawnFloorStain(Vector3 worldPos, Color liquidColor, bool isSlipperyHazard = false)
    {
        InitProceduralAssets();
        StartCoroutine(SpawnFloorStainRoutine(worldPos, liquidColor, isSlipperyHazard));
    }

    private IEnumerator SpawnFloorStainRoutine(Vector3 worldPos, Color liquidColor, bool isSlipperyHazard)
    {
        int groundMask = LayerMask.GetMask("Ground");
        if (groundMask == 0) groundMask = 1 << 6;

        // Raycast downwards from slightly above worldPos to detect floor planks
        Vector2 rayOrigin = new Vector2(worldPos.x, worldPos.y + 0.15f);
        RaycastHit2D hit = Physics2D.Raycast(rayOrigin, Vector2.down, 25f, groundMask);

        Vector3 groundPos;
        float fallHeight = 0f;

        if (hit.collider != null)
        {
            groundPos = new Vector3(worldPos.x, hit.point.y + 0.02f, 0f);
            fallHeight = worldPos.y - hit.point.y;
        }
        else
        {
            // Fallback: check any solid non-trigger collider
            RaycastHit2D[] allHits = Physics2D.RaycastAll(rayOrigin, Vector2.down, 25f);
            bool foundGround = false;
            groundPos = Vector3.zero;

            foreach (var h in allHits)
            {
                if (h.collider != null && !h.collider.isTrigger &&
                    !h.collider.CompareTag("Player") && !h.collider.CompareTag("NPC"))
                {
                    groundPos = new Vector3(worldPos.x, h.point.y + 0.02f, 0f);
                    fallHeight = worldPos.y - h.point.y;
                    foundGround = true;
                    break;
                }
            }

            if (!foundGround)
            {
                // Never spawn floating puddles in mid-air or outside saloon!
                yield break;
            }
        }

        // If in mid-air (higher than 0.25m above the ground surface)
        if (fallHeight > 0.25f)
        {
            // 1. Spawn downward falling liquid droplets tracing the fall path to the floor
            SpawnAirSpillDroplets(worldPos, groundPos.y, liquidColor, Random.Range(4, 7));

            // 2. Physical fall duration: t = sqrt(2h / g) with g = 27.5
            float fallDuration = Mathf.Sqrt((2f * fallHeight) / 27.5f);
            yield return new WaitForSeconds(fallDuration);

            // 3. Small splash droplets at ground contact point
            SpawnGroundImpactSplash(groundPos, liquidColor, 3);
        }

        // Form the liquid puddle on the floor!
        SpawnPuddleOnGround(groundPos, liquidColor, isSlipperyHazard);
    }

    private void SpawnAirSpillDroplets(Vector3 startPos, float groundY, Color liquidColor, int count)
    {
        Sprite dropSpr = GetOrCreateDropletSprite();
        for (int i = 0; i < count; i++)
        {
            GameObject dropGo = new GameObject("AirSpillDroplet");
            dropGo.layer = 2; // Ignore Raycast
            dropGo.transform.position = startPos + new Vector3(Random.Range(-0.08f, 0.08f), Random.Range(-0.04f, 0.06f), 0f);

            SpriteRenderer sr = dropGo.AddComponent<SpriteRenderer>();
            sr.sprite = dropSpr;
            sr.color = new Color(liquidColor.r, liquidColor.g, liquidColor.b, 0.95f);
            sr.sortingOrder = 24;

            Rigidbody2D rb = dropGo.AddComponent<Rigidbody2D>();
            rb.bodyType = RigidbodyType2D.Dynamic;
            rb.gravityScale = 2.8f;

            float spreadX = Random.Range(-0.6f, 0.6f);
            float initialVy = Random.Range(-1.6f, 0.2f);
            rb.linearVelocity = new Vector2(spreadX, initialVy);

            StartCoroutine(AirDropletLifeRoutine(dropGo, groundY));
        }
    }

    private IEnumerator AirDropletLifeRoutine(GameObject dropGo, float groundY)
    {
        float maxLife = 1.2f;
        float elapsed = 0f;
        while (dropGo != null && elapsed < maxLife)
        {
            elapsed += Time.deltaTime;
            if (dropGo.transform.position.y <= groundY)
            {
                break;
            }
            yield return null;
        }

        if (dropGo != null)
        {
            Destroy(dropGo);
        }
    }

    private void SpawnGroundImpactSplash(Vector3 groundPos, Color liquidColor, int count)
    {
        Sprite dropSpr = GetOrCreateDropletSprite();
        for (int i = 0; i < count; i++)
        {
            GameObject dropGo = new GameObject("ImpactSplashDroplet");
            dropGo.layer = 2;
            dropGo.transform.position = groundPos + new Vector3(Random.Range(-0.08f, 0.08f), 0.02f, 0f);

            SpriteRenderer sr = dropGo.AddComponent<SpriteRenderer>();
            sr.sprite = dropSpr;
            sr.color = new Color(liquidColor.r, liquidColor.g, liquidColor.b, 0.85f);
            sr.sortingOrder = 24;

            Rigidbody2D rb = dropGo.AddComponent<Rigidbody2D>();
            rb.bodyType = RigidbodyType2D.Dynamic;
            rb.gravityScale = 2.8f;

            float angle = Random.Range(35f, 145f) * Mathf.Deg2Rad;
            float speed = Random.Range(1.0f, 2.0f);
            rb.linearVelocity = new Vector2(Mathf.Cos(angle) * speed, Mathf.Sin(angle) * speed);

            StartCoroutine(AnimateDropletFadeRoutine(dropGo, sr, 0.3f));
        }
    }

    private IEnumerator AnimateDropletFadeRoutine(GameObject go, SpriteRenderer sr, float lifeTime)
    {
        float timer = lifeTime;
        Color initCol = sr != null ? sr.color : Color.white;
        while (timer > 0f)
        {
            timer -= Time.deltaTime;
            if (sr != null)
            {
                float a = Mathf.Clamp01(timer / lifeTime);
                sr.color = new Color(initCol.r, initCol.g, initCol.b, a);
            }
            yield return null;
        }
        if (go != null) Destroy(go);
    }

    private void SpawnPuddleOnGround(Vector3 groundPos, Color liquidColor, bool isSlipperyHazard)
    {
        GameObject stainGo = new GameObject(isSlipperyHazard ? "SpillFloorHazardPuddle" : "SpillFloorPuddle");
        stainGo.transform.position = groundPos;

        SpriteRenderer sr = stainGo.AddComponent<SpriteRenderer>();

        // Pick randomly from all puddle variations (Cups_60, Cups_61, Cups_62, Cups_63, Cups_64)
        Sprite chosenSprite = null;
        if (puddleSprites != null && puddleSprites.Length > 0)
        {
            var validSprites = new System.Collections.Generic.List<Sprite>();
            for (int i = 0; i < puddleSprites.Length; i++)
            {
                if (puddleSprites[i] != null) validSprites.Add(puddleSprites[i]);
            }
            if (validSprites.Count > 0)
            {
                chosenSprite = validSprites[Random.Range(0, validSprites.Count)];
            }
        }

        if (chosenSprite == null)
        {
            if (puddleSprite60 != null && puddleSprite61 != null)
            {
                chosenSprite = (Random.value > 0.5f) ? puddleSprite60 : puddleSprite61;
            }
            else if (puddleSprite60 != null)
            {
                chosenSprite = puddleSprite60;
            }
            else if (puddleSprite61 != null)
            {
                chosenSprite = puddleSprite61;
            }
            else
            {
                chosenSprite = proceduralStainSprite;
            }
        }

        sr.sprite = chosenSprite;
        sr.flipX = (Random.value > 0.5f);
        sr.sortingOrder = -2; // Directly resting on floor planks, behind player & tables

        Color puddleCol = new Color(liquidColor.r, liquidColor.g, liquidColor.b, 0.88f);
        sr.color = puddleCol;

        // Snappy pop-in expansion animation
        stainGo.transform.localScale = new Vector3(0.15f, 0.15f, 1f);
        StartCoroutine(AnimatePuddlePopRoutine(stainGo, sr, puddleCol, 5.0f));

        // Attach LiquidFloorPuddle component
        LiquidFloorPuddle puddleComp = stainGo.AddComponent<LiquidFloorPuddle>();
        puddleComp.Initialize(isSlipperyHazard, puddleCol, 5.0f);
    }

    private IEnumerator AnimatePuddlePopRoutine(GameObject go, SpriteRenderer sr, Color baseColor, float totalDuration)
    {
        if (go == null) yield break;

        // 1. Snappy pop-in scale
        float popDuration = 0.08f;
        float popElapsed = 0f;
        float targetScaleX = Random.Range(0.95f, 1.25f);
        float targetScaleY = Random.Range(0.9f, 1.15f);

        while (popElapsed < popDuration)
        {
            if (go == null) yield break;
            popElapsed += Time.deltaTime;
            float t = popElapsed / popDuration;
            float scaleT = Mathf.Sin(t * Mathf.PI * 0.5f);
            go.transform.localScale = new Vector3(Mathf.Lerp(0.15f, targetScaleX, scaleT), Mathf.Lerp(0.15f, targetScaleY, scaleT), 1f);
            yield return null;
        }

        if (go != null)
        {
            go.transform.localScale = new Vector3(targetScaleX, targetScaleY, 1f);
        }

        // 2. Stay on ground
        float stayDuration = totalDuration * 0.7f;
        yield return new WaitForSeconds(stayDuration);

        // 3. Fade out
        float fadeDuration = totalDuration * 0.3f;
        float fadeElapsed = 0f;
        while (fadeElapsed < fadeDuration)
        {
            if (go == null) yield break;
            fadeElapsed += Time.deltaTime;
            float t = fadeElapsed / fadeDuration;
            if (sr != null)
            {
                sr.color = new Color(baseColor.r, baseColor.g, baseColor.b, Mathf.Lerp(baseColor.a, 0f, t));
            }
            yield return null;
        }

        if (go != null) Destroy(go);
    }

    /// <summary>
    /// Spawns sparks when a bullet impacts a solid wall or obstacle using GunnBullet_3.
    /// </summary>
    public void SpawnBulletImpactSparks(Vector3 hitPos, Vector2 normal)
    {
        InitProceduralAssets();
        EnsureExternalSpritesLoaded();

        int count = Random.Range(4, 7);
        for (int i = 0; i < count; i++)
        {
            GameObject sparkGo = new GameObject($"BulletSpark_{i}");
            sparkGo.transform.position = hitPos;

            SpriteRenderer sr = sparkGo.AddComponent<SpriteRenderer>();
            sr.sprite = (bulletSparkSprite != null) ? bulletSparkSprite : proceduralStarSprite;
            sr.sortingOrder = 32;
            sr.color = Color.white; // GunnBullet_3 bright yellow spark colors

            float baseAngle = Mathf.Atan2(normal.y, normal.x) * Mathf.Rad2Deg;
            float spreadAngle = (baseAngle + Random.Range(-55f, 55f)) * Mathf.Deg2Rad;
            float speed = Random.Range(2.5f, 5.5f);
            Vector2 vel = new Vector2(Mathf.Cos(spreadAngle), Mathf.Sin(spreadAngle)) * speed;
            float life = Random.Range(0.18f, 0.32f);

            // Orient spark along velocity
            float sparkAngle = Mathf.Atan2(vel.y, vel.x) * Mathf.Rad2Deg;
            sparkGo.transform.rotation = Quaternion.Euler(0, 0, sparkAngle);

            StartCoroutine(AnimateSparkleRoutine(sparkGo, sr, vel, life));
        }

        SpawnDustPuff(hitPos, 2, normal * 1.5f);
    }

    public void PlayProceduralClink(Vector3 pos, float volume = 0.4f)
    {
        InitProceduralAssets();
        if (proceduralClinkSound == null) return;

        GameObject audioGo = new GameObject("CasingClinkSFX");
        audioGo.transform.position = pos;
        AudioSource src = audioGo.AddComponent<AudioSource>();
        src.clip = proceduralClinkSound;
        src.pitch = Random.Range(0.92f, 1.15f);
        src.volume = volume;
        src.Play();
        Destroy(audioGo, proceduralClinkSound.length + 0.1f);
    }

    /// <summary>
    /// Plays a cartoon-style slip whoosh/screech sound when stepping on a hazardous puddle.
    /// </summary>
    public void PlayProceduralSlip(Vector3 pos, float volume = 0.55f)
    {
        InitProceduralAssets();
        if (proceduralSlipSound == null) return;

        GameObject audioGo = new GameObject("PuddleSlipSFX");
        audioGo.transform.position = pos;
        AudioSource src = audioGo.AddComponent<AudioSource>();
        src.clip = proceduralSlipSound;
        src.pitch = Random.Range(0.95f, 1.12f);
        src.volume = volume;
        src.Play();
        Destroy(audioGo, proceduralSlipSound.length + 0.1f);
    }

    /// <summary>
    /// Spawns a burst of splash droplets at the puddle position when stepped on.
    /// </summary>
    public void SpawnPuddleSplash(Vector3 pos, Color liquidColor, int count = 4)
    {
        SpawnGroundImpactSplash(pos, liquidColor, count);
    }

    private AudioClip GenerateProceduralSlipSound()
    {
        int sampleRate = 44100;
        float duration = 0.16f;
        int sampleCount = Mathf.RoundToInt(sampleRate * duration);
        float[] samples = new float[sampleCount];

        for (int i = 0; i < sampleCount; i++)
        {
            float t = (float)i / sampleRate;
            float progress = t / duration;
            // Upward frequency sweep (420Hz -> 880Hz) + fast pitch glide
            float freq = Mathf.Lerp(420f, 880f, progress);
            float envelope = Mathf.Sin(progress * Mathf.PI); // Smooth attack and release
            float sine = Mathf.Sin(2f * Mathf.PI * freq * t);
            float mod = Mathf.Sin(2f * Mathf.PI * 28f * t) * 0.25f; // Slight cartoon vibrato/warble
            samples[i] = (sine + mod) * envelope * 0.4f;
        }

        AudioClip clip = AudioClip.Create("ProceduralSlip", sampleCount, 1, sampleRate, false);
        clip.SetData(samples, 0);
        return clip;
    }

    private Sprite GeneratePixelDustSprite()
    {
        Texture2D tex = new Texture2D(5, 5);
        tex.filterMode = FilterMode.Point;
        Color dustCol = Color.white;

        for (int y = 0; y < 5; y++)
        {
            for (int x = 0; x < 5; x++)
            {
                // Soft circle mask
                float d = Vector2.Distance(new Vector2(x, y), new Vector2(2f, 2f));
                tex.SetPixel(x, y, d <= 2.1f ? dustCol : Color.clear);
            }
        }
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, 5, 5), new Vector2(0.5f, 0.5f), 16f);
    }

    private Sprite GeneratePixelSweatSprite()
    {
        Texture2D tex = new Texture2D(3, 5);
        tex.filterMode = FilterMode.Point;
        Color blue = new Color(0.35f, 0.85f, 1f, 1f);
        Color white = Color.white;

        for (int y = 0; y < 5; y++)
        {
            for (int x = 0; x < 3; x++)
            {
                tex.SetPixel(x, y, Color.clear);
            }
        }
        // Teardrop shape
        tex.SetPixel(1, 4, white);
        tex.SetPixel(1, 3, blue);
        tex.SetPixel(0, 2, blue);
        tex.SetPixel(1, 2, white);
        tex.SetPixel(2, 2, blue);
        tex.SetPixel(0, 1, blue);
        tex.SetPixel(1, 1, blue);
        tex.SetPixel(2, 1, blue);
        tex.SetPixel(1, 0, blue);

        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, 3, 5), new Vector2(0.5f, 0.5f), 16f);
    }

    private Sprite GetOrCreateDropletSprite()
    {
        if (proceduralDropletSprite == null)
        {
            Texture2D tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            tex.filterMode = FilterMode.Point;
            tex.SetPixel(0, 0, Color.white);
            tex.SetPixel(1, 0, Color.white);
            tex.SetPixel(0, 1, Color.white);
            tex.SetPixel(1, 1, Color.white);
            tex.Apply();
            proceduralDropletSprite = Sprite.Create(tex, new Rect(0, 0, 2, 2), new Vector2(0.5f, 0.5f), 16f);
        }
        return proceduralDropletSprite;
    }

    private Sprite GeneratePixelStainSprite()
    {
        Texture2D tex = new Texture2D(12, 6);
        tex.filterMode = FilterMode.Point;
        Color col = Color.white;

        for (int y = 0; y < 6; y++)
        {
            for (int x = 0; x < 12; x++)
            {
                float dx = (x - 5.5f) / 5.5f;
                float dy = (y - 2.5f) / 2.5f;
                float distSq = (dx * dx) + (dy * dy);
                tex.SetPixel(x, y, distSq <= 1.0f ? col : Color.clear);
            }
        }
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, 12, 6), new Vector2(0.5f, 0.5f), 16f);
    }

    private AudioClip GenerateMetallicClink(float freq, float duration)
    {
        int sampleRate = 44100;
        int sampleCount = Mathf.RoundToInt(sampleRate * duration);
        float[] samples = new float[sampleCount];

        for (int i = 0; i < sampleCount; i++)
        {
            float t = (float)i / sampleRate;
            float envelope = Mathf.Exp(-t * 45.0f); // Fast metallic ping
            float sine1 = Mathf.Sin(2f * Mathf.PI * freq * t);
            float sine2 = Mathf.Sin(2f * Mathf.PI * freq * 1.85f * t) * 0.45f;
            samples[i] = (sine1 + sine2) * envelope * 0.35f;
        }

        AudioClip clip = AudioClip.Create("MetallicClink", sampleCount, 1, sampleRate, false);
        clip.SetData(samples, 0);
        return clip;
    }
}
