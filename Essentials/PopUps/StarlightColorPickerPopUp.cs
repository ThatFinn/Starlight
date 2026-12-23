using System;
using Il2CppInterop.Runtime.Attributes;
using Il2CppTMPro;
using Starlight.Enums;
using Starlight.Managers;
using Starlight.Storage;
using Starlight.UI;
using Starlight.UI.Blueprints;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Starlight.Popups;

/// <summary>
/// A color picker popup module
/// </summary>
[InjectIntoIL]
public sealed class StarlightColorPickerPopUp : StarlightPopUp
{
    private const int SquareSize = 48;
    private const int StripSize = 96;

    private static readonly string[] Swatches =
    [
        "FFFFFF", "FF5C5C", "FF9F45", "FFE066", "7BD88F",
        "4DD0E1", "5C9DFF", "A78BFA", "FF7EC8", "9E9E9E"
    ];

    private enum Dragged
    {
        Nothing,
        Square,
        Strip
    }

    private Action<Color> picked;
    private Action<Color> changed;
    private Action cancelled;

    private float hue;
    private float saturation;
    private float brightness;
    private Color started;

    private RectTransform rendered;
    private RectTransform square;
    private RectTransform strip;
    private RectTransform squareMark;
    private RectTransform stripMark;
    private Image preview;
    private Texture2D squareTexture;
    private Texture2D stripTexture;
    private Slider hueSlider;
    private Slider saturationSlider;
    private Slider brightnessSlider;
    private TMP_InputField hexField;

    private float shownHue = -1f;
    private bool showing;
    private Dragged dragged;

    /// <summary>
    /// Opens the color picker, in the theme of the open menu
    /// </summary>
    /// <param name="start"> The color to start with </param>
    /// <param name="onPicked"> Called with the color once the player is done </param>
    /// <param name="onChanged"> Called with every color selected on the way, and with the first one again if the player cancels </param>
    /// <param name="onCancelled"> Called if the player cancels </param>
    public static void Open(Color start, Action<Color> onPicked, Action<Color> onChanged = null, Action onCancelled = null)
        => Open(start, onPicked, MenuEUtil.isAnyMenuOpen ? MenuEUtil.GetOpenMenu().GetTheme() : StarlightMenuTheme.Starlight, onChanged, onCancelled);

    /// <summary>
    /// Opens the color picker
    /// </summary>
    public static void Open(Color start, Action<Color> onPicked, StarlightMenuTheme theme, Action<Color> onChanged = null, Action onCancelled = null)
        => OpenSelf(typeof(StarlightColorPickerPopUp), theme, [start, onPicked, onChanged, onCancelled]);

    public new static void PreAwake(GameObject obj, List<object> objects)
    {
        var picker = obj.AddComponent<StarlightColorPickerPopUp>();

        picker.started = (Color)objects[0];
        picker.picked = (Action<Color>)objects[1];
        picker.changed = (Action<Color>)objects[2];
        picker.cancelled = (Action)objects[3];

        (picker.hue, picker.saturation, picker.brightness) = picker.started.ToHsv();

        picker.ReloadFont();
    }

    [HideFromIl2Cpp]
    private PanelUIBlueprintV01 Blueprint()
    {
        squareTexture = NewTexture(SquareSize, SquareSize);
        stripTexture = NewTexture(1, StripSize);

        var inside = new List<UIBlueprint>
        {
            new PanelUIBlueprintV01
            {
                Name = "ColorSquare", Size = new Vector2(360, 360), Position = new Vector2(-315, 70),
                Color = UIColor.None, CustomColor = Color.white, Sprite = squareTexture.Texture2DToSprite(),
                Children = [Mark("SquareMark", new Vector2(22, 22), 11)]
            },
            new PanelUIBlueprintV01
            {
                Name = "ColorStrip", Size = new Vector2(44, 360), Position = new Vector2(-90, 70),
                Color = UIColor.None, CustomColor = Color.white, Sprite = stripTexture.Texture2DToSprite(),
                Children = [Mark("StripMark", new Vector2(56, 12), 5)]
            },
            new PanelUIBlueprintV01
            {
                Name = "ColorPreview", Size = new Vector2(170, 70), Position = new Vector2(60, 215),
                Color = UIColor.None, CustomColor = started, CornerRadius = 16
            },
            new TextUIBlueprintV01
            {
                Name = "ColorHexSign", TextContent = "#", DisableAutoTranslation = true, Size = new Vector2(40, 70), Position = new Vector2(175, 215),
                Alignment = TextAlignmentOptions.Center, FontSize = 32, Color = UIColor.TextGeneral
            },
            new InputUIBlueprintV01
            {
                Name = "ColorHex", Size = new Vector2(265, 70), Position = new Vector2(332.5f, 215),
                CornerRadius = 16, FontSize = 32, DefaultValue = started.ToHex(), PlaceHolderContent = "FFFFFF",
                DisablePlaceHolderAutoTranslation = true, OnValueChanged = HexTyped
            }
        };

        AddSlider(inside, "Hue", 130f, 360f, hue * 360f, value => Set(value / 360f, saturation, brightness));
        AddSlider(inside, "Saturation", 50f, 100f, saturation * 100f, value => Set(hue, value / 100f, brightness));
        AddSlider(inside, "Brightness", -30f, 100f, brightness * 100f, value => Set(hue, saturation, value / 100f));

        for (var i = 0; i < Swatches.Length; i++)
        {
            if (!ColorEUtil.TryParseHex(Swatches[i], out var color)) continue;

            inside.Add(new ButtonUIBlueprintV01
            {
                Name = "Swatch" + Swatches[i], Size = new Vector2(80, 56), Position = new Vector2((i - (Swatches.Length - 1) / 2f) * 96f, -170),
                CornerRadius = 16,
                OnClick = () => SetColor(color),
                Children = [new PanelUIBlueprintV01 { Name = "Color", Size = new Vector2(66, 42), Color = UIColor.None, CustomColor = color, CornerRadius = 12 }]
            });
        }

        inside.Add(TextButton("ColorOk", "OK", -170f, Done));
        inside.Add(TextButton("ColorCancel", "Cancel", 170f, OnCloseUIPressed));

        return new PanelUIBlueprintV01
        {
            Color = UIColor.Primary, CornerRadius = 60, Size = new Vector2(1080, 700),
            Children =
            [
                new PanelUIBlueprintV01 { Color = UIColor.Secondary, CornerRadius = 30, Size = new Vector2(1040, 660), Children = inside }
            ]
        };
    }

    [HideFromIl2Cpp]
    private static void AddSlider(List<UIBlueprint> inside, string name, float y, float most, float value, Action<float> moved)
    {
        inside.Add(new TextUIBlueprintV01
        {
            Name = name + "Label", TextContent = name, DisableAutoTranslation = true, Size = new Vector2(170, 60), Position = new Vector2(60, y),
            Alignment = TextAlignmentOptions.Left, FontSize = 26, Color = UIColor.TextGeneral
        });
        inside.Add(new SliderUIBlueprintV01
        {
            Name = name + "Slider", Size = new Vector2(300, 60), Position = new Vector2(315, y),
            MinValue = 0f, MaxValue = most, DefaultValue = Mathf.Round(value), onValueChanged = moved
        });
    }

    [HideFromIl2Cpp]
    private static ButtonUIBlueprintV01 TextButton(string name, string text, float x, Action click) => new()
    {
        Name = name, Size = new Vector2(300, 76), Position = new Vector2(x, -270), CornerRadius = 30, OnClick = click,
        Children = [new TextUIBlueprintV01 { TextContent = text, DisableAutoTranslation = true, Alignment = TextAlignmentOptions.Center, FontSize = 36 }]
    };

    [HideFromIl2Cpp]
    private static PanelUIBlueprintV01 Mark(string name, Vector2 size, int corner) => new()
    {
        Name = name, Size = size, Color = UIColor.None, CustomColor = Color.black, CornerRadius = corner,
        Children = [new PanelUIBlueprintV01 { Name = "Inner", Size = size - new Vector2(6, 6), Color = UIColor.None, CustomColor = Color.white, CornerRadius = Mathf.Max(1, corner - 3) }]
    };

    private static Texture2D NewTexture(int width, int height)
        => new(width, height, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };

    protected override void OnOpen()
    {
        var fontEnum = StarlightMenuFont.Native;
        try { fontEnum = StarlightSaveManager.data.fonts[MenuEUtil.GetOpenMenu().GetMenuIdentifier().saveKey]; } catch { }

        showing = true;

        rendered = Blueprint().Render(_theme.GetTheme(), fontEnum.GetFontTheme(), transform);

        square = Find("ColorSquare");
        strip = Find("ColorStrip");
        squareMark = Find("SquareMark");
        stripMark = Find("StripMark");
        preview = Find("ColorPreview").GetComponent<Image>();
        hexField = Find("ColorHex").GetComponentInChildren<TMP_InputField>();
        hueSlider = Find("HueSlider").GetComponent<Slider>();
        saturationSlider = Find("SaturationSlider").GetComponent<Slider>();
        brightnessSlider = Find("BrightnessSlider").GetComponent<Slider>();

        MakeMovable(square, by => Set(hue, saturation + by.x, brightness + by.y));
        MakeMovable(strip, by => Set(hue + by.y, saturation, brightness));

        PaintStrip();

        showing = false;

        Show(true);
    }

    [HideFromIl2Cpp]
    private static void MakeMovable(RectTransform rect, Action<Vector2> moved)
    {
        var control = rect.gameObject.AddComponent<Selectable>();

        control.transition = Selectable.Transition.None;
        StarlightControllerManager.RegisterArea(control, moved);
    }

    private RectTransform Find(string objectName) => rendered.GetObjectRecursively<GameObject>(objectName).GetComponent<RectTransform>();

    private void OnDestroy()
    {
        if (squareTexture) Destroy(squareTexture);
        if (stripTexture) Destroy(stripTexture);
    }

    protected override void OnUpdate()
    {
        if (LKey.Escape.OnKeyDown())
        {
            OnCloseUIPressed();
            return;
        }

        if (!rendered || Mouse.current == null) return;

        var mouse = Mouse.current.position.ReadValue();

        if (!Mouse.current.leftButton.isPressed) dragged = Dragged.Nothing;
        else if (Mouse.current.leftButton.wasPressedThisFrame)
            dragged = Over(square, mouse) ? Dragged.Square : Over(strip, mouse) ? Dragged.Strip : Dragged.Nothing;

        if (dragged == Dragged.Square)
        {
            var at = PlaceIn(square, mouse);
            Set(hue, at.x, at.y);
        }
        else if (dragged == Dragged.Strip) Set(PlaceIn(strip, mouse).y, saturation, brightness);
    }

    private static Camera CameraOf(RectTransform rect)
    {
        var canvas = rect.GetComponentInParent<Canvas>();
        return canvas && canvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.worldCamera : null;
    }

    private static bool Over(RectTransform rect, Vector2 mouse) => RectTransformUtility.RectangleContainsScreenPoint(rect, mouse, CameraOf(rect));

    private static Vector2 PlaceIn(RectTransform rect, Vector2 mouse)
    {
        RectTransformUtility.ScreenPointToLocalPointInRectangle(rect, mouse, CameraOf(rect), out var local);

        var area = rect.rect;
        return new Vector2(Mathf.Clamp01((local.x - area.x) / area.width), Mathf.Clamp01((local.y - area.y) / area.height));
    }

    private void HexTyped(string text)
    {
        if (showing || !ColorEUtil.TryParseHex(text, out var color)) return;

        SetColor(color, false);
    }

    [HideFromIl2Cpp]
    private void SetColor(Color color, bool writeHex = true)
    {
        var (newHue, newSaturation, newBrightness) = color.ToHsv();

        Set(newSaturation > 0f ? newHue : hue, newSaturation, newBrightness, writeHex);
    }

    private void Set(float newHue, float newSaturation, float newBrightness, bool writeHex = true)
    {
        if (showing) return;

        (hue, saturation, brightness) = (Mathf.Clamp01(newHue), Mathf.Clamp01(newSaturation), Mathf.Clamp01(newBrightness));

        Show(writeHex);

        changed?.Invoke(ColorEUtil.FromHsv(hue, saturation, brightness));
    }

    private void Show(bool writeHex)
    {
        showing = true;

        try
        {
            var color = ColorEUtil.FromHsv(hue, saturation, brightness);

            if (!Mathf.Approximately(shownHue, hue)) PaintSquare();

            Place(squareMark, new Vector2(saturation, brightness));
            Place(stripMark, new Vector2(0.5f, hue));

            preview.color = color;
            if (writeHex) hexField.text = color.ToHex();

            hueSlider.value = Mathf.Round(hue * 360f);
            saturationSlider.value = Mathf.Round(saturation * 100f);
            brightnessSlider.value = Mathf.Round(brightness * 100f);
        }
        finally
        {
            showing = false;
        }
    }

    private static void Place(RectTransform mark, Vector2 at)
    {
        mark.anchorMin = mark.anchorMax = at;
        mark.anchoredPosition = Vector2.zero;
    }

    private void PaintSquare()
    {
        shownHue = hue;

        var pixels = new Color[SquareSize * SquareSize];

        for (var y = 0; y < SquareSize; y++)
            for (var x = 0; x < SquareSize; x++)
                pixels[y * SquareSize + x] = ColorEUtil.FromHsv(hue, x / (SquareSize - 1f), y / (SquareSize - 1f));

        squareTexture.SetPixels(pixels);
        squareTexture.Apply(false, false);
    }

    private void PaintStrip()
    {
        var pixels = new Color[StripSize];

        for (var y = 0; y < StripSize; y++) pixels[y] = ColorEUtil.FromHsv(y / (StripSize - 1f), 1f, 1f);

        stripTexture.SetPixels(pixels);
        stripTexture.Apply(false, false);
    }

    private void Done()
    {
        picked?.Invoke(ColorEUtil.FromHsv(hue, saturation, brightness));
        Close();
    }

    public override void OnCloseUIPressed()
    {
        changed?.Invoke(started);
        cancelled?.Invoke();
        Close();
    }
}