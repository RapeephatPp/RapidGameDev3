using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// ระบบ Fade เปลี่ยนฉากและวาร์ปตำแหน่งด้วย Shader สไตล์ Pixel Art
/// รองรับทั้ง Pixelated Circle Iris Wipe (ซูมเข้า-ออกหาตำแหน่งผู้เล่น) และ Retro Diamond Grid Wipe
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
                _instance = Object.FindAnyObjectByType<SceneFader>(FindObjectsInactive.Include);
                if (_instance != null)
                {
                    _instance.ActivateAndEnable();
                }
                else
                {
                    _instance = CreateProceduralFader();
                }
            }
            return _instance;
        }
        private set => _instance = value;
    }

    [Header("Fade Settings")]
    [SerializeField] private CanvasGroup canvasGroup;
    [SerializeField] private float defaultDuration = 0.42f;

    private Image fadeImage;
    private Material runtimeTransitionMat;
    private float currentProgress = 0f;

    private bool isFading = false;
    private Coroutine activeFadeRoutine;

    public bool IsFading => isFading;

    private static readonly int ProgressPropId = Shader.PropertyToID("_Progress");
    private static readonly int ModePropId = Shader.PropertyToID("_TransitionMode");
    private static readonly int FocusCenterPropId = Shader.PropertyToID("_FocusCenter");
    private static readonly int AspectRatioPropId = Shader.PropertyToID("_AspectRatio");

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
        if (runtimeTransitionMat != null)
        {
            Destroy(runtimeTransitionMat);
        }
        if (_instance == this)
        {
            _instance = null;
        }
    }

    private void Start()
    {
        if (canvasGroup != null && canvasGroup.alpha > 0f)
        {
            currentProgress = 1f;
            StartCoroutine(FadeInOnStartRoutine());
        }
    }

    public void ActivateAndEnable()
    {
        Transform curr = transform;
        while (curr != null)
        {
            if (!curr.gameObject.activeSelf)
            {
                curr.gameObject.SetActive(true);
            }
            curr = curr.parent;
        }

        this.enabled = true;
        EnsureCanvasComponents();
        EnsureTransitionMaterial();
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

        if (fadeImage == null)
        {
            fadeImage = GetComponentInChildren<Image>(true);
        }
    }

    private void EnsureTransitionMaterial()
    {
        if (fadeImage == null) return;
        if (runtimeTransitionMat == null)
        {
            Shader sh = Shader.Find("Custom/UIPixelTransition");
            if (sh != null)
            {
                runtimeTransitionMat = new Material(sh);
                runtimeTransitionMat.name = "UIPixelTransition_Runtime";
                fadeImage.color = Color.white;
                fadeImage.material = runtimeTransitionMat;
                ApplyTransitionState(currentProgress, 0f, new Vector2(0.5f, 0.5f));
            }
        }
    }

    private Vector2 GetPlayerViewportCenter()
    {
        Camera cam = Camera.main;
        if (cam == null) return new Vector2(0.5f, 0.5f);

        PlayerMovement player = Object.FindAnyObjectByType<PlayerMovement>();
        if (player != null)
        {
            Vector3 vp = cam.WorldToViewportPoint(player.transform.position + Vector3.up * 0.35f);
            if (vp.z > 0f)
            {
                return new Vector2(Mathf.Clamp(vp.x, 0.1f, 0.9f), Mathf.Clamp(vp.y, 0.1f, 0.9f));
            }
        }
        return new Vector2(0.5f, 0.5f);
    }

    private void ApplyTransitionState(float progress, float mode, Vector2 focusCenter)
    {
        currentProgress = Mathf.Clamp01(progress);

        if (runtimeTransitionMat != null)
        {
            if (canvasGroup != null)
            {
                canvasGroup.alpha = currentProgress > 0.001f ? 1f : 0f;
                canvasGroup.blocksRaycasts = currentProgress > 0.01f;
            }

            float aspect = Screen.height > 0 ? (float)Screen.width / Screen.height : 1.777f;
            runtimeTransitionMat.SetFloat(ProgressPropId, currentProgress);
            runtimeTransitionMat.SetFloat(ModePropId, mode);
            runtimeTransitionMat.SetVector(FocusCenterPropId, new Vector4(focusCenter.x, focusCenter.y, 0f, 0f));
            runtimeTransitionMat.SetFloat(AspectRatioPropId, aspect);
        }
        else if (canvasGroup != null)
        {
            canvasGroup.alpha = currentProgress;
            canvasGroup.blocksRaycasts = currentProgress > 0.01f;
        }
    }

    private IEnumerator FadeInOnStartRoutine()
    {
        isFading = true;
        yield return Fade(1f, 0f, defaultDuration, 1f, new Vector2(0.5f, 0.5f));
        isFading = false;
        activeFadeRoutine = null;
    }

    public void FadeToScene(string sceneName, float duration = -1f, System.Action onSceneBlack = null)
    {
        ActivateAndEnable();
        if (duration <= 0f) duration = defaultDuration;

        if (activeFadeRoutine != null)
        {
            StopCoroutine(activeFadeRoutine);
            activeFadeRoutine = null;
        }

        activeFadeRoutine = StartCoroutine(FadeToSceneRoutine(sceneName, duration, onSceneBlack));
    }

    public void FadeAndExecute(System.Action midAction, float duration = 0.35f, float mode = 6f)
    {
        ActivateAndEnable();
        if (duration <= 0f) duration = defaultDuration;

        if (activeFadeRoutine != null)
        {
            StopCoroutine(activeFadeRoutine);
            activeFadeRoutine = null;
        }

        activeFadeRoutine = StartCoroutine(FadeAndExecuteRoutine(midAction, duration, mode));
    }

    private IEnumerator FadeAndExecuteRoutine(System.Action midAction, float duration, float mode)
    {
        isFading = true;
        Vector2 startFocus = mode < 0.5f ? GetPlayerViewportCenter() : new Vector2(0.5f, 0.5f);
        yield return Fade(currentProgress, 1f, duration, mode, startFocus);

        try
        {
            midAction?.Invoke();
        }
        catch (System.Exception ex)
        {
            Debug.LogError($"[SceneFader] Exception in midAction: {ex}");
        }

        yield return new WaitForSecondsRealtime(0.08f);
        Vector2 endFocus = mode < 0.5f ? GetPlayerViewportCenter() : new Vector2(0.5f, 0.5f);
        yield return Fade(1f, 0f, duration, mode, endFocus);
        isFading = false;
        activeFadeRoutine = null;
    }

    private IEnumerator FadeToSceneRoutine(string sceneName, float duration, System.Action onSceneBlack)
    {
        isFading = true;
        // Mode 1: Retro Diamond Grid Wipe for full scene transitions
        yield return Fade(currentProgress, 1f, duration, 1f, new Vector2(0.5f, 0.5f));

        if (onSceneBlack != null)
        {
            try
            {
                onSceneBlack.Invoke();
            }
            catch (System.Exception ex)
            {
                Debug.LogError($"[SceneFader] Exception in onSceneBlack: {ex}");
            }
        }

        Time.timeScale = 1f;
        AsyncOperation op = SceneManager.LoadSceneAsync(sceneName);
        op.allowSceneActivation = false;

        while (op.progress < 0.9f)
            yield return null;

        op.allowSceneActivation = true;
        while (!op.isDone)
            yield return null;

        // Let the destination scene run Start() and initial render behind the black curtain
        yield return null;
        yield return null;

        yield return Fade(1f, 0f, duration, 1f, new Vector2(0.5f, 0.5f));
        isFading = false;
        activeFadeRoutine = null;
    }

    private IEnumerator Fade(float from, float to, float duration, float mode = 0f, Vector2? focus = null)
    {
        EnsureTransitionMaterial();
        Vector2 center = focus ?? new Vector2(0.5f, 0.5f);

        float t = 0f;
        ApplyTransitionState(from, mode, center);
        yield return null;

        while (t < duration)
        {
            t += Mathf.Min(Time.unscaledDeltaTime, 0.033f);
            float norm = Mathf.Clamp01(t / Mathf.Max(0.01f, duration));
            float smooth = norm * norm * (3f - 2f * norm);
            ApplyTransitionState(Mathf.Lerp(from, to, smooth), mode, center);
            yield return null;
        }

        ApplyTransitionState(to, mode, center);
    }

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
        img.color = Color.white;
        img.raycastTarget = false;

        SceneFader fader = faderObj.AddComponent<SceneFader>();
        fader.canvasGroup = cg;
        fader.fadeImage = img;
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
