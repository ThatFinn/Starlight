namespace Starlight.Utils;

/// <summary>
/// Colors as hex codes and as hue, saturation and brightness
/// </summary>
public static class ColorEUtil
{
    /// <summary>
    /// The color as RRGGBB, without a #
    /// </summary>
    public static string ToHex(this Color color)
    {
        Color32 bytes = color;
        return $"{bytes.r:X2}{bytes.g:X2}{bytes.b:X2}";
    }

    /// <summary>
    /// Reads RGB, RRGGBB or RRGGBBAA, with or without a #
    /// </summary>
    public static bool TryParseHex(string text, out Color color)
    {
        color = Color.white;
        if (string.IsNullOrWhiteSpace(text)) return false;

        text = text.Trim().TrimStart('#');
        if (text.Length == 3) text = $"{text[0]}{text[0]}{text[1]}{text[1]}{text[2]}{text[2]}";
        if (text.Length == 6) text += "FF";
        if (text.Length != 8) return false;

        if (!uint.TryParse(text, System.Globalization.NumberStyles.AllowHexSpecifier, System.Globalization.CultureInfo.InvariantCulture, out var value)) return false;

        color = new Color32((byte)(value >> 24), (byte)(value >> 16), (byte)(value >> 8), (byte)value);
        return true;
    }

    /// <summary>
    /// Hue, saturation and brightness to a color, each from 0 to 1
    /// </summary>
    public static Color FromHsv(float hue, float saturation, float brightness)
    {
        var sector = Mathf.Repeat(hue, 1f) * 6f;
        var strong = brightness * saturation;
        var middle = strong * (1f - Mathf.Abs(sector % 2f - 1f));
        var rest = brightness - strong;

        var (r, g, b) = (int)sector switch
        {
            0 => (strong, middle, 0f),
            1 => (middle, strong, 0f),
            2 => (0f, strong, middle),
            3 => (0f, middle, strong),
            4 => (middle, 0f, strong),
            _ => (strong, 0f, middle)
        };

        return new Color(r + rest, g + rest, b + rest, 1f);
    }

    /// <summary>
    /// A color as hue, saturation and brightness, each from 0 to 1
    /// </summary>
    public static (float Hue, float Saturation, float Brightness) ToHsv(this Color color)
    {
        var most = Mathf.Max(color.r, Mathf.Max(color.g, color.b));
        var least = Mathf.Min(color.r, Mathf.Min(color.g, color.b));
        var range = most - least;

        if (range <= 0.0001f) return (0f, 0f, most);

        float sector;
        if (most <= color.r) sector = (color.g - color.b) / range;
        else if (most <= color.g) sector = 2f + (color.b - color.r) / range;
        else sector = 4f + (color.r - color.g) / range;

        return (Mathf.Repeat(sector / 6f, 1f), range / most, most);
    }
}