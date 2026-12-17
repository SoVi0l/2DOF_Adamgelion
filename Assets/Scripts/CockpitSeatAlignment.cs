using UnityEngine;
using UnityEngine.XR;

public sealed class CockpitSeatAlignment : MonoBehaviour
{
    [SerializeField] private Transform cameraOffset;
    [SerializeField] private Camera headCamera;
    [SerializeField] private Transform pilotEye;
    private bool aligned;

    private void LateUpdate()
    {
        if (aligned || cameraOffset == null || headCamera == null || pilotEye == null)
            return;

        var headset = InputDevices.GetDeviceAtXRNode(XRNode.Head);
        if (!headset.TryGetFeatureValue(CommonUsages.isTracked, out bool tracked) || !tracked)
            return;

        // Establish the seated pose once. Subsequent head movement remains tracked.
        cameraOffset.localRotation = Quaternion.Euler(0f, -headCamera.transform.localEulerAngles.y, 0f);
        Vector3 seat = cameraOffset.parent.InverseTransformPoint(pilotEye.position);
        cameraOffset.localPosition = seat - cameraOffset.localRotation * headCamera.transform.localPosition;
        aligned = true;
    }
}
