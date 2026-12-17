using UnityEngine;

public sealed class CockpitSteeringWheel : MonoBehaviour
{
    [SerializeField] private PlayerInput playerInput;
    [SerializeField] private Transform steeringWheel;
    [SerializeField, Min(1f)] private float maximumAngle = 450f;

    private Quaternion neutralRotation;

    private void Awake()
    {
        if (steeringWheel != null)
            neutralRotation = steeringWheel.localRotation;
    }

    private void LateUpdate()
    {
        if (steeringWheel == null || playerInput == null)
            return;

        float angle = -Mathf.Clamp(playerInput.Steering, -1f, 1f) * maximumAngle;
        steeringWheel.localRotation = neutralRotation * Quaternion.AngleAxis(angle, Vector3.up);
    }

    private void OnDisable()
    {
        if (steeringWheel != null)
            steeringWheel.localRotation = neutralRotation;
    }
}
