using Il2CppInterop.Runtime.InteropTypes.Arrays;
using Il2CppMonomiPark.SlimeRancher.UI;
using Il2CppTMPro;
using Starlight.Enums;
using Starlight.Enums.Sounds;
using Starlight.Popups;
using Starlight.UI.Blueprints;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Starlight.Managers;

/// <summary>
/// Controller support for Starlight's menus & popups
/// </summary>
internal static class StarlightControllerManager
{
    private const float StickPress   = 0.5f;
    private const float StickScroll  = 0.2f;
    private const float RepeatDelay  = 0.4f;
    private const float RepeatRate   = 0.09f;
    private const float ScrollSpeed  = 1400f;
    private const float SliderSteps  = 20f;
    private const float LongSlider   = 50f;
    private const float FastAfter    = 1f;
    private const float FastSteps    = 5f;
    private const float AreaStep     = 0.01f;
    private const float AreaSpeed    = 0.7f;
    private const float FrameWidth   = 4f;
    private const float FrameEdge    = 2f;
    private const float FramePadding = 6f;
    private const float ViewMargin   = 12f;
    private const float DoubleTyped  = 0.08f;

    private static readonly Il2CppStructArray<Vector3> Corners             = new(4);
    private static readonly Dictionary<int, Selectable> LastSelected        = new();
    private static readonly Dictionary<int, Rect> LastSpot                  = new();
    private static readonly List<(Button Button, ControllerRole Role)> Roles = new();
    private static readonly List<(Selectable Control, System.Action<Vector2> Moved)> Areas = new();
    private static readonly List<ScrollByMenuKeys> Muted                     = new();

    private static bool usingPad;

    /// <summary>
    /// Whether the controller has control of the menus right now, rather than the mouse
    /// </summary>
    internal static bool UsingPad => usingPad;
    private static Vector2Int heldDirection;
    private static float nextRepeat;
    private static float heldSince;
    private static EventSystem quietedSystem;
    private static bool quietedSent;
    private static RectTransform frame;
    private static RectTransform grabMark;
    private static Selectable grabbed;
    private static TMP_InputField pendingField;
    private static TMP_InputField keyboardField;
    private static TMP_InputField.OnValidateInput keptValidation;
    private static char lastTyped;
    private static float lastTypedAt;

    internal static void Update()
    {
        if (keyboardField != null && KeyboardDone()) CloseKeyboard();

        var menu = MenuEUtil.GetOpenMenu();

        if (menu == null)
        {
            Release();
            return;
        }

        if (!menu.controllerNavigation && !TopPopUp())
        {
            heldDirection = Vector2Int.zero;
            MuteKeyScrolling(false);
            HideFrame();
            return;
        }

        var system = EventSystem.current;

        if (!system)
        {
            HideFrame();
            return;
        }

        Quiet(system);

        var pad = Gamepad.current;

        if (MouseUsed()) usingPad = false;
        if (pad != null && PadUsed(pad)) usingPad = true;

        if (!usingPad || pad == null)
        {
            grabbed = null;
            heldDirection = Vector2Int.zero;
            MuteKeyScrolling(false);
            HideFrame();
            LetGoOfClicked(system);
            return;
        }

        MuteKeyScrolling(true);

        var popUp = TopPopUp();
        var scope = popUp ? popUp.transform : menu.transform;
        var selected = Current(system, scope);

        var scopeId = scope.GetInstanceID();

        if (StarlightKeybindManager.Capturing != null)
        {
            if (pad.buttonEast.wasPressedThisFrame) MenuEUtil.PressCloseUI();

            heldDirection = Vector2Int.zero;
            UpdateFrame(selected);
            return;
        }

        if (pendingField != null)
        {
            if (!pad.buttonSouth.isPressed)
            {
                if (pendingField && selected != null && pendingField == selected.GetComponent<TMP_InputField>()) StartEditing(pendingField);

                pendingField = null;
            }

            UpdateFrame(selected);
            return;
        }

        if (selected == null)
        {
            if (LastSelected.TryGetValue(scopeId, out var last) && Usable(last, scope))
                selected = last;
            else if (LastSpot.TryGetValue(scopeId, out var spot))
                selected = Nearest(scope, spot);

            selected ??= Default(scope);

            if (selected != null) Select(system, selected);

            Direction(pad);
            UpdateFrame(selected);
            return;
        }

        var field = selected.GetComponent<TMP_InputField>();
        var editing = field != null && field.isFocused;
        var slider = selected.TryCast<Slider>();

        var area = AreaOf(selected);

        if (grabbed != null && grabbed != selected) grabbed = null;

        if (pad.buttonEast.wasPressedThisFrame)
        {
            if (grabbed != null) grabbed = null;
            else if (editing) StopEditing(field);
            else if (popUp) popUp.OnCloseUIPressed();
            else MenuEUtil.PressCloseUI();

            UpdateFrame(Current(system, scope));
            return;
        }

        var flip = pad.rightTrigger.wasPressedThisFrame ? 1 : pad.leftTrigger.wasPressedThisFrame ? -1 : 0;

        if (flip != 0)
        {
            grabbed = null;

            if (editing) StopEditing(field);

            FlipPage(system, scope, flip);
            UpdateFrame(Current(system, scope));
            return;
        }

        if (pad.buttonSouth.wasPressedThisFrame)
        {
            if (slider != null || area != null)
            {
                grabbed = grabbed == null ? selected : null;
                AudioEUtil.PlaySound(MenuSound.Click);
            }
            else if (field == null) Submit(system, selected);
            else if (editing) StopEditing(field);
            else pendingField = field;

            UpdateFrame(Current(system, scope));
            return;
        }

        var by = pad.rightShoulder.wasPressedThisFrame ? 1 : pad.leftShoulder.wasPressedThisFrame ? -1 : 0;

        if (by != 0 && NavigationUIBlueprintV01.ShiftTab(scope, by))
        {
            grabbed = null;
            AudioEUtil.PlaySound(MenuSound.SelectCategory);
            LastSelected.Remove(scopeId);
            LastSpot.Remove(scopeId);
            system.SetSelectedGameObject(null);
            HideFrame();
            return;
        }

        if (grabbed != null && area != null)
        {
            MoveIn(area, pad);
            UpdateFrame(selected);
            return;
        }

        var direction = Direction(pad);

        if (direction != Vector2Int.zero)
        {
            if (editing) StopEditing(field);

            if (grabbed != null && slider != null && Along(slider, direction)) Slide(slider, direction);
            else
            {
                grabbed = null;

                var next = Neighbour(selected, direction, scope);

                if (next != null)
                {
                    Select(system, next);
                    AudioEUtil.PlaySound(MenuSound.ButtonFocused);
                    selected = next;
                }
            }
        }

        Scroll(selected, scope, pad.rightStick.ReadValue().y);

        LastSelected[scopeId] = selected;
        LastSpot[scopeId] = Bounds(selected.transform);
        UpdateFrame(selected);
    }

    internal static void OpenKeyboard(TMP_InputField field) => StartEditing(field);

    private static void StartEditing(TMP_InputField field)
    {
        if (!SteamEUtil.OpenKeyboard(field))
        {
            StarlightKeyboardPopUp.Open(field);
            return;
        }

        field.ActivateInputField();
        Guard(field);
    }

    private static void StopEditing(TMP_InputField field)
    {
        field.DeactivateInputField();
        CloseKeyboard();
    }

    /// <remarks>
    /// Typing can end without the controller
    /// examples: Enter on Steam's keyboard, escape, a click elsewhere, the mouse
    /// </remarks>
    private static bool KeyboardDone()
    {
        if (!keyboardField || !keyboardField.isFocused) return true;
        if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame) return true;

        return MouseUsed();
    }

    private static void CloseKeyboard()
    {
        if (keyboardField == null) return;

        SteamEUtil.CloseKeyboard();
        Unguard();
    }

    private static void Guard(TMP_InputField field)
    {
        Unguard();

        keyboardField = field;
        keptValidation = field.onValidateInput;
        lastTyped = '\0';
        field.onValidateInput = (System.Func<string, int, char, char>)Filter;
    }

    private static void Unguard()
    {
        if (keyboardField) keyboardField.onValidateInput = keptValidation;

        keyboardField = null;
        keptValidation = null;
    }

    private static char Filter(string text, int position, char typed)
    {
        var now = Time.realtimeSinceStartup;

        if (typed == lastTyped && now - lastTypedAt < DoubleTyped) return '\0';

        lastTyped = typed;
        lastTypedAt = now;

        if (keptValidation != null) return keptValidation.Invoke(text, position, typed);

        return keyboardField ? keyboardField.Validate(text, position, typed) : typed;
    }

    private static void MuteKeyScrolling(bool mute)
    {
        if (!mute)
        {
            if (Muted.Count == 0) return;

            foreach (var scroll in Muted)
                if (scroll)
                    scroll.enabled = true;

            Muted.Clear();
            return;
        }

        Muted.RemoveAll(scroll => !scroll);

        foreach (var scroll in StarlightEntryPoint.StarlightStuff.GetComponentsInChildren<ScrollByMenuKeys>())
        {
            if (!scroll.enabled) continue;

            scroll.enabled = false;
            Muted.Add(scroll);
        }
    }

    /// <summary>
    /// Remembers a button's role for a controller
    /// </summary>
    internal static void Register(Button button, ControllerRole role)
    {
        Roles.RemoveAll(entry => !entry.Button);
        Roles.Add((button, role));
    }

    /// <summary>
    /// Registers an area a controller can take hold of and move around in
    /// </summary>
    /// <param name="control"> What is selected </param>
    /// <param name="moved"> Called with how far to move, 1 is from one edge to the other </param>
    internal static void RegisterArea(Selectable control, System.Action<Vector2> moved)
    {
        Areas.RemoveAll(entry => !entry.Control);
        Areas.Add((control, moved));
    }

    private static System.Action<Vector2> AreaOf(Selectable control)
    {
        foreach (var entry in Areas)
            if (entry.Control && entry.Control == control) return entry.Moved;

        return null;
    }

    /// <remarks>
    /// The stick goes anywhere, faster the further it is pushed, the d-pad takes small steps
    /// </remarks>
    private static void MoveIn(System.Action<Vector2> area, Gamepad pad)
    {
        if (pad.dpad.ReadValue().sqrMagnitude > 0f)
        {
            var step = Direction(pad);

            if (step != Vector2Int.zero) area(new Vector2(step.x, step.y) * AreaStep);

            return;
        }

        heldDirection = Vector2Int.zero;

        var stick = pad.leftStick.ReadValue();

        if (stick.magnitude > StickScroll) area(stick * (stick.magnitude * AreaSpeed * Time.unscaledDeltaTime));
    }

    /// <summary>
    /// Presses the menu's back button
    /// </summary>
    internal static bool PressBack(Transform scope)
    {
        var system = EventSystem.current;

        for (var i = Roles.Count - 1; i >= 0; i--)
        {
            var (button, role) = Roles[i];

            if (role != ControllerRole.Back || !Usable(button, scope)) continue;

            button.OnSubmit(new BaseEventData(system));
            return true;
        }

        return false;
    }

    /// <summary>
    /// Presses the page next to the shown one, in the topmost row of pages
    /// </summary>
    private static void FlipPage(EventSystem system, Transform scope, int by)
    {
        Button shown = null;
        var shownRect = Rect.zero;

        foreach (var (button, role) in Roles)
        {
            if (role != ControllerRole.ShownPage || !button || !button.gameObject.activeInHierarchy || !button.transform.IsChildOf(scope)) continue;

            var rect = Bounds(button.transform);

            if (shown != null && rect.center.y <= shownRect.center.y) continue;

            shown = button;
            shownRect = rect;
        }

        if (shown == null) return;

        Button next = null;
        var nextX = 0f;

        foreach (var (button, role) in Roles)
        {
            if (role != ControllerRole.Page || !Usable(button, scope) || button.transform.parent != shown.transform.parent) continue;

            var rect = Bounds(button.transform);

            if (Mathf.Abs(rect.center.y - shownRect.center.y) > shownRect.height * 0.5f) continue;

            var x = (rect.center.x - shownRect.center.x) * by;

            if (x <= 0f || (next != null && x >= nextX)) continue;

            next = button;
            nextX = x;
        }

        if (next != null) next.OnSubmit(new BaseEventData(system));
    }

    /// <summary>
    /// The control closest to where the selection was, for menus that redraw
    /// </summary>
    private static Selectable Nearest(Transform scope, Rect spot)
    {
        Selectable best = null;
        var bestScore = float.MaxValue;

        foreach (var control in Candidates(scope))
        {
            var center = Bounds(control.transform).center;
            var score = Mathf.Abs(center.x - spot.center.x) + Mathf.Abs(center.y - spot.center.y) * 2f;

            if (score >= bestScore) continue;

            best = control;
            bestScore = score;
        }

        return best;
    }

    /// <remarks>
    /// A clicked button stays selected and keeps its selected color, so with the mouse two keys look lit
    /// </remarks>
    private static void LetGoOfClicked(EventSystem system)
    {
        var mouse = Mouse.current;

        if (mouse == null || !mouse.leftButton.wasReleasedThisFrame) return;

        var selected = system.currentSelectedGameObject;

        if (!selected || selected.GetComponent<TMP_InputField>()) return;
        if (!selected.transform.IsChildOf(StarlightEntryPoint.StarlightStuff.transform)) return;

        system.SetSelectedGameObject(null);
    }

    private static void Release()
    {
        usingPad = false;
        heldDirection = Vector2Int.zero;
        grabbed = null;
        pendingField = null;
        CloseKeyboard();
        MuteKeyScrolling(false);
        LastSelected.Clear();
        LastSpot.Clear();
        HideFrame();

        if (quietedSystem) quietedSystem.sendNavigationEvents = quietedSent;

        quietedSystem = null;
    }

    private static void Quiet(EventSystem system)
    {
        if (quietedSystem != system)
        {
            if (quietedSystem) quietedSystem.sendNavigationEvents = quietedSent;

            quietedSystem = system;
            quietedSent = system.sendNavigationEvents;
        }

        system.sendNavigationEvents = false;
    }

    private static bool MouseUsed()
    {
        var mouse = Mouse.current;

        if (mouse == null) return false;

        return mouse.delta.ReadValue().sqrMagnitude > 4f || mouse.leftButton.wasPressedThisFrame
            || mouse.rightButton.wasPressedThisFrame || mouse.scroll.ReadValue().sqrMagnitude > 0f;
    }

    private static bool PadUsed(Gamepad pad)
    {
        if (pad.buttonSouth.wasPressedThisFrame || pad.buttonEast.wasPressedThisFrame) return true;
        if (pad.leftShoulder.wasPressedThisFrame || pad.rightShoulder.wasPressedThisFrame) return true;
        if (pad.leftTrigger.wasPressedThisFrame || pad.rightTrigger.wasPressedThisFrame) return true;
        if (pad.dpad.ReadValue().sqrMagnitude > 0f) return true;

        return pad.leftStick.ReadValue().magnitude > StickPress || Mathf.Abs(pad.rightStick.ReadValue().y) > StickScroll;
    }

    private static StarlightPopUp TopPopUp()
    {
        for (var i = MenuEUtil.OpenPopUps.Count - 1; i >= 0; i--)
        {
            var popUp = MenuEUtil.OpenPopUps[i];

            if (popUp && popUp.gameObject.activeInHierarchy) return popUp;
        }

        return null;
    }

    private static Selectable Current(EventSystem system, Transform scope)
    {
        var selected = system.currentSelectedGameObject;

        if (!selected) return null;

        var control = selected.GetComponent<Selectable>();

        return Usable(control, scope) ? control : null;
    }

    private static bool Usable(Selectable control, Transform scope)
    {
        if (!control || !control.gameObject.activeInHierarchy) return false;
        if (!control.IsActive() || !control.IsInteractable()) return false;
        if (control.TryCast<Scrollbar>() != null) return false;
        if (!control.transform.IsChildOf(scope)) return false;

        var rect = Bounds(control.transform);

        if (rect.width < 1f || rect.height < 1f) return false;

        return Viewport(control.transform, scope) != null || Canvas().rect.Overlaps(rect);
    }

    private static List<Selectable> Candidates(Transform scope)
    {
        var candidates = new List<Selectable>();

        foreach (var control in scope.GetComponentsInChildren<Selectable>(false))
            if (Usable(control, scope))
                candidates.Add(control);

        return candidates;
    }

    private static Selectable Default(Transform scope)
    {
        Selectable best = null;
        var bestRect = Rect.zero;

        foreach (var control in Candidates(scope))
        {
            if (NavigationUIBlueprintV01.IsTabButton(control.transform)) continue;
            if (!InView(control.transform, scope)) continue;

            var rect = Bounds(control.transform);

            if (best == null)
            {
                best = control;
                bestRect = rect;
                continue;
            }

            var sameRow = Mathf.Abs(rect.yMax - bestRect.yMax) < Mathf.Min(rect.height, bestRect.height) * 0.5f;

            if (sameRow ? rect.xMin >= bestRect.xMin : rect.yMax <= bestRect.yMax) continue;

            best = control;
            bestRect = rect;
        }

        if (best != null) return best;

        var all = Candidates(scope);

        return all.Count > 0 ? all[0] : null;
    }

    private static Selectable Neighbour(Selectable from, Vector2Int direction, Transform scope)
    {
        var start = Bounds(from.transform);
        var sideways = direction.x != 0;
        var ahead = new List<(Selectable Control, Rect Rect, float Along)>();

        foreach (var control in Candidates(scope))
        {
            if (control == from) continue;

            var rect = Bounds(control.transform);
            var along = sideways ? (rect.center.x - start.center.x) * direction.x : (rect.center.y - start.center.y) * direction.y;

            if (along <= 1f) continue;

            ahead.Add((control, rect, along));
        }

        var lined = ahead.FindAll(entry => Across(start, entry.Rect, sideways) <= 0f);

        if (lined.Count == 0)
        {
            if (sideways && NavigationUIBlueprintV01.IsTabButton(from.transform)) return null;

            Selectable near = null;
            var nearAcross = float.MaxValue;
            var nearAlong = float.MaxValue;

            foreach (var entry in ahead)
            {
                var across = Across(start, entry.Rect, sideways);
                var reach = sideways ? Gap(start.xMin, start.xMax, entry.Rect.xMin, entry.Rect.xMax) * 0.75f : start.width * 1.5f;

                if (across > reach || across > nearAcross || (across == nearAcross && entry.Along >= nearAlong)) continue;

                near = entry.Control;
                nearAcross = across;
                nearAlong = entry.Along;
            }

            return near;
        }

        ahead = lined;

        if (sideways)
        {
            var closest = ahead[0];

            foreach (var entry in ahead)
                if (entry.Along < closest.Along)
                    closest = entry;

            return closest.Control;
        }

        var rowEdge = float.MaxValue;

        foreach (var entry in ahead)
            rowEdge = Mathf.Min(rowEdge, Edge(start, entry.Rect, direction.y));

        var tolerance = start.height * 0.5f;
        Selectable best = null;
        var bestScore = float.MaxValue;

        foreach (var entry in ahead)
        {
            if (Edge(start, entry.Rect, direction.y) > rowEdge + tolerance) continue;

            var score = Gap(start.xMin, start.xMax, entry.Rect.xMin, entry.Rect.xMax) * 4f + Mathf.Abs(entry.Rect.center.x - start.center.x);

            if (score >= bestScore) continue;

            best = entry.Control;
            bestScore = score;
        }

        return best;
    }

    /// <summary>
    /// How far a rect's near edge lies past the selection's, up or down
    /// </summary>
    private static float Edge(Rect from, Rect to, int up) => up > 0 ? to.yMin - from.yMax : from.yMin - to.yMax;

    private static float Across(Rect from, Rect to, bool sideways) =>
        sideways ? Gap(from.yMin, from.yMax, to.yMin, to.yMax) : Gap(from.xMin, from.xMax, to.xMin, to.xMax);

    private static float Gap(float minA, float maxA, float minB, float maxB)
    {
        if (maxB < minA) return minA - maxB;
        if (minB > maxA) return minB - maxA;

        return 0f;
    }

    private static Vector2Int Direction(Gamepad pad)
    {
        var dpad = pad.dpad.ReadValue();
        var stick = pad.leftStick.ReadValue();
        var input = dpad.sqrMagnitude > 0f ? dpad : stick.magnitude > StickPress ? stick : Vector2.zero;

        var held = input == Vector2.zero
            ? Vector2Int.zero
            : Mathf.Abs(input.x) > Mathf.Abs(input.y)
                ? new Vector2Int(input.x > 0f ? 1 : -1, 0)
                : new Vector2Int(0, input.y > 0f ? 1 : -1);

        var now = Time.unscaledTime;

        if (held == Vector2Int.zero)
        {
            heldDirection = held;
            return held;
        }

        if (held != heldDirection)
        {
            heldDirection = held;
            heldSince = now;
            nextRepeat = now + RepeatDelay;
            return held;
        }

        if (now < nextRepeat) return Vector2Int.zero;

        nextRepeat = now + RepeatRate;
        return held;
    }

    private static void Select(EventSystem system, Selectable control)
    {
        var field = control.GetComponent<TMP_InputField>();
        var activates = field != null && field.shouldActivateOnSelect;

        if (activates) field.shouldActivateOnSelect = false;

        system.SetSelectedGameObject(control.gameObject);

        if (activates) field.shouldActivateOnSelect = true;

        ShowInView(control.transform);
    }

    private static void Submit(EventSystem system, Selectable control)
    {
        var data = new BaseEventData(system);
        var button = control.TryCast<Button>();

        if (button != null)
        {
            button.OnSubmit(data);
            return;
        }

        var toggle = control.TryCast<Toggle>();

        if (toggle != null)
        {
            toggle.OnSubmit(data);
            return;
        }

        var dropdown = control.TryCast<TMP_Dropdown>();

        if (dropdown != null) dropdown.OnSubmit(data);
    }

    private static bool Along(Slider slider, Vector2Int direction)
    {
        var horizontal = slider.direction is Slider.Direction.LeftToRight or Slider.Direction.RightToLeft;

        return horizontal ? direction.x != 0 : direction.y != 0;
    }

    private static bool Slide(Selectable control, Vector2Int direction)
    {
        var slider = control.TryCast<Slider>();

        if (slider == null) return false;

        var horizontal = slider.direction is Slider.Direction.LeftToRight or Slider.Direction.RightToLeft;
        var reversed = slider.direction is Slider.Direction.RightToLeft or Slider.Direction.TopToBottom;
        var sign = horizontal ? direction.x : direction.y;

        if (sign == 0) return false;
        if (reversed) sign = -sign;

        var range = slider.maxValue - slider.minValue;
        var step = slider.wholeNumbers ? 1f : range / SliderSteps;

        if (range / step > LongSlider && Time.unscaledTime - heldSince > FastAfter) step *= FastSteps;

        var moved = Mathf.Clamp(slider.value + (sign * step), slider.minValue, slider.maxValue);

        if (Mathf.Approximately(moved, slider.value)) return false;

        slider.value = moved;
        return true;
    }

    private static void Scroll(Selectable selected, Transform scope, float amount)
    {
        if (Mathf.Abs(amount) < StickScroll) return;

        var scroll = selected ? selected.GetComponentInParent<ScrollRect>() : null;

        if (!scroll || !scroll.transform.IsChildOf(scope)) scroll = scope.GetComponentInChildren<ScrollRect>();
        if (!scroll || !scroll.content || !scroll.vertical) return;

        var content = scroll.content;
        var position = content.anchoredPosition;

        position.y -= amount * ScrollSpeed * UIBlueprint.ScaleFactor * Time.unscaledDeltaTime;
        content.anchoredPosition = position;
        Clamp(scroll);
    }

    private static RectTransform Viewport(Transform control, Transform scope)
    {
        var scroll = control.GetComponentInParent<ScrollRect>();

        if (!scroll || !scroll.transform.IsChildOf(scope)) return null;

        return scroll.viewport ? scroll.viewport : scroll.GetComponent<RectTransform>();
    }

    private static bool InView(Transform control, Transform scope)
    {
        var viewport = Viewport(control, scope);

        if (viewport == null) return true;

        var rect = Bounds(control);

        return Bounds(viewport).Contains(rect.center);
    }

    private static void ShowInView(Transform control)
    {
        var scroll = control.GetComponentInParent<ScrollRect>();

        while (scroll)
        {
            var viewport = scroll.viewport ? scroll.viewport : scroll.GetComponent<RectTransform>();
            var content = scroll.content;

            if (content && scroll.vertical && content.rect.height > viewport.rect.height)
            {
                var view = Bounds(viewport);
                var rect = Bounds(control);
                var margin = ViewMargin * UIBlueprint.ScaleFactor;
                var shift = 0f;

                if (rect.yMax > view.yMax - margin) shift = rect.yMax - (view.yMax - margin);
                else if (rect.yMin < view.yMin + margin) shift = rect.yMin - (view.yMin + margin);

                if (shift != 0f)
                {
                    var parent = content.parent;
                    var local = parent.InverseTransformVector(Canvas().transform.TransformVector(new Vector3(0f, shift, 0f)));
                    var position = content.anchoredPosition;

                    position.y -= local.y;
                    content.anchoredPosition = position;
                    Clamp(scroll);
                }
            }

            var outer = scroll.transform.parent;

            scroll = outer ? outer.GetComponentInParent<ScrollRect>() : null;
        }
    }

    private static void Clamp(ScrollRect scroll)
    {
        scroll.StopMovement();
        scroll.verticalNormalizedPosition = Mathf.Clamp01(scroll.verticalNormalizedPosition);
    }

    private static RectTransform Canvas() => StarlightEntryPoint.StarlightStuff.GetComponent<RectTransform>();

    /// <summary>
    /// A control's rect in the space of Starlight's canvas
    /// </summary>
    private static Rect Bounds(Transform control)
    {
        var rect = control.TryCast<RectTransform>();

        if (rect == null) return Rect.zero;

        rect.GetWorldCorners(Corners);

        var canvas = Canvas();
        var min = canvas.InverseTransformPoint(Corners[0]);
        var max = canvas.InverseTransformPoint(Corners[2]);

        return Rect.MinMaxRect(Mathf.Min(min.x, max.x), Mathf.Min(min.y, max.y), Mathf.Max(min.x, max.x), Mathf.Max(min.y, max.y));
    }

    private static void UpdateFrame(Selectable selected)
    {
        if (selected == null)
        {
            HideFrame();
            return;
        }

        var rect = Bounds(selected.transform);
        var scroll = selected.GetComponentInParent<ScrollRect>();

        if (scroll && !Bounds(scroll.viewport ? scroll.viewport : scroll.transform).Contains(rect.center))
        {
            HideFrame();
            return;
        }

        if (!frame) frame = CreateFrame();

        var padding = FramePadding * UIBlueprint.ScaleFactor * 2f;

        frame.gameObject.SetActive(true);
        grabMark.gameObject.SetActive(grabbed != null);
        frame.SetAsLastSibling();
        frame.localPosition = rect.center;
        frame.sizeDelta = rect.size + new Vector2(padding, padding);
    }

    private static void HideFrame()
    {
        if (frame) frame.gameObject.SetActive(false);
    }

    private static RectTransform CreateFrame()
    {
        var root = new GameObject("StarlightControllerFocus");
        var rect = root.AddComponent<RectTransform>();

        rect.SetParent(StarlightEntryPoint.StarlightStuff.transform, false);
        rect.anchorMin = new Vector2(0.5f, 0.5f);
        rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot     = new Vector2(0.5f, 0.5f);

        var edge = FrameEdge * UIBlueprint.ScaleFactor;
        var width = FrameWidth * UIBlueprint.ScaleFactor;

        Border(rect, 0f, edge + width, new Color(0f, 0f, 0f, 0.6f));
        Border(rect, edge, width, Color.white);

        grabMark = new GameObject("Grabbed").AddComponent<RectTransform>();
        grabMark.SetParent(rect, false);
        grabMark.anchorMin = Vector2.zero;
        grabMark.anchorMax = Vector2.one;
        grabMark.offsetMin = Vector2.zero;
        grabMark.offsetMax = Vector2.zero;

        Border(grabMark, edge, width, new Color(1f, 0.75f, 0.2f));
        grabMark.gameObject.SetActive(false);

        return rect;
    }

    private static void Border(RectTransform parent, float inset, float width, Color color)
    {
        Edge(parent, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(inset, -inset - width), new Vector2(-inset, -inset), color);
        Edge(parent, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(inset, inset), new Vector2(-inset, inset + width), color);
        Edge(parent, new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(inset, inset), new Vector2(inset + width, -inset), color);
        Edge(parent, new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(-inset - width, inset), new Vector2(-inset, -inset), color);
    }

    private static void Edge(RectTransform parent, Vector2 anchorMin, Vector2 anchorMax, Vector2 offsetMin, Vector2 offsetMax, Color color)
    {
        var edge = new GameObject("Edge");
        var rect = edge.AddComponent<RectTransform>();

        rect.SetParent(parent, false);
        rect.anchorMin = anchorMin;
        rect.anchorMax = anchorMax;
        rect.offsetMin = offsetMin;
        rect.offsetMax = offsetMax;

        var image = edge.AddComponent<Image>();

        image.color = color;
        image.raycastTarget = false;
    }
}