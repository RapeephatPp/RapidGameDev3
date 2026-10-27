using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// ระบบ Fade หน้าจอดำสำหรับเปลี่ยนฉากและวาร์ปตำแหน่ง
/// มีระบบ Auto-Enable ป้องกันการลืมเปิดใช้งานใน Inspector ทั้งระดับ Component และ GameObject
/// </summary>
public class SceneFader : MonoBehaviour
{
    private static SceneFader _instance;
    public static SceneFader Instance
    {
        get
        {
            if (_instance == null)
            {
                // ค้นหา SceneFader ในฉาก แม้ว่า GameObject จะถูกปิด (Inactive) ไว้ก็ตาม
                _instance = Object.FindAnyObjectByType<SceneFader>(FindObjectsInactive.Include);
                if (_instance != null)
                {
                    _instance.ActivateAndEnable();
                }
                else
                {
                    // หากไม่มีอยู่ในฉากเลย จะสร้างขึ้นมาให้อัตโนมัติทันที
                    _instance = CreateProceduralFader();
                }
            }
            return _instance;
        }
        private set => _instance = value;
    }

    [Header("Fade Settings")]
    [SerializeField] private CanvasGroup canvasGroup;
    [SerializeField] private float defaultDuration = 0.4f;

    private bool isFading = false;
    private Coroutine activeFadeRoutine;

    public bool IsFading => isFading;

    /// <summary>
    /// ทำงานอัตโนมัติทันทีที่เริ่มรันเกม ค้นหาและปลุก SceneFader ให้พร้อมใช้งานเสมอ
    /// </summary>
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void AutoEnsureOnStart()
    {
        if (_instance == null)
        {
            var fader = Object.FindAnyObjectByType<SceneFader>(FindObjectsInactive.Include);
            if (fader != null)
            {
                fader.ActivateAndEnable();
            }
        }
        else
        {
            _instance.ActivateAndEnable();
        }
    }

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

        DontDestroyOnLoad(gameObject);
        ActivateAndEnable();
    }

    private void OnDestroy()
    {
        if (_instance == this)
        {
            _instance = null;
        }
    }

    private void Start()
    {
        // หากเปิดเกมมาแล้วจอเป็นสีดำ ให้ค่อยๆ Fade สว่างขึ้นอัตโนมัติ
        if (canvasGroup != null && canvasGroup.alpha > 0f)
        {
            StartCoroutine(FadeInOnStartRoutine());
        }
    }

    /// <summary>
    /// ปลุก GameObject, Component, และ Canvas ที่เกี่ยวข้องทั้งหมดให้ Active
    /// </summary>
    public void ActivateAndEnable()
    {
        // 1. ไล่เปิด GameObject ตั้งแต่ระดับแม่ลงมาถึงตัวเอง
        Transform curr = transform;
        while (curr != null)
        {
            if (!curr.gameObject.activeSelf)
            {
                curr.gameObject.SetActive(true);
            }
            curr = curr.parent;
        }

        // 2. บังคับเปิด Component ตัวเอง
        this.enabled = true;

        // 3. ตรวจสอบและเปิด Canvas / CanvasGroup
        EnsureCanvasComponents();
    }

    private void EnsureCanvasComponents()
    {
        if (canvasGroup == null)
        {
            canvasGroup = GetComponent<CanvasGroup>() ?? GetComponentInChildren<CanvasGroup>(true);
            if (canvasGroup == null)
            {
                canvasGroup = gameObject.AddComponent<CanvasGroup>();
            }
        }

        if (canvasGroup != null)
        {
            if (!canvasGroup.gameObject.activeSelf)
            {
                canvasGroup.gameObject.SetActive(true);
            }

            Canvas canvas = canvasGroup.GetComponentInParent<Canvas>(true);
            if (canvas != null)
            {
                if (!canvas.gameObject.activeSelf)
                {
                    canvas.gameObject.SetActive(true);
                }
                canvas.enabled = true;
            }
        }
    }

    private IEnumerator FadeInOnStartRoutine()
    {
        isFading = true;
        float startAlpha = canvasGroup != null ? canvasGroup.alpha : 1f;
        yield return Fade(startAlpha, 0f, defaultDuration);
        isFading = false;
        activeFadeRoutine = null;
    }

    public void FadeToScene(string sceneName, float duration = -1f)
    {
        ActivateAndEnable();
        if (duration <= 0f) duration = defaultDuration;

        if (activeFadeRoutine != null)
        {
            StopCoroutine(activeFadeRoutine);
            activeFadeRoutine = null;
        }

        activeFadeRoutine = StartCoroutine(FadeToSceneRoutine(sceneName, duration));
    }

    public void FadeAndExecute(System.Action midAction, float duration = 0.35f)
    {
        ActivateAndEnable();
        if (duration <= 0f) duration = defaultDuration;

        if (activeFadeRoutine != null)
        {
            StopCoroutine(activeFadeRoutine);
            activeFadeRoutine = null;
        }

        activeFadeRoutine = StartCoroutine(FadeAndExecuteRoutine(midAction, duration));
    }

    private IEnumerator FadeAndExecuteRoutine(System.Action midAction, float duration)
    {
        isFading = true;
        float startAlpha = canvasGroup != null ? canvasGroup.alpha : 0f;
        yield return Fade(startAlpha, 1f, duration);

        try
        {
            midAction?.Invoke();
        }
        catch (System.Exception ex)
        {
            Debug.LogError($"[SceneFader] Exception in midAction: {ex}");
        }

        yield return new WaitForSecondsRealtime(0.08f);
        yield return Fade(1f, 0f, duration);
        isFading = false;
        activeFadeRoutine = null;
    }

    private IEnumerator FadeToSceneRoutine(string sceneName, float duration)
    {
        isFading = true;
        float startAlpha = canvasGroup != null ? canvasGroup.alpha : 0f;
        yield return Fade(startAlpha, 1f, duration);

        Time.timeScale = 1f;
        AsyncOperation op = SceneManager.LoadSceneAsync(sceneName);
        op.allowSceneActivation = false;

        while (op.progress < 0.9f)
            yield return null;

        op.allowSceneActivation = true;
        yield return null;

        yield return Fade(1f, 0f, duration);
        isFading = false;
        activeFadeRoutine = null;
    }

    private IEnumerator Fade(float from, float to, float duration)
    {
        if (canvasGroup == null) yield break;

        canvasGroup.blocksRaycasts = true;
        float t = 0f;
        canvasGroup.alpha = from;

        while (t < duration)
        {
            t += Time.unscaledDeltaTime;
            canvasGroup.alpha = Mathf.Lerp(from, to, t / duration);
            yield return null;
        }

        canvasGroup.alpha = to;
        canvasGroup.blocksRaycasts = (to > 0.01f);
    }

    /// <summary>
    /// สร้าง UI Fader สำรองฉุกเฉินขึ้นมาอัตโนมัติหากในฉากไม่มี Prefab
    /// </summary>
    private static SceneFader CreateProceduralFader()
    {
        GameObject faderObj = new GameObject("SceneFader_AutoGenerated");
        Canvas canvas = faderObj.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 999;

        faderObj.AddComponent<CanvasScaler>();

        CanvasGroup cg = faderObj.AddComponent<CanvasGroup>();
        cg.alpha = 0f;
        cg.blocksRaycasts = false;

        GameObject blackPanel = new GameObject("BlackImage", typeof(RectTransform), typeof(Image));
        blackPanel.transform.SetParent(faderObj.transform, false);
        RectTransform rt = blackPanel.GetComponent<RectTransform>();
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.sizeDelta = Vector2.zero;

        Image img = blackPanel.GetComponent<Image>();
        img.color = Color.black;
        img.raycastTarget = false;

        SceneFader fader = faderObj.AddComponent<SceneFader>();
        fader.canvasGroup = cg;
        fader.ActivateAndEnable();
        return fader;
    }

#if UNITY_EDITOR
    private void OnValidate()
    {
        if (canvasGroup == null)
        {
            canvasGroup = GetComponent<CanvasGroup>() ?? GetComponentInChildren<CanvasGroup>(true);
        }
    }
#endif
}