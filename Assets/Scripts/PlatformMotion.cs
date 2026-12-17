using System;
using UnityEngine;
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
using System.IO.MemoryMappedFiles;
#endif

[RequireComponent(typeof(CharacterController))]
public sealed class PlatformMotion : MonoBehaviour
{
    [SerializeField] private bool sendToPlatform;
    [SerializeField] private bool invertPitch;
    [SerializeField] private bool invertRoll;
    [SerializeField] private Transform buildings;
    [SerializeField] private GameHaptics haptics;
    public Transform Buildings => buildings;

    private const float TravelLimit = 15f;
    private const float EnemyAttackDuration = 0.1f;
    private const float EnemyHoldDuration = 0.1f;
    private const float ReturnSpeed = 10f;
    private enum ExplosionStage { None, Forward, Backward }
    private ExplosionStage explosionStage;
    private PlayerController movement;
    private PlayerImpactAudio impactAudio;
    private PlayerHealth health;
    private float outboundSpeed;
    private float holdDuration;
    private Vector2 tilt;
    private Vector2 target;
    private float holdUntil;
    private bool pulseActive;
    private float nextCollision;
    private float lastBuildingContact = float.NegativeInfinity;
    private float nextWrite;
    private bool suspended;
    private Vector3 commandedVelocity;
    public Vector2 PreviewTilt => tilt;

#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
    private MemoryMappedFile map;
    private MemoryMappedViewAccessor view;
    private readonly double[] telemetry = new double[6];
#endif

    private void Awake()
    {
        movement = GetComponent<PlayerController>();
        impactAudio = GetComponent<PlayerImpactAudio>();
        health = GetComponent<PlayerHealth>();
    }

    public void SetMovement(Vector3 velocity) => commandedVelocity = velocity;

    private void OnControllerColliderHit(ControllerColliderHit hit)
    {
        if (!isActiveAndEnabled || Time.timeScale <= 0f ||
            (movement != null && !movement.enabled) || buildings == null ||
            !hit.transform.IsChildOf(buildings)) return;
        ApplyBuildingImpact(hit.normal);
    }

    private void ApplyBuildingImpact(Vector3 surfaceNormal)
    {
        Vector3 normal = Vector3.ProjectOnPlane(surfaceNormal, Vector3.up);
        if (normal.sqrMagnitude < .25f || Mathf.Abs(surfaceNormal.y) > .5f) return;
        normal.Normalize();
        float speed = -Vector3.Dot(commandedVelocity, normal);
        // Scale relative to the speed limit of the actual travel direction, even while braking.
        int travelDirection = Vector3.Dot(commandedVelocity, transform.forward) < 0f ? -1 : 1;
        float maxSpeed = movement != null ? movement.GetSpeedLimit(travelDirection) : 8f;
        if (speed <= 0f || maxSpeed <= 0f) return;

        bool continuingContact = Time.unscaledTime - lastBuildingContact < .2f;
        lastBuildingContact = Time.unscaledTime;
        if (continuingContact || Time.unscaledTime < nextCollision ||
            explosionStage != ExplosionStage.None) return;
        nextCollision = Time.unscaledTime + .9f;

        float severity = Mathf.Clamp01(speed / maxSpeed);
        float strength = TravelLimit * severity;
        float duration = Mathf.Lerp(1.2f, 0.3f, severity);
        Vector3 local = transform.InverseTransformDirection(-normal);
        Vector2 direction = new Vector2(local.z, -local.x).normalized;
        StartPulse(direction * strength, duration, EnemyHoldDuration);
        haptics?.PlayCrash(local, severity);
        impactAudio?.PlayBuildingHit(strength);
        health?.TakeCollisionDamage(severity);
    }

    public void EnemyHit(int bodyPart, EnemyHitResponse.Side side)
    {
        Vector2 direction = EnemyHitResponse.GetTilt(side, bodyPart);
        if (direction == Vector2.zero) return;
        explosionStage = ExplosionStage.None;
        StartPulse(direction, EnemyAttackDuration, EnemyHoldDuration);
        haptics?.PlayHit(bodyPart);
    }

    public void Explosion()
    {
        explosionStage = ExplosionStage.Forward;
        StartPulse(new Vector2(5f, 0f), .15f, .05f);
        haptics?.PlayExplosion();
        
    }

    private void StartPulse(Vector2 direction, float duration, float hold)
    {
        // Limit each platform axis independently so diagonal hits keep their requested angles.
        target = new Vector2(Mathf.Clamp(direction.x, -TravelLimit, TravelLimit),
            Mathf.Clamp(direction.y, -TravelLimit, TravelLimit));
        outboundSpeed = Vector2.Distance(tilt, target) / Mathf.Max(.01f, duration);
        holdDuration = hold;
        pulseActive = true;
        holdUntil = float.PositiveInfinity;
    }

    private void LateUpdate()
    {
        if (pulseActive && Time.unscaledTime >= holdUntil)
        {
            if (explosionStage == ExplosionStage.Forward)
            {
                explosionStage = ExplosionStage.Backward;
                StartPulse(new Vector2(-5f, 0f), .3f, .05f);
            }
            else
            {
                explosionStage = ExplosionStage.None;
                pulseActive = false;
                target = Vector2.zero;
            }
        }
        tilt = Vector2.MoveTowards(tilt, target,
            (pulseActive ? outboundSpeed : ReturnSpeed) * Time.unscaledDeltaTime);
        if (pulseActive && float.IsPositiveInfinity(holdUntil) &&
            (tilt - target).sqrMagnitude <= .000001f)
            holdUntil = Time.unscaledTime + holdDuration;
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
        if (!sendToPlatform || suspended || !Application.isFocused)
        {
            CloseOutput();
            return;
        }
        if (Time.unscaledTime < nextWrite)
            return;
        nextWrite = Time.unscaledTime + 0.02f;
        try
        {
            if (view == null)
            {
                map = MemoryMappedFile.CreateOrOpen("2DOFMemoryDataGrabber", sizeof(double) * telemetry.Length);
                view = map.CreateViewAccessor(0, sizeof(double) * telemetry.Length);
            }
            telemetry[0] = invertPitch ? -tilt.x : tilt.x;
            telemetry[2] = invertRoll ? -tilt.y : tilt.y;
            view.WriteArray(0, telemetry, 0, telemetry.Length);
        }
        catch (Exception error)
        {
            sendToPlatform = false;
            CloseOutput();
            Debug.LogWarning("2DOF output disabled: " + error.Message, this);
        }
#endif
    }

    private void OnDisable() => ResetOutput();
    private void OnApplicationPause(bool paused)
    {
        suspended = paused;
        if (paused) ResetOutput();
    }
    private void OnApplicationFocus(bool focused) { if (!focused) ResetOutput(); }

    private void ResetOutput()
    {
        tilt = target = Vector2.zero;
        pulseActive = false;
        holdUntil = 0f;
        explosionStage = ExplosionStage.None;
        lastBuildingContact = float.NegativeInfinity;
        nextCollision = 0f;
        commandedVelocity = Vector3.zero;
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
        CloseOutput();
#endif
    }

#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
    private void CloseOutput()
    {
        if (view != null)
        {
            try
            {
                Array.Clear(telemetry, 0, telemetry.Length);
                view.WriteArray(0, telemetry, 0, telemetry.Length);
            }
            catch (Exception error)
            {
                Debug.LogWarning("2DOF neutral write failed: " + error.Message, this);
            }
            view.Dispose();
            view = null;
        }
        map?.Dispose();
        map = null;
    }
#endif
}
