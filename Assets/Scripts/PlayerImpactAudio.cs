using UnityEngine;

public sealed class PlayerImpactAudio : MonoBehaviour
{
    // Existing field names retain references from the former armor-only component.
    [SerializeField] private AudioSource source;
    [SerializeField] private AudioClip hitClip;
    [SerializeField] private AudioSource buildingSource;

    private void Awake()
    {
        if (hitClip != null && hitClip.loadState == AudioDataLoadState.Unloaded)
            hitClip.LoadAudioData();
        if (buildingSource != null && buildingSource.clip != null &&
            buildingSource.clip.loadState == AudioDataLoadState.Unloaded)
            buildingSource.clip.LoadAudioData();
    }

    public void PlayEnemyHit()
    {
        if (source == null || hitClip == null || Time.timeScale <= 0f) return;
        source.clip = hitClip;
        source.Play();
    }

    public void PlayBuildingHit(float tiltDegrees)
    {
        if (tiltDegrees < 7f || buildingSource == null || Time.timeScale <= 0f) return;
        buildingSource.volume = Mathf.Lerp(.8f, 1f, Mathf.InverseLerp(7f, 15f, tiltDegrees));
        buildingSource.Play();
    }
}
