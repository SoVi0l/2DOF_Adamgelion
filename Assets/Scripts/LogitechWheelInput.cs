using System;
using System.Runtime.InteropServices;
using LogitechG29.Runtime.LogitechSDK;
using LogitechG29.Sample.Input;
using UnityEngine;
using WheelDevice = LogitechG29.Runtime.LogitechG29;

public static class LogitechWheelInput
{
    public enum Backend { Automatic, InputSystem, LogitechSDK }
    public struct State
    {
        public float Steering, Throttle, Brake;
        // 1..6 = forward gears, -1 = reverse, 0 = no gear signal.
        public int Gear;
        public Vector2 Hat;
        public bool North, South, East, West, Options;
    }

    private static int frame = -1;
    private static Backend backend;
    private static InputControllerReader reader;
    private static bool hasNativeState;
    private static bool hasHidState;
    private static int nativeSlot = -1;
    private static bool nativeThrottleReady, nativeBrakeReady;
    private static bool combinedPedals;
    private static float nextPropertiesRead;
    public static State NativeState { get; private set; }
    public static State HidState { get; private set; }
    public static string NativeStatus { get; private set; }
    public static string ActiveSource { get; private set; }
    public static string RawState { get; private set; }
    public static bool ReaderEnabled => reader != null && reader.InputEnabled;
    public static int ResolvedControls => reader != null ? reader.ResolvedControlCount : 0;

    public static Backend SelectedBackend
    {
        get => backend;
        set
        {
            backend = value;
            frame = -1;
            Debug.Log("[G29] Test input backend: " + value);
        }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Reset()
    {
        frame = -1;
        backend = Backend.Automatic;
        reader = null;
        hasNativeState = hasHidState = false;
        nativeSlot = -1;
        nativeThrottleReady = nativeBrakeReady = combinedPedals = false;
        nextPropertiesRead = 0f;
        NativeState = HidState = default;
        NativeStatus = "Not polled";
        ActiveSource = "None";
        RawState = "-";
    }

    public static State Read(InputControllerReader fallback)
    {
        reader = fallback;
        if (fallback != null)
            fallback.EnsureInputEnabled();
        WheelDevice hid = null;
        foreach (var device in WheelDevice.All)
            if (device.added && device.enabled && (hid == null || device.lastUpdateTime > hid.lastUpdateTime))
                hid = device;
        // A held pedal remains valid even when the device sends no changed reports.
        hasHidState = hid != null && hid.lastUpdateTime >= 0;
        HidState = hid == null ? default : new State
        {
            Steering = hid.Steering.ReadValue(), Throttle = hid.Throttle.ReadValue(), Brake = hid.Brake.ReadValue(),
            Hat = hid.HatSwitch.ReadValue(), North = hid.NorthButton.isPressed,
            South = hid.SouthButton.isPressed, East = hid.EastButton.isPressed,
            West = hid.WestButton.isPressed, Options = hid.Options.isPressed,
            Gear = ReadHidGear(hid)
        };
        if (frame != Time.frameCount)
        {
            frame = Time.frameCount;
            hasNativeState = TryReadNative(out var state);
            NativeState = state;
        }
        return SelectState(hasNativeState, NativeState, hasHidState, HidState, backend);
    }

    private static State SelectState(bool nativeAvailable, State native, bool hidAvailable, State hid, Backend selected)
    {
        // Prefer actual HID reports. SDK connection alone does not validate its pedal samples.
        if (selected != Backend.LogitechSDK && hidAvailable)
        {
            ActiveSource = "Input System";
            return hid;
        }
        if (selected != Backend.InputSystem && nativeAvailable)
        {
            ActiveSource = "Logitech SDK";
            return native;
        }
        ActiveSource = "None";
        return default;
    }

    private static bool TryReadNative(out State state)
    {
        state = default;
        RawState = "-";
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
        if (!WheelDevice.EnsureSdkInitialized())
        {
            NativeStatus = WheelDevice.SdkStatus;
            nativeThrottleReady = nativeBrakeReady = false;
            return false;
        }
        try
        {
            if (!LogitechGsdk.LogiUpdate())
            {
                NativeStatus = "LogiUpdate returned false (check window focus and driver)";
                nativeThrottleReady = nativeBrakeReady = false;
                return false;
            }
            for (int index = 0; index < LogitechGsdk.LOGI_MAX_CONTROLLERS; index++)
            {
                if (!LogitechGsdk.LogiIsDeviceConnected(index, LogitechGsdk.LOGI_DEVICE_TYPE_WHEEL))
                    continue;
                IntPtr pointer = LogitechGsdk.LogiGetStateENGINES(index);
                if (pointer == IntPtr.Zero)
                    continue;
                var raw = Marshal.PtrToStructure<LogitechGsdk.Dijoystate2Engines>(pointer);
                if (nativeSlot != index)
                {
                    nativeSlot = index;
                    nativeThrottleReady = nativeBrakeReady = false;
                    nextPropertiesRead = 0f;
                }
                if (Time.realtimeSinceStartup >= nextPropertiesRead)
                {
                    nextPropertiesRead = Time.realtimeSinceStartup + 1f;
                    var properties = new LogitechGsdk.LogiControllerPropertiesData();
                    if (LogitechGsdk.LogiGetCurrentControllerProperties(index, ref properties) &&
                        combinedPedals != properties.combinePedals)
                    {
                        combinedPedals = properties.combinePedals;
                        nativeThrottleReady = nativeBrakeReady = false;
                    }
                }
                state = DecodeNativeSample(raw, combinedPedals);
                NativeStatus = "Connected, SDK slot " + index;
                RawState = $"X={raw.lX}, gas Y={raw.lY}, brake Rz={raw.lRz}, POV={raw.rgdwPOV[0]}";
                return true;
            }
            nativeSlot = -1;
            nativeThrottleReady = nativeBrakeReady = false;
            NativeStatus = "SDK ready, no wheel in slots 0-3";
        }
        catch (DllNotFoundException error) { NativeStatus = "DLL missing: " + error.Message; }
        catch (EntryPointNotFoundException error) { NativeStatus = "DLL entry point missing: " + error.Message; }
        catch (BadImageFormatException error) { NativeStatus = "DLL architecture mismatch: " + error.Message; }
#else
        NativeStatus = "Logitech SDK requires Windows";
#endif
        return false;
    }

    private static State DecodeNativeSample(LogitechGsdk.Dijoystate2Engines raw, bool combined)
    {
        var state = DecodeNative(raw, combined);
        // Each independent axis can become ready on a different first report.
        if (combined || raw.lY != 0) nativeThrottleReady = true;
        if (combined || raw.lRz != 0) nativeBrakeReady = true;
        if (!nativeThrottleReady) state.Throttle = 0f;
        if (!nativeBrakeReady) state.Brake = 0f;
        return state;
    }

    private static State Decode(LogitechGsdk.Dijoystate2Engines raw) => DecodeNative(raw, false);

    private static State DecodeNative(LogitechGsdk.Dijoystate2Engines raw, bool combined)
    {
        var state = new State
        {
            Steering = Mathf.Clamp(raw.lX / 32767f, -1f, 1f),
            Throttle = combined ? Mathf.Clamp01(-raw.lY / 32768f) : Mathf.Clamp01((32767f - raw.lY) / 65535f),
            Brake = combined ? Mathf.Clamp01(raw.lY / 32767f) : Mathf.Clamp01((32767f - raw.lRz) / 65535f),
            South = Pressed(raw.rgbButtons, 0), East = Pressed(raw.rgbButtons, 2),
            North = Pressed(raw.rgbButtons, 3), West = Pressed(raw.rgbButtons, 1),
            Options = Pressed(raw.rgbButtons, 9),
            Gear = ReadNativeGear(raw.rgbButtons)
        };
        if (raw.rgdwPOV != null && raw.rgdwPOV.Length > 0 && raw.rgdwPOV[0] < 36000)
        {
            float angle = raw.rgdwPOV[0] * .01f * Mathf.Deg2Rad;
            state.Hat = new Vector2(Mathf.Sin(angle), Mathf.Cos(angle));
        }
        return state;
    }

    private static int ReadHidGear(WheelDevice input)
    {
        // The plugin calls the push-down reverse position Shifter7.
        if (input.Shifter7.isPressed) return -1;
        if (input.Shifter1.isPressed) return 1;
        if (input.Shifter2.isPressed) return 2;
        if (input.Shifter3.isPressed) return 3;
        if (input.Shifter4.isPressed) return 4;
        if (input.Shifter5.isPressed) return 5;
        if (input.Shifter6.isPressed) return 6;
        return 0;
    }

    private static int ReadNativeGear(byte[] buttons)
    {
        if (Pressed(buttons, 18)) return -1;
        for (int gear = 1; gear <= 6; gear++)
            if (Pressed(buttons, 11 + gear)) return gear;
        return 0;
    }

    private static bool Pressed(byte[] buttons, int index) =>
        buttons != null && index < buttons.Length && (buttons[index] & 0x80) != 0;
}
