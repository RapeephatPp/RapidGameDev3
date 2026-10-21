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

    // Cached procedural assets
    private Sprite proceduralStarSprite;
    private AudioClip proceduralServeChime;
    private AudioClip proceduralPyramidChime;
    private AudioClip proceduralCounterThunk;
    private bool proceduralAssetsReady = false;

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

    private void InitProceduralAssets()
    {
        if (proceduralAssetsReady) return;

        proceduralStarSprite = GeneratePixelStarSprite();
        proceduralServeChime = GenerateProceduralChime(587.33f, 880.00f, 0.22f); // D5 -> A5 upbeat chime
        proceduralPyramidChime = GenerateProceduralFanfare();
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
}
