using Il2CppInterop.Runtime.InteropTypes.Arrays;
using Il2CppMonomiPark.SlimeRancher.Input;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Utilities;

namespace Starlight.Managers;

/// <summary>
/// Keeps keyboard, mouse and a controller working at once
/// </summary>
internal static class StarlightInputDeviceManager
{
    private const float StickPress   = 0.5f;
    private const float MouseMove    = 3f;
    private const float FindInterval = 1f;
    private const float RefuseWait   = 2f;

    private static readonly HashSet<int> Held = new();

    private static InputDeviceTracker tracker;
    private static float nextFind;
    private static int refusedDevice = -1;
    private static float refusedUntil;
    private static int controllerId = -1;
    private static System.IntPtr sharedActions;
    private static bool clearingMask;

    internal static void Update()
    {
        if (!Tracker()) return;

        var current = tracker._currentDevice;
        var used = UsedDevice(current);

        if (used == null) return;

        var id = Target(used).deviceId;

        if (id == refusedDevice && Time.unscaledTime < refusedUntil) return;

        if (tracker.SetInputDevice(used, false)) return;

        refusedDevice = id;
        refusedUntil = Time.unscaledTime + RefuseWait;
    }

    /// <summary>
    /// Gives the game's actions keyboard, mouse and one controller in place of its one-device mask
    /// </summary>
    internal static void Share(InputDeviceTracker owner)
    {
        var director = owner._participant?.TryCast<InputDirector>();

        if (!director) return;

        var actions = director._inputActions;

        if (!actions) return;

        sharedActions = actions.Pointer;

        clearingMask = true;

        try { actions.bindingMask = new Il2CppSystem.Nullable<InputBinding>(); }
        finally { clearingMask = false; }

        actions.devices = Devices(owner._currentDevice, director);
    }

    /// <summary>
    /// Whether a mask is the game's own one-device mask
    /// </summary>
    internal static bool BlocksMask(InputActionAsset asset) =>
        !clearingMask && sharedActions != System.IntPtr.Zero && asset != null && asset.Pointer == sharedActions;

    /// <remarks>
    /// One gamepad can show up twice: Steam Input, DS4Windows, etc.
    /// A second XInput slot -> actions happen twice
    /// </remarks>
    private static Il2CppSystem.Nullable<ReadOnlyArray<InputDevice>> Devices(InputDevice current, InputDirector director)
    {
        var devices = new List<InputDevice>();

        if (Keyboard.current != null) devices.Add(Keyboard.current);
        if (Mouse.current != null) devices.Add(Mouse.current);

        var gamepadEnabled = director._gamepadEnabled == null || director._gamepadEnabled.Value;
        var controller = gamepadEnabled ? Controller(current) : null;

        if (controller != null) devices.Add(controller);

        var array = new Il2CppReferenceArray<InputDevice>(devices.Count);

        for (var i = 0; i < devices.Count; i++)
            array[i] = devices[i];

        return new Il2CppSystem.Nullable<ReadOnlyArray<InputDevice>>(new ReadOnlyArray<InputDevice>(array));
    }

    /// <summary>
    /// The controller in use, else the last one that was and is still there, else the first gamepad
    /// </summary>
    private static InputDevice Controller(InputDevice current)
    {
        if (current != null && current.TryCast<Keyboard>() == null && current.TryCast<Mouse>() == null)
        {
            controllerId = current.deviceId;
            return current;
        }

        var all = InputSystem.devices;

        for (var i = 0; i < all.Count; i++)
            if (all[i].deviceId == controllerId && all[i].added)
                return all[i];

        var pads = Gamepad.all;

        return pads.Count > 0 ? pads[0] : null;
    }

    private static bool Tracker()
    {
        if (tracker) return true;
        if (Time.unscaledTime < nextFind) return false;

        nextFind = Time.unscaledTime + FindInterval;
        tracker = Object.FindObjectOfType<InputDeviceTracker>();

        if (!tracker) return false;

        Share(tracker);
        return true;
    }

    /// <summary>
    /// The game counts the mouse as the keyboard it pairs with
    /// </summary>
    private static InputDevice Target(InputDevice device)
    {
        if (device.TryCast<Mouse>() == null) return device;

        var keyboard = Keyboard.current;

        return keyboard != null ? keyboard : device;
    }

    /// <summary>
    /// A device that was just pressed or pushed while the current one was not
    /// </summary>
    private static InputDevice UsedDevice(InputDevice current)
    {
        var currentId = current != null ? current.deviceId : -1;
        var currentTouched = false;
        InputDevice used = null;

        var keyboard = Keyboard.current;

        if (keyboard != null && keyboard.anyKey.wasPressedThisFrame) Touch(keyboard, keyboard.deviceId);

        var mouse = Mouse.current;

        if (mouse != null)
        {
            var moved = Fresh(mouse, mouse.delta.ReadValue().magnitude > MouseMove);

            if (moved || Clicked(mouse)) Touch(mouse, Target(mouse).deviceId);
        }

        var pads = Gamepad.all;

        for (var i = 0; i < pads.Count; i++)
        {
            var pad = pads[i];

            if (pad == null) continue;

            var pushed = Fresh(pad, Pushed(pad));

            if (pushed || Pressed(pad)) Touch(pad, pad.deviceId);
        }

        return currentTouched ? null : used;

        void Touch(InputDevice device, int id)
        {
            if (id == currentId) currentTouched = true;
            else used ??= device;
        }
    }

    /// <summary>
    /// Whether an analog input just went past its threshold
    /// </summary>
    private static bool Fresh(InputDevice device, bool active)
    {
        var id = device.deviceId;

        if (!active)
        {
            Held.Remove(id);
            return false;
        }

        return Held.Add(id);
    }

    private static bool Clicked(Mouse mouse)
    {
        if (mouse.leftButton.wasPressedThisFrame || mouse.rightButton.wasPressedThisFrame) return true;
        if (mouse.middleButton.wasPressedThisFrame) return true;

        return mouse.scroll.ReadValue().sqrMagnitude > 0f;
    }

    private static bool Pressed(Gamepad pad)
    {
        if (pad.buttonSouth.wasPressedThisFrame || pad.buttonEast.wasPressedThisFrame) return true;
        if (pad.buttonWest.wasPressedThisFrame || pad.buttonNorth.wasPressedThisFrame) return true;
        if (pad.leftShoulder.wasPressedThisFrame || pad.rightShoulder.wasPressedThisFrame) return true;
        if (pad.startButton.wasPressedThisFrame || pad.selectButton.wasPressedThisFrame) return true;
        if (pad.leftStickButton.wasPressedThisFrame || pad.rightStickButton.wasPressedThisFrame) return true;

        return pad.dpad.up.wasPressedThisFrame || pad.dpad.down.wasPressedThisFrame
            || pad.dpad.left.wasPressedThisFrame || pad.dpad.right.wasPressedThisFrame;
    }

    private static bool Pushed(Gamepad pad)
    {
        if (pad.leftStick.ReadValue().magnitude > StickPress || pad.rightStick.ReadValue().magnitude > StickPress) return true;

        return pad.leftTrigger.ReadValue() > StickPress || pad.rightTrigger.ReadValue() > StickPress;
    }
}