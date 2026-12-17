using UnityEngine;
using UnityEngine.Audio;

[RequireComponent(typeof(AudioSource))]
public sealed class GameAudioChannel : MonoBehaviour
{
    public GameAudioBus channel = GameAudioBus.Effects;
    public AudioMixerGroup outputGroup;

    private void Awake()
    {
        if (outputGroup != null)
            GetComponent<AudioSource>().outputAudioMixerGroup = outputGroup;
    }

}
