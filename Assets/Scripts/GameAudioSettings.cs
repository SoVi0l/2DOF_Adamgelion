using System;
using System.Collections.Generic;
using UnityEngine.XR;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Audio;

public enum GameAudioBus { Master, Music, Effects, Voice }

[DefaultExecutionOrder(-350)]
public sealed class GameAudioSettings : MonoBehaviour
{
    public Slider[] masterSliders, musicSliders, effectsSliders, voiceSliders;
    [SerializeField] private AudioMixer mixer;
    private static readonly string[] parameters = { "MasterVolume", "MusicVolume", "SPXVolume", "VoiceVolume" };
    private static readonly float[] levels = new float[4];
    private static bool loaded;
    private static bool xrWasRunning;
    public static bool IsRecoveringAudio { get; private set; }
    private readonly List<XRDisplaySubsystem> displays = new List<XRDisplaySubsystem>();
    private bool recoveryRequested, mixerRefreshRequested;
    private float recoverAfter, nextDisplayCheck;
    private struct PlayingVoice { public AudioSource source; public AudioClip clip; public int sample; }


    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Reset() { loaded = false; xrWasRunning = false; IsRecoveringAudio = false; }

    private static void Load()
    {
        if (loaded) return;
        for (int i = 0; i < levels.Length; i++)
            levels[i] = Mathf.Clamp01(PlayerPrefs.GetFloat("Adamgelion.Volume." + (GameAudioBus)i, 1f));
        loaded = true;
    }

    public static float GetLevel(GameAudioBus bus) { Load(); return levels[(int)bus]; }

    private Slider[] Sliders(GameAudioBus bus)
    {
        switch (bus)
        {
            case GameAudioBus.Master: return masterSliders;
            case GameAudioBus.Music: return musicSliders;
            case GameAudioBus.Effects: return effectsSliders;
            default: return voiceSliders;
        }
    }

    private void Awake()
    {
        Load();
        for (int i = 0; i < levels.Length; i++)
        {
            var bus = (GameAudioBus)i;
            foreach (var slider in Sliders(bus))
            {
                slider.SetValueWithoutNotify(levels[i]);
                slider.onValueChanged.AddListener(value => SetLevel(bus, value));
            }
        }
    }

    private void Start()
    {
        // The mixer owns the master gain; avoid applying it twice at the listener.
        AudioListener.volume = 1f;
        AudioListener.pause = false;
        for (int i = 0; i < levels.Length; i++) ApplyMixerLevel((GameAudioBus)i);
    }

    private void OnEnable() => AudioSettings.OnAudioConfigurationChanged += OnAudioConfigurationChanged;

    private void OnAudioConfigurationChanged(bool deviceWasChanged)
    {
        mixerRefreshRequested = true;
        if (deviceWasChanged) RequestAudioRecovery();
    }

    private void RequestAudioRecovery()
    {
        recoveryRequested = true;
        IsRecoveringAudio = true;
        recoverAfter = Time.realtimeSinceStartup + .5f;
    }

    private void Update()
    {
        if (Time.realtimeSinceStartup >= nextDisplayCheck)
        {
            nextDisplayCheck = Time.realtimeSinceStartup + .5f;
            SubsystemManager.GetSubsystems(displays);
            bool running = displays.Exists(display => display.running);
            if (running && !xrWasRunning) RequestAudioRecovery();
            xrWasRunning = running;
        }
        if (recoveryRequested && Time.realtimeSinceStartup >= recoverAfter) RecoverAudio();
        else if (mixerRefreshRequested && !recoveryRequested) RefreshMixer();
    }

    private void RefreshMixer()
    {
        mixerRefreshRequested = false;
        AudioListener.volume = 1f;
        for (int i = 0; i < levels.Length; i++) ApplyMixerLevel((GameAudioBus)i);
    }

    private void RecoverAudio()
    {
        recoveryRequested = false;
        var voices = new List<PlayingVoice>();
        foreach (var source in FindObjectsByType<AudioSource>(FindObjectsSortMode.None))
            if (source.isPlaying && source.clip != null)
                voices.Add(new PlayingVoice { source = source, clip = source.clip, sample = source.timeSamples });
        bool paused = AudioListener.pause;
        AudioSettings.Reset(AudioSettings.GetConfiguration());
        AudioListener.pause = paused;
        RefreshMixer();
        foreach (var voice in voices)
            if (voice.source != null && voice.source.isActiveAndEnabled && voice.source.clip == voice.clip && !voice.source.isPlaying)
            {
                voice.source.Play();
                voice.source.timeSamples = Mathf.Clamp(voice.sample, 0, voice.clip.samples - 1);
            }
        FindFirstObjectByType<InGameSettings>()?.RestoreMusicAfterAudioReset();
        IsRecoveringAudio = false;
    }

    private void ApplyMixerLevel(GameAudioBus bus)
    {
        if (mixer == null) return;
        float value = levels[(int)bus];
        float decibels = value <= 0.0001f ? -80f : Mathf.Log10(value) * 20f;
        mixer.SetFloat(parameters[(int)bus], decibels);
    }

    public void SetLevel(GameAudioBus bus, float value)
    {
        Load();
        value = Mathf.Clamp01(value);
        levels[(int)bus] = value;
        foreach (var slider in Sliders(bus)) slider.SetValueWithoutNotify(value);
        PlayerPrefs.SetFloat("Adamgelion.Volume." + bus, value);
        ApplyMixerLevel(bus);
    }

    private void OnDisable()
    {
        AudioSettings.OnAudioConfigurationChanged -= OnAudioConfigurationChanged;
        IsRecoveringAudio = false;
        PlayerPrefs.Save();
    }
}
