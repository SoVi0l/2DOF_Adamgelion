using UnityEngine;
using UnityEngine.InputSystem;
using LogitechG29.Sample.Input;

[DefaultExecutionOrder(-100)]
public class PlayerInput : MonoBehaviour
{
    [Header("Logitech G29")]
    public InputControllerReader wheelReader;

    [Header("Combined input")]
    [Range(-1f, 1f)] public float Steering;
    [Range(0f, 1f)] public float Throttle;
    [Range(0f, 1f)] public float Brake;

    // Retain the last selected direction between gears and while paused.
    public int DriveDirection { get; private set; } = 1;

    public bool DetonatePressed { get; private set; }
    private bool previousWheelButton;

    private void Update()
    {
        var wheel = LogitechWheelInput.Read(wheelReader);
        Steering = Mathf.Clamp(wheel.Steering, -1f, 1f);
        Throttle = FilterPedal(wheel.Throttle, .03f);
        Brake = FilterPedal(wheel.Brake, .05f);
        if (wheel.Gear != 0) DriveDirection = wheel.Gear < 0 ? -1 : 1;

        bool wheelButton = wheel.North;
        DetonatePressed = wheelButton && !previousWheelButton;
        previousWheelButton = wheelButton;

        var keyboard = Keyboard.current;
        if (keyboard == null)
            return;

        if (keyboard.rKey.isPressed) DriveDirection = -1;
        if (keyboard.digit1Key.isPressed || keyboard.digit2Key.isPressed ||
            keyboard.digit3Key.isPressed || keyboard.digit4Key.isPressed ||
            keyboard.digit5Key.isPressed || keyboard.digit6Key.isPressed)
            DriveDirection = 1;

        bool left = keyboard.aKey.isPressed;
        bool right = keyboard.dKey.isPressed;
        if (left || right)
            Steering = (right ? 1f : 0f) - (left ? 1f : 0f);
        if (keyboard.wKey.isPressed)
            Throttle = 1f;
        if (keyboard.sKey.isPressed)
            Brake = 1f;
        DetonatePressed |= keyboard.eKey.wasPressedThisFrame;
    }

    private static float FilterPedal(float value, float deadZone)
    {
        if (float.IsNaN(value) || float.IsInfinity(value)) return 0f;
        return value <= deadZone ? 0f : Mathf.InverseLerp(deadZone, 1f, value);
    }

    private void OnDisable()
    {
        Steering = Throttle = Brake = 0f;
        DetonatePressed = false;
        previousWheelButton = false;
    }
}
