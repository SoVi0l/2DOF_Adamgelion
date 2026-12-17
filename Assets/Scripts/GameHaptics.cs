using System;
using UnityEngine;
using System.Collections.Generic;
using Bhaptics.SDK2;

public sealed class GameHaptics : MonoBehaviour
{
    [SerializeField] private bool m_EnableHaptics = true;

    private readonly HashSet<string> reported = new HashSet<string>();

    private readonly List<int> activeRequests = new List<int>();

    public void PlayHit(int bodyPart)
    {
        if (bodyPart < 0 || bodyPart > 5) return;
        StopCurrentEffects();
        switch (bodyPart)
        {
            case 0: Play("hit_back"); break;
            case 1: Play("hit_left_hand"); break;
            case 2: Play("hit_right_hand"); break;
            case 3: Play("hit_left_leg"); break;
            case 4: Play("hit_right_leg"); break;
            case 5: Play("hit_front"); break;
        }
    }

    public void PlayExplosion()
    {
        StopCurrentEffects();
        Play("explosion_");
    }

    public void PlayCrash(Vector3 localDirection, float speed01)
    {
        float speed = Mathf.Clamp01(speed01);
        localDirection.y = 0f;
        if (speed <= 0f || localDirection.sqrMagnitude < 0.0001f) return;
        localDirection.Normalize();
        float frontBackIntensity = speed * Mathf.Abs(localDirection.z);
        float sideIntensity = speed * Mathf.Abs(localDirection.x);

        if (frontBackIntensity <= 0.01f && sideIntensity <= 0.01f) return;

        // Interrupt the previous event once; keep both diagonal effects together.
        StopCurrentEffects();

        if (frontBackIntensity > 0.01f)
        {
            string eventId = localDirection.z >= 0f
                ? "crash_front"
                : "crash_back";

            Play(eventId, frontBackIntensity);
        }

        if (sideIntensity > 0.01f)
        {
            string eventId = localDirection.x >= 0f
                ? "crash_right"
                : "crash_left";

            Play(eventId, sideIntensity);
        }
    }

    private void Play(string eventId, float intensity = 1f)
    {
        if (!m_EnableHaptics) return;
        // Let the SDK decide availability; the connection monitor is diagnostic only.

        intensity = Mathf.Clamp01(intensity);

        if (intensity <= 0f)
            return;

        int requestId;
        try { requestId = BhapticsLibrary.PlayParam(eventId, intensity, 1f); }
        catch (Exception error)
        {
            if (reported.Add("play-error:" + error.GetType().Name))
                Debug.LogWarning("[Haptics] Playback failed: " + eventId + "; " + error.GetType().Name + ": " + error.Message, this);
            return;
        }
        if (requestId < 0)
        {
            if (reported.Add("rejected:" + eventId))
                Debug.LogWarning("[Haptics] Event rejected by SDK: " + eventId, this);
        }
        else
        {
            activeRequests.Add(requestId);
            if (!reported.Add("accepted:" + eventId)) return;
            // An accepted request is not proof of physical vibration.
            Debug.Log("[Haptics] Event accepted: " + eventId + "; request=" + requestId, this);
        }
    }

    private void StopCurrentEffects()
    {
        // Stop only requests started by this component, not other SDK users.
        foreach (int requestId in activeRequests)
        {
            try { BhapticsLibrary.StopInt(requestId); }
            catch (Exception error)
            {
                // A failed interruption must not prevent the next effect.
                if (reported.Add("stop-error:" + error.GetType().Name))
                    Debug.LogWarning("[Haptics] Stop failed: " + error.GetType().Name + ": " + error.Message, this);
            }
        }
        activeRequests.Clear();
    }

    private void OnDisable()
    {
        StopCurrentEffects();
    }

}
