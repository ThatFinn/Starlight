using Il2CppMonomiPark.SlimeRancher.Platform.Steam;
using Il2CppSteamworks;
using Il2CppTMPro;

namespace Starlight.Utils;

internal static class SteamEUtil
{
    /// <summary>
    /// Whether the game's Steam context started
    /// </summary>
    internal static bool IsStarted()
    {
        try
        {
            var steam = systemContext?.PlatformContext?.TryCast<SteamContext>();

            return steam != null && steam.m_bInitialized;
        }
        catch
        {
            return false;
        }
    }

    /// <summary>
    /// Whether the game runs on a platform other than Steam
    /// </summary>
    internal static bool IsOtherPlatform()
    {
        try
        {
            return systemContext?.PlatformContext?.TryCast<SteamContext>() == null;
        }
        catch
        {
            return true;
        }
    }

    /// <summary>
    /// Opens Steam's floating keyboard over a text field, for controller type support
    /// </summary>
    /// <remarks>
    /// Steam only shows it in Big Picture and on the Steam Deck
    /// ((steam://open/keyboard) works but is not nice to work with)
    /// </remarks>
    internal static bool OpenKeyboard(TMP_InputField field)
    {
        if (!IsStarted() || !field) return false;

        try
        {
            var rect = ScreenRect(field.GetComponent<RectTransform>());

            return SteamUtils.ShowFloatingGamepadTextInput(KeyboardMode(field),
                Mathf.RoundToInt(rect.x), Mathf.RoundToInt(rect.y), Mathf.RoundToInt(rect.width), Mathf.RoundToInt(rect.height));
        }
        catch (Exception e)
        {
            LogError(e);
            return false;
        }
    }

    internal static void CloseKeyboard()
    {
        if (!IsStarted()) return;

        try { SteamUtils.DismissFloatingGamepadTextInput(); }
        catch (Exception e) { LogError(e); }
    }

    private static EFloatingGamepadTextInputMode KeyboardMode(TMP_InputField field) => field.contentType switch
    {
        TMP_InputField.ContentType.IntegerNumber or TMP_InputField.ContentType.DecimalNumber => EFloatingGamepadTextInputMode.k_EFloatingGamepadTextInputModeModeNumeric,
        TMP_InputField.ContentType.EmailAddress => EFloatingGamepadTextInputMode.k_EFloatingGamepadTextInputModeModeEmail,
        _ when field.lineType != TMP_InputField.LineType.SingleLine => EFloatingGamepadTextInputMode.k_EFloatingGamepadTextInputModeModeMultipleLines,
        _ => EFloatingGamepadTextInputMode.k_EFloatingGamepadTextInputModeModeSingleLine
    };

    private static Rect ScreenRect(RectTransform rect)
    {
        var corners = new Il2CppInterop.Runtime.InteropTypes.Arrays.Il2CppStructArray<Vector3>(4);
        var canvas = rect.GetComponentInParent<Canvas>();
        var camera = canvas && canvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.worldCamera : null;

        rect.GetWorldCorners(corners);

        var min = RectTransformUtility.WorldToScreenPoint(camera, corners[0]);
        var max = RectTransformUtility.WorldToScreenPoint(camera, corners[2]);

        return new Rect(min.x, Screen.height - max.y, max.x - min.x, max.y - min.y);
    }
}