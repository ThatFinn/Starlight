using System;
using System.Linq;
using System.Text.RegularExpressions;
using Il2CppInterop.Runtime.Attributes;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using Il2CppTMPro;
using Starlight.Enums;
using Starlight.Enums.Features;
using Starlight.Managers;
using Starlight.Storage;
using Starlight.UI;
using Starlight.UI.Blueprints;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Starlight.Menus;

public class StarlightConsole : StarlightMenu
{
    public new static MenuIdentifier GetMenuIdentifier() => new ("console",StarlightMenuFont.Default, StarlightMenuTheme.Black, "Console",true,true);
    protected override bool createCommands => true;
    protected override bool inGameOnly => false;

    internal static readonly LKey OpenKey = LKey.F11;
    internal static readonly LMultiKey OpenKey2 = new (LKey.Tab, LKey.LeftControl);

    internal static readonly StarlightKeybind CloseKeybind = new()
    {
        Id         = "starlight.close_console",
        Name       = "Close the console",
        Owner      = "Starlight",
        Default    = LKey.Escape,
        Action     = () => { },
        InGameOnly = false,
    };
    
    private RectTransform _openMenu;
    private readonly List<string> _messageHistory = new ();
    private readonly List<Color> _messageHistoryColor = new ();
    
    private Vector2 _currentResolution;
    
    internal Transform ConsoleContent;
    private TMP_InputField _commandInput;
    private Transform _autoCompleteContent;
    private GameObject _autoCompleteScrollView;
    private ScrollRect _autoCompleteScroll;
    private int _autoCompleteTopRow;
    private bool _draggingAutoCompleteBar;
    private float _autoCompleteGrabOffset;
    private float _arrowRepeatAt;
    private int _selectedAutoComplete;
    private List<string> _commandHistory = new ();
    private int _commandHistoryIdx = -1;
    private Scrollbar _scrollbar;
    private bool _shouldResetTime = false;
    private bool _scrollCompletelyDown;
    private int _popUpFrame = -10;
    private bool _padHint;

    private const string PlainHint = "Enter command...";
    private const string PadHint = "Enter command...   (A type, X execute, Y complete, B close)";
    
    public new static GameObject GetMenuRootObject()
    {
        var obj = new GameObject("StarlightConsoleMenu");
        var rect = obj.AddComponent<RectTransform>();
        rect.anchorMin = new Vector2(0, 0);
        rect.anchorMax = new Vector2(1, 1);
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
        rect.localScale = Vector3.one;
        return obj;
    }
    protected override void OnAwake()
    {
        requiredFeatures = new List<FeatureFlag>() { EnableConsole }.ToArray();
        openActions = new List<MenuActions> { MenuActions.PauseGameFalse, MenuActions.DisableInput }.ToArray();
        closeActions = new List<MenuActions> { MenuActions.UnPauseGameFalse, MenuActions.EnableInput }.ToArray();
        StarlightKeybindManager.Register(CloseKeybind);
    }

    protected override void OnStart()
    {
        SendMessage(Tr("console.helloworld"));
        SendMessage(Tr("console.info"));
        StarlightLogManager.OnSendMessage += SendMessage;
        StarlightLogManager.OnSendWarning += SendWarning;
        StarlightLogManager.OnSendError += SendError;
        Send("Hello Console!", Color.green);
        GetComponent<RectTransform>().anchoredPosition = Vector2.zero;
        OnThemeChange();
    }

    public override void OnThemeChange()
    {
        string currentText = _commandInput != null ? _commandInput.text : "";
        if(_openMenu)
            DestroyImmediate(_openMenu.gameObject);
        _currentResolution = new Vector2(Screen.width, Screen.height);
        _openMenu = menuBase.Render(currentTheme, currentFontTheme, transform);
        if (isOpen) transform.SetAsLastSibling();
        
        ConsoleContent = transform.GetObjectRecursively<Transform>("ConsoleMenuConsoleContentRec");
        _commandInput = transform.GetObjectRecursively<Transform>("ConsoleMenuCommandInputRec").GetChild(0).GetComponent<TMP_InputField>();
        _scrollbar = transform.GetObjectRecursively<Scrollbar>("ConsoleMenuConsoleScrollbarRec");
        _autoCompleteContent = transform.GetObjectRecursively<Transform>("ConsoleMenuAutoCompleteContentRec");
        _autoCompleteScrollView = transform.GetObjectRecursively<GameObject>("ConsoleMenuAutoCompleteScrollRectRec");
        _autoCompleteScroll = _autoCompleteScrollView.GetComponent<ScrollRect>();
        _autoCompleteTopRow = 0;

        _autoCompleteScroll.scrollSensitivity = 0;
        if (_autoCompleteScroll.verticalScrollbar)
            foreach (var graphic in _autoCompleteScroll.verticalScrollbar.GetComponentsInChildren<Graphic>(true))
                graphic.raycastTarget = false;

        _commandInput.onValueChanged.AddListener((Action<string>)((text) =>
        {
            if (text.Contains("\n")) _commandInput.text = text.Replace("\n", "");
            RefreshAutoComplete(text);
        }));

        if (!string.IsNullOrEmpty(currentText))
            _commandInput.text = currentText;
        else
            RefreshAutoComplete("");

        var texts = _messageHistory.ToArray();
        var colors = _messageHistoryColor.ToArray();
        int count = Math.Min(texts.Length, colors.Length);
        for (int i = 0; i < count; i++)
            Send(texts[i],colors[i]);
    }

    [HideFromIl2Cpp]
    private bool ResolutionChanged => Mathf.Abs(_currentResolution.x - Screen.width) > 0.01f || Mathf.Abs(_currentResolution.y - Screen.height) > 0.01f;
    
    private const float PanelHeight = 330f;
    private const float InputHeight = 27f;
    private const float Gap = 5f;
    
    [HideFromIl2Cpp]
    private UIBlueprint menuBase => new PanelUIBlueprintV01()
    {
        Name="Console",
        Anchors = new Vector4(0, 1, 1, 1),
        Pivot = new (0.5f, 1f),
        Size = new (0, PanelHeight),
        Color = UIColor.Primary,
        Children=[
            new InputUIBlueprintV01()
            {
                Name="ConsoleMenuCommandInputRec",
                Anchors = new Vector4(0, 0, 1, 0),
                Pivot = new (0.5f, 0f),
                Size = new (0, InputHeight),
                PlaceHolderContent = _padHint ? PadHint : PlainHint,
                CustomPlaceHolderColor = Color.white,
                FontSize = 15.5f,
                Margins = new Vector4(5, 0, 5, 0),
            },
            new VScrollUIBlueprintV01()
            {
                Anchors = new Vector4(0, 0, 1, 1),
                Pivot = new (0.5f, 0.5f),
                Size = new (-Gap * 2f, -(InputHeight + Gap * 2f)),
                Position = new Vector2(0, InputHeight / 2f),
                ContentName = "ConsoleMenuConsoleContentRec",
                ScrollBarVerticalName = "ConsoleMenuConsoleScrollbarRec",
            },
            new VScrollUIBlueprintV01()
            {
                Anchors = new Vector4(0, 0, 0, 0),
                Pivot = new (0f, 1f),
                Size = new (300, 200),
                Position = new Vector2(Gap, 0),
                Name = "ConsoleMenuAutoCompleteScrollRectRec",
                ContentName = "ConsoleMenuAutoCompleteContentRec",
                BackgroundColor = UIColor.Primary,
                ScrollByMenuKeys = false
            },
        ]
    };
    [HideFromIl2Cpp]
    private Button GetAutoCompletePrefab(string text)
        => new ButtonUIBlueprintV01()
        {
            Size = new Vector2(300, 22),
            ButtonColors = UIColorBlock.White,
            Color = UIColor.AutoCompleteBackground,
            Children = [
                new TextUIBlueprintV01()
                {
                    Anchors = new Vector4(0,0,1,1),
                    Size = Vector2.zero,
                    Margins = new Vector4(5,1,1,1),
                    TextContent = text,
                    DisableAutoTranslation = true,
                    FontSize = 15,
                    Alignment = TextAlignmentOptions.Left
                }
            ]
        }.Render(currentTheme,currentFontTheme,_autoCompleteContent).GetComponent<Button>();
    [HideFromIl2Cpp]
    private UIBlueprint GetMessagePrefab(string text, Color textColor)
        => new PanelUIBlueprintV01()
        {
            Size = new Vector2(100, 22),
            Color = UIColor.Transparent,
            Children = [
            new TextUIBlueprintV01()
            {
                Anchors = new Vector4(0,0,1,1),
                Size = Vector2.zero,
                Margins = new Vector4(5,1,1,1),
                TextContent = text,
                DisableAutoTranslation = true,
                CustomColor = textColor,
                FontSize = 15,
                Alignment = TextAlignmentOptions.Left
            }
            ]
        };
    
    public void Send(string message, Color color)
    {
        try
        {
            if (message.Contains("\n"))
            {
                foreach (string singularLine in message.Split('\n')) Send(singularLine,color);
                return;
            }

            if (!_openMenu) return;
            _messageHistory.Add(message);
            _messageHistoryColor.Add(color);
            GetMessagePrefab(message, color).Render(currentTheme, currentFontTheme, ConsoleContent);
            _scrollbar.value = 0f;
            _scrollCompletelyDown = true;
        } catch { }
    }

    private void SendMessage(string message) => Send(message, Color.white);
    private void SendError(string message) => Send(message, Color.red);
    private void SendWarning(string message) => Send(message, Color.yellow);

    protected override void OnClose()
    {
        _autoCompleteContent.DestroyAllChildren();
    }

    protected override void OnOpen()
    {
        if (ResolutionChanged)
        {
            OnThemeChange();
        }
        else
        {
            RefreshAutoComplete(_commandInput.text);
        }
        transform.SetAsLastSibling();
    }

    void RefreshAutoComplete(string text)
    {
        if (!_openMenu) return;

        if (_selectedAutoComplete > _autoCompleteContent.childCount - 1)
            _selectedAutoComplete = 0;

        var oldRows = _autoCompleteContent.childCount;
        _autoCompleteContent.DestroyAllChildren();
        if (string.IsNullOrWhiteSpace(text))
        {
            _autoCompleteScrollView.SetActive(false);
            return;
        }

        if (text.Contains(" "))
        {
            string cmd = text.Substring(0, text.IndexOf(' '));
            if (StarlightCommandManager.Commands.ContainsKey(cmd))
            {
                var argString = text;
                var split = argString.Split(' ').ToList();
                split.RemoveAt(0);
                int argIndex = split.Count - 1;
                string[] args = null;
                if (split.Count != 0)
                    args = split.ToArray();
                string containing = "";
                if (args != null) containing = args[argIndex];
                List<string> possibleAutoCompletes = null;
                try { possibleAutoCompletes = StarlightCommandManager.Commands[cmd].GetAutoComplete(argIndex, args); } catch (Exception e) { LogError($"Error in command auto complete!\n{e}"); }
                if (possibleAutoCompletes != null)
                {
                    possibleAutoCompletes = possibleAutoCompletes.Where(s => s.ToUpper().Contains(containing.ToUpper()))
                        .OrderBy(s => !s.ToUpper().StartsWith(containing.ToUpper()))
                        .ToList();
                    if (possibleAutoCompletes.Count == 0)
                        possibleAutoCompletes = null;
                }
                if (possibleAutoCompletes != null)
                {
                    int maxPredictions = MAX_AUTOCOMPLETE.Get();
                    int predicted = 0;
                    foreach (string argument in possibleAutoCompletes)
                    {
                        if (predicted >= maxPredictions) break;
                        predicted++;
                        var finalText = "";
                        if (string.IsNullOrEmpty(containing))
                            finalText =
                                "<alpha=#FF>" + argument +
                                "<alpha=#67>"; // "alpha=#FF" is the normal argument, and the "alpha=#75" is the uncompleted part. DO NOT CHANGE THE SYSTEM, ONLY THE ALPHA VALUES!!!
                        else
                        {
                            finalText = "<alpha=#67>"+new Regex(Regex.Escape(containing), RegexOptions.IgnoreCase).Replace(
                                argument,
                                "<alpha=#FF>" +
                                argument.Substring(argument.ToUpper().IndexOf(containing.ToUpper(), StringComparison.Ordinal),containing.Length)
                                + "<alpha=#67>", 1);
                        }

                        var instance = GetAutoCompletePrefab(finalText);
                        instance.gameObject.SetActive(true);
                        instance.onClick.AddListener((Action)(() =>
                        {
                            _commandInput.text = cmd;

                            if (args != null)
                            {
                                for (int i = 0; i < args.Length - 1; i++)
                                    _commandInput.text += " " + args[i];
                                _commandInput.text += " " + argument;
                            }

                            _commandInput.MoveToEndOfLine(false, false);
                        }));
                    }
                }
            }
        }
        else
        {
            var matchingCommands = StarlightCommandManager.Commands
                .Where(kv => kv.Key.ToUpper().Contains(text.ToUpper()) && !kv.Value.Hidden)
                .OrderBy(kv => !kv.Key.ToUpper().StartsWith(text.ToUpper()))
                .ThenBy(kv => kv.Key)
                .ToList();
            foreach (var valuePair in matchingCommands)
            {
                var finalText = "";
                if (string.IsNullOrEmpty(text))
                    finalText = valuePair.Key;
                else
                {
                    finalText = "<alpha=#67>"+new Regex(Regex.Escape(text), RegexOptions.IgnoreCase).Replace(
                        valuePair.Key,
                        "<alpha=#FF>" +
                        valuePair.Key.Substring(valuePair.Key.ToUpper().IndexOf(text.ToUpper(), StringComparison.Ordinal),text.Length)
                        + "<alpha=#67>", 1);
                }
                var instance = GetAutoCompletePrefab(finalText);
                instance.gameObject.SetActive(true);
                var key = valuePair.Key;
                instance.GetComponent<Button>().onClick.AddListener((Action)(() =>
                {
                    _commandInput.text = key;
                    _commandInput.MoveToEndOfLine(false, false);
                }));
            }
        }

        _autoCompleteScrollView.SetActive(_autoCompleteContent.childCount > oldRows);

        ExecuteInTicks(ScrollToSelected, 1);
    }

    protected override void OnUpdate()
    {
        try
        {
            while (_messageHistory.Count >= MAX_CONSOLELINES.Get())
            {
                _messageHistory.RemoveAt(0);
                if (_messageHistoryColor.Count > 0)
                    _messageHistoryColor.RemoveAt(0);
            }
            while (_messageHistoryColor.Count > _messageHistory.Count)
                _messageHistoryColor.RemoveAt(0);
        } catch { }

        if (!_openMenu) return;

        if (!MenuEUtil.isAnyPopUpOpen && CloseKeybind.Key != LKey.None && CloseKeybind.Key.OnKeyDown())
        {
            Close();
            return;
        }
        
        if (ResolutionChanged)
        {
            OnThemeChange();
            return;
        }

        try { if (ConsoleContent.childCount >= MAX_CONSOLELINES.Get())
            DestroyImmediate(ConsoleContent.GetChild(0).gameObject);
        } catch { }

        if (!MenuEUtil.isAnyPopUpOpen) _commandInput.ActivateInputField();
        if (_scrollCompletelyDown)
            if (_scrollbar.value != 0)
            {
                _scrollbar.value = 0f;
                _scrollCompletelyDown = false;
            }

        if (LKey.Tab.OnKeyDown()) AcceptAutoComplete();

        if (LKey.Enter.OnKeyDown())
            if (_commandInput.text != "")
                Execute();

        if (LKey.UpArrow.OnKeyDown()) HistoryBack();
        else if (LKey.DownArrow.OnKeyDown()) HistoryForward();

        HandlePad();

        if (_autoCompleteContent.childCount != 0 && _autoCompleteScrollView.active)
        {
            var last = _autoCompleteContent.childCount - 1;
            if (ArrowPressedOrRepeating(LKey.DownArrow, out var repeated))
            {
                if (!repeated || _selectedAutoComplete < last) NextAutoComplete();
            }
            else if (ArrowPressedOrRepeating(LKey.UpArrow, out repeated))
            {
                if (!repeated || _selectedAutoComplete > 0) PrevAutoComplete();
            }
        }

        HandleAutoCompleteMouse();

        if (_selectedAutoComplete == _autoCompleteContent.childCount)
        {
            _selectedAutoComplete = 0;
        }

        if (_scrollbar && !IsPointerOverAutoComplete())
        {
            float value = Mouse.current.scroll.ReadValue().y;
            if (Mouse.current.scroll.ReadValue().y != 0)
                _scrollbar.value =
                    Mathf.Clamp(
                        _scrollbar.value + ((value > 0.01 ? StarlightEntryPoint.consoleMaxSpeed : value < -0.01 ? -StarlightEntryPoint.consoleMaxSpeed : 0) *
                                            _scrollbar.size), 0, 1f);

        }

        try
        {
            if (_autoCompleteContent.childCount != 0)
                _autoCompleteContent.GetChild(_selectedAutoComplete).GetComponent<Image>().color =
                    currentTheme.GetColor(UIColor.AutoCompleteSelected);
        }
        catch
        {
        }
    }

    private void AcceptAutoComplete()
    {
        if (_autoCompleteContent.childCount == 0) return;

        try
        {
            _autoCompleteContent.GetChild(_selectedAutoComplete).GetComponent<Button>().onClick.Invoke();
            _selectedAutoComplete = 0;
        }
        catch { }
    }

    private void HistoryBack()
    {
        if (_commandHistoryIdx == -1 || _autoCompleteScrollView.active) return;

        _commandInput.text = _commandHistory[_commandHistoryIdx];
        _commandInput.MoveToEndOfLine(false, false);
        RefreshAutoComplete(_commandInput.text);
        _commandHistoryIdx -= 1;
        _autoCompleteScrollView.SetActive(false);
    }

    private void HistoryForward()
    {
        var shown = _commandHistoryIdx + 1;
        var newest = _commandHistory.Count - 1;

        if (shown > newest || _autoCompleteScrollView.active) return;

        if (shown == newest)
        {
            _commandHistoryIdx = newest;
            _commandInput.text = "";
            RefreshAutoComplete(_commandInput.text);
            _autoCompleteScrollView.SetActive(false);
            return;
        }

        _commandHistoryIdx += 1;
        _commandInput.text = _commandHistory[_commandHistoryIdx + 1];
        _commandInput.MoveToEndOfLine(false, false);
        RefreshAutoComplete(_commandInput.text);
        _autoCompleteScrollView.SetActive(false);
    }

    private void HandlePad()
    {
        var pad = Gamepad.current;

        if (pad != null && PadTouched(pad)) ShowPadHint(true);
        else if (Keyboard.current?.anyKey.wasPressedThisFrame == true || Mouse.current?.delta.ReadValue().sqrMagnitude > 4f) ShowPadHint(false);

        if (pad == null) return;

        if (MenuEUtil.isAnyPopUpOpen)
        {
            _popUpFrame = Time.frameCount;
            return;
        }

        if (Time.frameCount - _popUpFrame <= 1) return;

        var suggesting = _autoCompleteContent.childCount != 0 && _autoCompleteScrollView.active;

        if (pad.buttonSouth.wasPressedThisFrame) StarlightControllerManager.OpenKeyboard(_commandInput);
        else if (pad.buttonWest.wasPressedThisFrame || pad.startButton.wasPressedThisFrame)
        {
            if (_commandInput.text != "") Execute();
        }
        else if (pad.buttonNorth.wasPressedThisFrame) AcceptAutoComplete();
        else if (pad.buttonEast.wasPressedThisFrame) Close();
        else if (pad.dpad.down.wasPressedThisFrame)
        {
            if (suggesting) NextAutoComplete();
            else HistoryForward();
        }
        else if (pad.dpad.up.wasPressedThisFrame)
        {
            if (suggesting) PrevAutoComplete();
            else HistoryBack();
        }
    }

    private static bool PadTouched(Gamepad pad)
        => pad.buttonSouth.wasPressedThisFrame || pad.buttonEast.wasPressedThisFrame || pad.buttonWest.wasPressedThisFrame
           || pad.buttonNorth.wasPressedThisFrame || pad.startButton.wasPressedThisFrame || pad.dpad.ReadValue().sqrMagnitude > 0.5f
           || pad.leftStick.ReadValue().sqrMagnitude > 0.25f;

    private void ShowPadHint(bool pad)
    {
        if (_padHint == pad) return;

        _padHint = pad;

        if (_commandInput && _commandInput.placeholder)
            _commandInput.placeholder.GetComponent<TextMeshProUGUI>().text = pad ? PadHint : PlainHint;
    }

    private const float ArrowRepeatDelay    = 0.4f;
    private const float ArrowRepeatInterval = 0.06f;

    [HideFromIl2Cpp]
    private bool ArrowPressedOrRepeating(LKey key, out bool repeated)
    {
        repeated = false;
        if (key.OnKeyDown())
        {
            _arrowRepeatAt = Time.unscaledTime + ArrowRepeatDelay;
            return true;
        }

        if (!key.OnKey() || Time.unscaledTime < _arrowRepeatAt) return false;

        _arrowRepeatAt = Time.unscaledTime + ArrowRepeatInterval;
        repeated       = true;
        return true;
    }
    
    private void ScrollToSelected()
    {
        if (!TryGetAutoCompleteGrid(out _, out var visible, out _)) return;
        if (_selectedAutoComplete < 0 || _selectedAutoComplete >= _autoCompleteContent.childCount) return;

        var top = _autoCompleteTopRow;
        if (_selectedAutoComplete < top) top = _selectedAutoComplete;
        else if (_selectedAutoComplete >= top + visible) top = _selectedAutoComplete - visible + 1;

        SetAutoCompleteTopRow(top);
    }
    
    private bool TryGetAutoCompleteGrid(out float pitch, out int visible, out int maxTopRow)
    {
        pitch     = 0;
        visible   = 0;
        maxTopRow = 0;
        if (!_autoCompleteScroll || _autoCompleteContent.childCount == 0) return false;

        var content = _autoCompleteScroll.content;
        LayoutRebuilder.ForceRebuildLayoutImmediate(content);

        var layout  = content.GetComponent<VerticalLayoutGroup>();
        var spacing = layout ? layout.spacing : 0;
        var padding = layout ? layout.padding.vertical : 0;

        pitch = _autoCompleteContent.GetChild(0).GetComponent<RectTransform>().rect.height + spacing;
        if (pitch <= 0) return false;

        visible   = Mathf.Max(1, Mathf.FloorToInt((AutoCompleteViewport().rect.height - padding + spacing) / pitch));
        maxTopRow = Mathf.Max(0, _autoCompleteContent.childCount - visible);
        return true;
    }
    
    private void SetAutoCompleteTopRow(int row)
    {
        if (!TryGetAutoCompleteGrid(out var pitch, out _, out var maxTopRow)) return;

        _autoCompleteTopRow = Mathf.Clamp(row, 0, maxTopRow);

        var content   = _autoCompleteScroll.content;
        var maxScroll = Mathf.Max(0, content.rect.height - AutoCompleteViewport().rect.height);

        _autoCompleteScroll.StopMovement();
        content.anchoredPosition = new Vector2(content.anchoredPosition.x, Mathf.Min(_autoCompleteTopRow * pitch, maxScroll));
    }

    private RectTransform AutoCompleteViewport() =>
        _autoCompleteScroll.viewport ? _autoCompleteScroll.viewport : _autoCompleteScroll.content.parent.GetComponent<RectTransform>();
    
    private void HandleAutoCompleteMouse()
    {
        var mouse = Mouse.current;
        if (mouse == null || !_autoCompleteScroll || !_autoCompleteScrollView.activeInHierarchy || _autoCompleteContent.childCount == 0)
        {
            _draggingAutoCompleteBar = false;
            return;
        }

        var wheel = mouse.scroll.ReadValue().y;
        if (wheel != 0 && IsPointerOverAutoComplete())
            SetAutoCompleteTopRow(_autoCompleteTopRow - Math.Sign(wheel));

        var bar = _autoCompleteScroll.verticalScrollbar;
        if (!bar) return;

        var cam     = AutoCompleteCamera();
        var pointer = mouse.position.ReadValue();
        var onBar   = RectTransformUtility.RectangleContainsScreenPoint(bar.GetComponent<RectTransform>(), pointer, cam);

        if (mouse.leftButton.wasPressedThisFrame && !onBar)
        {
            ClickAutoCompleteAt(pointer, cam);
            return;
        }

        if (mouse.leftButton.wasPressedThisFrame && onBar)
        {
            _draggingAutoCompleteBar = true;
            
            var handle = bar.handleRect;
            _autoCompleteGrabOffset = handle && RectTransformUtility.RectangleContainsScreenPoint(handle, pointer, cam)
                ? pointer.y - ScreenCenterY(handle, cam)
                : 0;
        }

        if (!mouse.leftButton.isPressed) _draggingAutoCompleteBar = false;
        if (!_draggingAutoCompleteBar) return;
        if (!TryGetAutoCompleteGrid(out _, out _, out var maxTopRow) || maxTopRow == 0) return;

        var corners = new Il2CppStructArray<Vector3>(4);
        bar.GetComponent<RectTransform>().GetWorldCorners(corners);
        var bottom = RectTransformUtility.WorldToScreenPoint(cam, corners[0]).y;
        var top    = RectTransformUtility.WorldToScreenPoint(cam, corners[1]).y;

        var handleHeight = (top - bottom) * bar.size;
        var travel       = top - bottom - handleHeight;
        if (travel <= 0) return;

        var along = (top - handleHeight / 2f - (pointer.y - _autoCompleteGrabOffset)) / travel;
        SetAutoCompleteTopRow(Mathf.RoundToInt(Mathf.Clamp01(along) * maxTopRow));
    }
    
    private void ClickAutoCompleteAt(Vector2 pointer, Camera cam)
    {
        if (!RectTransformUtility.RectangleContainsScreenPoint(AutoCompleteViewport(), pointer, cam)) return;

        for (var i = 0; i < _autoCompleteContent.childCount; i++)
        {
            var row = _autoCompleteContent.GetChild(i).GetComponent<RectTransform>();
            if (!RectTransformUtility.RectangleContainsScreenPoint(row, pointer, cam)) continue;

            _selectedAutoComplete = i;
            try
            {
                row.GetComponent<Button>().onClick.Invoke();
                _selectedAutoComplete = 0;
            }
            catch { }
            return;
        }
    }

    private static float ScreenCenterY(RectTransform rect, Camera cam)
    {
        var corners = new Il2CppStructArray<Vector3>(4);
        rect.GetWorldCorners(corners);
        return (RectTransformUtility.WorldToScreenPoint(cam, corners[0]).y + RectTransformUtility.WorldToScreenPoint(cam, corners[1]).y) / 2f;
    }

    private Camera AutoCompleteCamera()
    {
        var canvas = _autoCompleteScrollView.GetComponentInParent<Canvas>();
        return canvas && canvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.worldCamera : null;
    }
    
    private bool IsPointerOverAutoComplete()
    {
        if (!_autoCompleteScrollView || !_autoCompleteScrollView.activeInHierarchy || Mouse.current == null) return false;

        return RectTransformUtility.RectangleContainsScreenPoint(
            _autoCompleteScrollView.GetComponent<RectTransform>(), Mouse.current.position.ReadValue(), AutoCompleteCamera());
    }
    
    void NextAutoComplete()
    {
        _selectedAutoComplete += 1;
        if (_selectedAutoComplete > _autoCompleteContent.childCount - 1)
        {
            _selectedAutoComplete = 0;
            _autoCompleteContent.GetChild(_autoCompleteContent.childCount - 1).GetComponent<Image>().color =
                currentTheme.GetColor(UIColor.AutoCompleteBackground);
            _autoCompleteContent.GetChild(_selectedAutoComplete).GetComponent<Image>().color =
                currentTheme.GetColor(UIColor.AutoCompleteSelected);
        }
        else
        {
            _autoCompleteContent.GetChild(_selectedAutoComplete - 1).GetComponent<Image>().color =
                currentTheme.GetColor(UIColor.AutoCompleteBackground);
            _autoCompleteContent.GetChild(_selectedAutoComplete).GetComponent<Image>().color =
                currentTheme.GetColor(UIColor.AutoCompleteSelected);
        }
        ScrollToSelected();
    }

    void PrevAutoComplete()
    {
        _selectedAutoComplete -= 1;

        if (_selectedAutoComplete < 0)
        {
            _selectedAutoComplete = _autoCompleteContent.childCount - 1;
            _autoCompleteContent.GetChild(0).GetComponent<Image>().color = currentTheme.GetColor(UIColor.AutoCompleteBackground);
            _autoCompleteContent.GetChild(_selectedAutoComplete).GetComponent<Image>().color =
                currentTheme.GetColor(UIColor.AutoCompleteSelected);
        }
        else
        {
            _autoCompleteContent.GetChild(_selectedAutoComplete + 1).GetComponent<Image>().color =
                currentTheme.GetColor(UIColor.AutoCompleteBackground);
            _autoCompleteContent.GetChild(_selectedAutoComplete).GetComponent<Image>().color =
                currentTheme.GetColor(UIColor.AutoCompleteSelected);
        }
        ScrollToSelected();
    }

    void Execute()
    {
        string cmds = _commandInput.text;
        if (_commandHistory.Count == 0 || _commandHistory[^1] != cmds) _commandHistory.Add(cmds);
        _commandHistoryIdx = _commandHistory.Count - 1;
        _commandInput.text = "";
        _autoCompleteContent.DestroyAllChildren();
        StarlightCommandManager.ExecuteByString(cmds);
    }
}