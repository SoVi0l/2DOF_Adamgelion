using UnityEngine;

[RequireComponent(typeof(CharacterController), typeof(PlayerController))]
public sealed class BuildingImpactAudio : MonoBehaviour
{
    [SerializeField] private AudioSource source;
    [SerializeField] private Transform buildings;
    private PlayerController movement;
    private float lastContact = float.NegativeInfinity;
    private float nextImpact;
    private void Awake() => movement = GetComponent<PlayerController>();
    private void OnControllerColliderHit(ControllerColliderHit hit)
    {
        if (Time.timeScale <= 0f || movement == null || !movement.enabled ||
            buildings == null || !hit.transform.IsChildOf(buildings) || Mathf.Abs(hit.normal.y) > .5f)
            return;
        bool continuingContact = Time.time - lastContact < .2f;
        lastContact = Time.time;
        if (continuingContact || Time.time < nextImpact || source == null || movement.maxSpeed <= 0f)
            return;
        float impactSpeed = -Vector3.Dot(transform.forward * movement.CurrentSpeed,
            Vector3.ProjectOnPlane(hit.normal, Vector3.up).normalized);
        if (impactSpeed < movement.maxSpeed * .8f) return;
        nextImpact = Time.time + 1.2f;
        source.volume = Mathf.Lerp(.8f, 1f, Mathf.InverseLerp(.8f, 1f, impactSpeed / movement.maxSpeed));
        source.Play();
    }
}
