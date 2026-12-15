using Il2CppInterop.Runtime.Attributes;
using Il2CppTMPro;
using Starlight.Enums;
using Starlight.Enums.Sounds;
using Starlight.Managers;
using Starlight.Storage;
using Starlight.UI;
using Starlight.UI.Blueprints;
using UnityEngine.InputSystem;

namespace Starlight.Popups;

/// <summary>
/// A keyboard on screen, to type with a controller
/// </summary>
/// <remarks>
/// Used where Steam's built in keyboard is not supported
/// </remarks>
[InjectIntoIL]
public sealed class StarlightKeyboardPopUp : StarlightPopUp
{
    private const float KeyWidth  = 115f;
    private const float KeyHeight = 80f;
    private const float KeyGap    = 10f;
    private const float Blink     = 0.5f;
    private const float MoveDelay = 0.4f;
    private const float MoveRate  = 0.06f;

    private static readonly string[] Rows =
    [
        "1234567890",
        "qwertyuiop",
        "asdfghjkl-",
        "zxcvbnm,./"
    ];

    private static readonly string[] ShiftedRows =
    [
        "!@#$%^&*()",
        "QWERTYUIOP",
        "ASDFGHJKL_",
        "ZXCVBNM<>?"
    ];

    private TMP_InputField field;
    private RectTransform rendered;
    private ShiftState shift;
    private Color keyColor;
    private UnityEngine.UI.Button bar;
    private int caret;
    private bool caretShown = true;
    private float nextBlink;
    private int heldMove;
    private float nextMove;

    private enum ShiftState
    {
        Off,
        Once,
        Locked
    }

    public new static void PreAwake(GameObject obj, List<object> objects)
    {
        var keyboard = obj.AddComponent<StarlightKeyboardPopUp>();

        keyboard.field = (TMP_InputField)objects[0];
        keyboard.ReloadFont();
    }

    /// <summary>
    /// Opens the keyboard for a text field
    /// </summary>
    public static void Open(TMP_InputField field)
    {
        var theme = MenuEUtil.isAnyMenuOpen ? MenuEUtil.GetOpenMenu().GetTheme() : StarlightMenuTheme.Starlight;

        OpenSelf(typeof(StarlightKeyboardPopUp), theme, [field]);
    }

    [HideFromIl2Cpp]
    private PanelUIBlueprintV01 Blueprint()
    {
        var keys = new List<UIBlueprint>
        {
            new ButtonUIBlueprintV01
            {
                Name = "KeyboardBar",
                Size = new Vector2(1250, 70), Position = new Vector2(0, 250),
                CornerRadius = 20, OnClick = BarClicked, UseClickSound = false,
                Children =
                [
                    new TextUIBlueprintV01
                    {
                        Name = "KeyboardPreview",
                        Size = Vector2.zero,
                        Alignment = TextAlignmentOptions.Left, FontSize = 36, Color = UIColor.TextButton,
                        DisableAutoTranslation = true, Margins = new Vector4(20, 0, 20, 0),
                        CustomFont = StarlightEntryPoint.BoldFont,
                        Anchors = new Vector4(0, 0, 1, 1)
                    }
                ]
            }
        };

        for (var row = 0; row < Rows.Length; row++)
        {
            var letters = Rows[row];
            var shifted = ShiftedRows[row];

            for (var i = 0; i < letters.Length; i++)
            {
                var letter = letters[i];
                var upper = shifted[i];

                keys.Add(Key($"Key_{row}_{i}", letter.ToString(), Column(i, letters.Length), RowY(row), KeyWidth, () => Press(letter, upper)));
            }
        }

        var bottom = RowY(Rows.Length);

        keys.Add(Key("Shift", ShiftCaption(), -480f, bottom, 290f, ToggleShift));
        keys.Add(Key("Space", "Space (Y)", -110f, bottom, 430f, Space));
        keys.Add(Key("Delete", "Delete (X)", 240f, bottom, 250f, Delete));
        keys.Add(Key("Done", "Done (B)", 500f, bottom, 250f, Done));

        return new PanelUIBlueprintV01
        {
            Color = UIColor.Primary, CornerRadius = 60, Size = new Vector2(1330, 700),
            Children =
            [
                new PanelUIBlueprintV01
                {
                    Color = UIColor.Secondary, CornerRadius = 30, Size = new Vector2(1290, 660),
                    Children = keys
                }
            ]
        };
    }

    private static float Column(int index, int count) => (index - (count - 1) / 2f) * (KeyWidth + KeyGap);

    private static float RowY(int row) => 150f - row * (KeyHeight + KeyGap);

    [HideFromIl2Cpp]
    private static ButtonUIBlueprintV01 Key(string name, string label, float x, float y, float width, SystemAction press) => new()
    {
        Name = name,
        Size = new Vector2(width, KeyHeight),
        Position = new Vector2(x, y),
        CornerRadius = 20,
        Color = UIColor.Badge,
        OnClick = press,
        UseClickSound = false,
        Children =
        [
            new TextUIBlueprintV01
            {
                Name = "Label",
                Size = Vector2.zero,
                TextContent = label,
                DisableAutoTranslation = true,
                CustomFont = StarlightEntryPoint.BoldFont,
                Alignment = TextAlignmentOptions.Center,
                FontSize = 32,
                Color = UIColor.TextButton,
                Anchors = new Vector4(0, 0, 1, 1)
            }
        ]
    };

    protected override void OnOpen()
    {
        var fontEnum = StarlightMenuFont.Native;

        try { fontEnum = StarlightSaveManager.data.fonts[MenuEUtil.GetOpenMenu().GetMenuIdentifier().saveKey]; }
        catch { }

        var theme = _theme.GetTheme();

        rendered = Blueprint().Render(theme, fontEnum.GetFontTheme(), transform);

        keyColor = theme.BadgeColor * theme.GetColorBlock(UIColorBlock.Buttons).normalColor;

        foreach (var key in rendered.GetComponentsInChildren<UnityEngine.UI.Button>())
            Paint(key, keyColor);

        bar = rendered.GetObjectRecursively<UnityEngine.UI.Button>("KeyboardBar");

        if (bar) Paint(bar, theme.PrimaryColor);

        caret = (field.text ?? string.Empty).Length;
        nextBlink = Time.unscaledTime + Blink;
        Refresh();

        var first = rendered.GetObjectRecursively<UnityEngine.UI.Button>("Key_1_0");

        if (first && StarlightControllerManager.UsingPad && UnityEngine.EventSystems.EventSystem.current)
            UnityEngine.EventSystems.EventSystem.current.SetSelectedGameObject(first.gameObject);
    }

    protected override void OnUpdate()
    {
        if (!field)
        {
            Close();
            return;
        }

        if (LKey.Escape.OnKeyDown())
        {
            OnCloseUIPressed();
            return;
        }

        if (Time.unscaledTime >= nextBlink)
        {
            caretShown = !caretShown;
            nextBlink = Time.unscaledTime + Blink;
            Refresh();
        }

        var pad = Gamepad.current;

        if (pad == null) return;

        MoveCaret(pad);

        if (pad.buttonWest.wasPressedThisFrame) Delete();
        if (pad.buttonNorth.wasPressedThisFrame) Space();
        if (pad.leftStickButton.wasPressedThisFrame) ToggleShift();
        if (pad.startButton.wasPressedThisFrame) Done();
    }

    public override void OnCloseUIPressed() => Done();

    private void Press(char letter, char upper)
    {
        Type(shift == ShiftState.Off ? letter : upper);
        AudioEUtil.PlaySound(MenuSound.Hover);

        if (shift != ShiftState.Once) return;

        shift = ShiftState.Off;
        Relabel();
    }

    private void Type(char letter)
    {
        if (!field) return;

        var text = field.text ?? string.Empty;

        caret = Mathf.Clamp(caret, 0, text.Length);

        if (field.characterLimit > 0 && text.Length >= field.characterLimit) return;

        var accepted = field.onValidateInput != null ? field.onValidateInput.Invoke(text, caret, letter) : field.Validate(text, caret, letter);

        if (accepted == '\0') return;

        field.text = text.Insert(caret, accepted.ToString());
        caret++;
        ShowCaret();
    }

    private void Space()
    {
        Type(' ');
        AudioEUtil.PlaySound(MenuSound.Hover);
    }

    private void Delete()
    {
        if (!field) return;

        var text = field.text ?? string.Empty;

        caret = Mathf.Clamp(caret, 0, text.Length);

        if (caret == 0)
        {
            AudioEUtil.PlaySound(MenuSound.Error);
            return;
        }

        field.text = text.Remove(caret - 1, 1);
        caret--;
        AudioEUtil.PlaySound(MenuSound.Click);
        ShowCaret();
    }

    private void MoveCaret(Gamepad pad)
    {
        var onBar = bar && UnityEngine.EventSystems.EventSystem.current
            && UnityEngine.EventSystems.EventSystem.current.currentSelectedGameObject == bar.gameObject;

        var sideways = onBar ? pad.dpad.ReadValue().x + pad.leftStick.ReadValue().x : 0f;
        var held = pad.leftShoulder.isPressed || sideways < -0.5f ? -1 : pad.rightShoulder.isPressed || sideways > 0.5f ? 1 : 0;
        var now = Time.unscaledTime;

        if (held == 0)
        {
            heldMove = 0;
            return;
        }

        if (held == heldMove && now < nextMove) return;

        nextMove = now + (held == heldMove ? MoveRate : MoveDelay);
        heldMove = held;

        var length = (field.text ?? string.Empty).Length;
        var moved = Mathf.Clamp(caret + held, 0, length);

        if (moved == caret) return;

        caret = moved;
        AudioEUtil.PlaySound(MenuSound.ButtonFocused);
        ShowCaret();
    }

    private void BarClicked()
    {
        var mouse = Mouse.current;

        if (mouse == null || !mouse.leftButton.wasReleasedThisFrame) return;

        var preview = rendered.GetObjectRecursively<TextMeshProUGUI>("KeyboardPreview");

        if (preview == null) return;

        var index = TMP_TextUtilities.GetCursorIndexFromPosition(preview, mouse.position.ReadValue(), null);

        if (index > caret) index--;

        caret = Mathf.Clamp(index, 0, (field.text ?? string.Empty).Length);
        AudioEUtil.PlaySound(MenuSound.ButtonFocused);
        ShowCaret();
    }

    private void ShowCaret()
    {
        caretShown = true;
        nextBlink = Time.unscaledTime + Blink;
        Refresh();
    }

    private void ToggleShift()
    {
        shift = shift switch
        {
            ShiftState.Off => ShiftState.Once,
            ShiftState.Once => ShiftState.Locked,
            _ => ShiftState.Off
        };

        AudioEUtil.PlaySound(MenuSound.Click);
        Relabel();
    }

    private string ShiftCaption() => shift switch
    {
        ShiftState.Once => "SHIFT (LS)",
        ShiftState.Locked => "CAPS (LS)",
        _ => "Shift (LS)"
    };

    private void Relabel()
    {
        if (!rendered) return;

        var rows = shift == ShiftState.Off ? Rows : ShiftedRows;

        foreach (var key in rendered.GetComponentsInChildren<UnityEngine.UI.Button>())
        {
            var label = key.GetComponentInChildren<TMP_Text>();

            if (!label) continue;

            if (key.name == "Shift")
            {
                label.text = ShiftCaption();
                PaintShift(key);
                continue;
            }

            var parts = key.name.Split('_');

            if (parts.Length != 3 || parts[0] != "Key" || !int.TryParse(parts[1], out var row) || !int.TryParse(parts[2], out var column)) continue;

            label.text = rows[row][column].ToString();
        }
    }

    private static void Paint(UnityEngine.UI.Button key, Color color)
    {
        var colors = key.colors;

        colors.normalColor = color;
        colors.highlightedColor = Shade(color, 0.85f);
        colors.selectedColor = colors.highlightedColor;
        colors.pressedColor = Shade(color, 0.7f);
        key.colors = colors;

        if (key.targetGraphic) key.targetGraphic.color = Color.white;
    }

    private static Color Shade(Color color, float by) => new(color.r * by, color.g * by, color.b * by, color.a);

    private void PaintShift(UnityEngine.UI.Button key)
    {
        var theme = _theme.GetTheme();

        Paint(key, shift switch
        {
            ShiftState.Once => theme.TextCategoryColor,
            ShiftState.Locked => theme.TextWarningColor,
            _ => keyColor
        });

        var label = key.GetComponentInChildren<TMP_Text>();

        if (label) label.color = shift == ShiftState.Off ? theme.TextButtonColor : theme.PrimaryColor;
    }

    private void Done()
    {
        if (field)
            try { field.onEndEdit.Invoke(field.text); }
            catch (Exception e) { LogError(e); }

        Close();
    }

    private void Refresh()
    {
        if (!rendered || !field) return;

        var preview = rendered.GetObjectRecursively<TextMeshProUGUI>("KeyboardPreview");

        if (preview == null) return;

        var text = field.text ?? string.Empty;

        if (field.contentType == TMP_InputField.ContentType.Password) text = new string('*', text.Length);

        caret = Mathf.Clamp(caret, 0, text.Length);

        var cursor = caretShown ? $"<color=#{Hex(_theme.GetTheme().TextCategoryColor)}>|</color>" : "<color=#00000000>|</color>";

        preview.text = $"<noparse>{text[..caret]}</noparse>{cursor}<noparse>{text[caret..]}</noparse>";
    }

    private static string Hex(Color color) =>
        $"{Mathf.RoundToInt(color.r * 255):X2}{Mathf.RoundToInt(color.g * 255):X2}{Mathf.RoundToInt(color.b * 255):X2}";
}