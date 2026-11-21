using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Centralized Unity InputSystem polling helper for UI screens and modals.
/// Tracks same-frame Escape consumption so closing a modal never falls through to PauseMenu.
/// </summary>
public static class UIInput
{
    private static int lastEscapeConsumedFrame = -1;

    public static void ConsumeEscape()
    {
        lastEscapeConsumedFrame = Time.frameCount;
    }

    public static bool IsEscapeConsumedThisFrame => lastEscapeConsumedFrame == Time.frameCount;

    public static bool EscapePressed()
    {
        return Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame;
    }

    public static bool KeyPressed(Key key)
    {
        return Keyboard.current != null && key != Key.None && Keyboard.current[key].wasPressedThisFrame;
    }

    public static bool LeftClickPressed()
    {
        return Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame;
    }

    public static bool RightClickPressed()
    {
        return Mouse.current != null && Mouse.current.rightButton.wasPressedThisFrame;
    }

    public static bool ConfirmPressed(bool includeE = true, bool includeSpace = true)
    {
        Keyboard kb = Keyboard.current;
        if (kb == null) return false;

        if (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame) return true;
        if (includeSpace && kb.spaceKey.wasPressedThisFrame) return true;
        if (includeE && kb.eKey.wasPressedThisFrame) return true;
        return false;
    }

    public static bool CancelPressed(bool includeRightClick = false, bool includeBackspace = true)
    {
        if (EscapePressed()) return true;
        if (includeBackspace && KeyPressed(Key.Backspace)) return true;
        if (includeRightClick && RightClickPressed()) return true;
        return false;
    }
}
