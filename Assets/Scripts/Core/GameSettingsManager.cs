using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Persists and applies player Display Mode, Resolution (16:9 presets),
/// and Screen Shake settings via PlayerPrefs across MainMenu and GameScene.
/// </summary>
public static class GameSettingsManager
{
    private const string ScreenShakePrefKey = "Settings_ScreenShake";
    private const string DisplayModePrefKey = "Settings_DisplayMode";
    private const string ResWidthPrefKey = "Settings_ResWidth";
    private const string ResHeightPrefKey = "Settings_ResHeight";

    private static readonly Vector2Int[] Preset16x9Resolutions =
    {
        new Vector2Int(1280, 720),
        new Vector2Int(1600, 900),
        new Vector2Int(1920, 1080),
        new Vector2Int(2560, 1440)
    };

    private static bool initialized;
    private static bool screenShakeEnabled = true;
    private static int displayModeIndex = 1; // 0: Fullscreen, 1: Borderless, 2: Windowed
    private static Vector2Int currentResolution = new Vector2Int(1920, 1080);

    public static event Action OnSettingsChanged;

    public static bool ScreenShakeEnabled
    {
        get
        {
            EnsureInitialized();
            return screenShakeEnabled;
        }
    }

    public static int DisplayModeIndex
    {
        get
        {
            EnsureInitialized();
            return displayModeIndex;
        }
    }

    public static FullScreenMode CurrentFullScreenMode
    {
        get
        {
            EnsureInitialized();
            switch (displayModeIndex)
            {
                case 1: return FullScreenMode.FullScreenWindow;
                case 2: return FullScreenMode.Windowed;
                default: return FullScreenMode.ExclusiveFullScreen;
            }
        }
    }

    public static Vector2Int CurrentResolution
    {
        get
        {
            EnsureInitialized();
            return currentResolution;
        }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void InitOnLoad()
    {
        initialized = false;
        EnsureInitialized();
#if !UNITY_EDITOR
        ApplyDisplaySettings();
#endif
    }

    public static void EnsureInitialized()
    {
        if (initialized) return;
        initialized = true;

        screenShakeEnabled = PlayerPrefs.GetInt(ScreenShakePrefKey, 1) != 0;
        displayModeIndex = Mathf.Clamp(PlayerPrefs.GetInt(DisplayModePrefKey, 1), 0, 2);

        List<Vector2Int> available = GetAvailableResolutions();
        int savedW = PlayerPrefs.GetInt(ResWidthPrefKey, 0);
        int savedH = PlayerPrefs.GetInt(ResHeightPrefKey, 0);
        Vector2Int saved = new Vector2Int(savedW, savedH);

        if (savedW > 0 && savedH > 0 && available.Contains(saved))
        {
            currentResolution = saved;
        }
        else if (available.Count > 0)
        {
            currentResolution = available[available.Count - 1];
        }
        else
        {
            currentResolution = new Vector2Int(1920, 1080);
        }
    }

    public static List<Vector2Int> GetAvailableResolutions()
    {
        int maxW = Display.main != null && Display.main.systemWidth > 0
            ? Display.main.systemWidth
            : Screen.currentResolution.width;
        int maxH = Display.main != null && Display.main.systemHeight > 0
            ? Display.main.systemHeight
            : Screen.currentResolution.height;

        if (maxW <= 0 || maxH <= 0)
        {
            maxW = 1920;
            maxH = 1080;
        }

        var result = new List<Vector2Int>(Preset16x9Resolutions.Length);
        for (int i = 0; i < Preset16x9Resolutions.Length; i++)
        {
            Vector2Int res = Preset16x9Resolutions[i];
            if (res.x <= maxW && res.y <= maxH)
            {
                result.Add(res);
            }
        }

        if (result.Count == 0)
        {
            result.Add(new Vector2Int(maxW, maxH));
        }

        return result;
    }

    public static void ToggleScreenShake()
    {
        EnsureInitialized();
        screenShakeEnabled = !screenShakeEnabled;
        PlayerPrefs.SetInt(ScreenShakePrefKey, screenShakeEnabled ? 1 : 0);
        PlayerPrefs.Save();
        OnSettingsChanged?.Invoke();
    }

    public static void CycleDisplayMode()
    {
        EnsureInitialized();
        displayModeIndex = (displayModeIndex + 1) % 3;
        PlayerPrefs.SetInt(DisplayModePrefKey, displayModeIndex);
        PlayerPrefs.Save();
        ApplyDisplaySettings();
        OnSettingsChanged?.Invoke();
    }

    public static void CycleResolution()
    {
        EnsureInitialized();
        List<Vector2Int> available = GetAvailableResolutions();
        if (available.Count == 0) return;

        int index = available.IndexOf(currentResolution);
        int nextIndex = index < 0 ? available.Count - 1 : (index + 1) % available.Count;
        currentResolution = available[nextIndex];

        PlayerPrefs.SetInt(ResWidthPrefKey, currentResolution.x);
        PlayerPrefs.SetInt(ResHeightPrefKey, currentResolution.y);
        PlayerPrefs.Save();
        ApplyDisplaySettings();
        OnSettingsChanged?.Invoke();
    }

    public static void ApplyDisplaySettings()
    {
        EnsureInitialized();
        Screen.SetResolution(currentResolution.x, currentResolution.y, CurrentFullScreenMode);
    }

    public static string GetDisplayModeKey()
    {
        switch (DisplayModeIndex)
        {
            case 1: return "settings.display.borderless";
            case 2: return "settings.display.windowed";
            default: return "settings.display.fullscreen";
        }
    }

    public static string GetDisplayModeFallback()
    {
        switch (DisplayModeIndex)
        {
            case 1: return "Borderless";
            case 2: return "Windowed";
            default: return "Fullscreen";
        }
    }
}
