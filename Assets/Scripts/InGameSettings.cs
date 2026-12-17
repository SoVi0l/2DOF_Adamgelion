using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using LogitechG29.Sample.Input;

[DefaultExecutionOrder(-200)]
public sealed class InGameSettings : MonoBehaviour
{
    [SerializeField] private CockpitGameStart startup;
    [SerializeField] private PlayerController movement;
    [SerializeField] private PlayerInput playerInput;
    [SerializeField] private PlatformMotion platformMotion;
    [SerializeField] private GameObject settingsMenu;
    [SerializeField] private MainMenuController menuNavigation;
    [SerializeField] private GameObject windowBlackout;
    [SerializeField] private InputControllerReader wheelReader;
    [Header("Music: square on G29 / M on keyboard")]
    [SerializeField] private AudioSource musicSource;
    [SerializeField] private AudioClip[] songs = new AudioClip[2];
    public int CurrentTrack { get; private set; } = -1;
    [Header("Pause: circle on G29 / Esc on keyboard")]
    [SerializeField, Min(.1f)] private float windowFadeDuration = 1.25f;
    public bool IsPaused { get; private set; }
    public bool IsTransitioning { get; private set; }
    private Coroutine transition;
    public bool OpenedThisFrame => IsPaused && openedFrame == Time.frameCount;
    private int openedFrame;
    private bool previousPause, previousMusic;
    private bool movementWasEnabled, inputWasEnabled, platformWasEnabled, audioWasPaused;
    private float previousTimeScale;
    private bool playbackObserved;
    private int lastMusicSample;

    private void Awake()
    {
        settingsMenu.SetActive(false);
        musicSource.playOnAwake = false;
        musicSource.loop = false;
        musicSource.ignoreListenerPause = true;
        musicSource.Stop();
    }

    private void Update()
    {
        var wheel = LogitechWheelInput.Read(wheelReader);
        var keyboard = Keyboard.current;
        bool pausePressed = (wheel.East && !previousPause) ||
            (keyboard != null && keyboard.escapeKey.wasPressedThisFrame);
        bool musicPressed = (wheel.West && !previousMusic) ||
            (keyboard != null && keyboard.mKey.wasPressedThisFrame);
        previousPause = wheel.East;
        previousMusic = wheel.West;
        if (!startup.IsReadyToPlay) return;
        if (pausePressed) { if (IsPaused) Resume(); else Pause(); }
        if (musicPressed) NextSong();
        if (CurrentTrack >= 0 && !GameAudioSettings.IsRecoveringAudio)
        {
            if (musicSource.isPlaying) { playbackObserved = true; lastMusicSample = musicSource.timeSamples; }
            else if (playbackObserved) NextSong();
        }
    }

    public void Pause()
    {
        if (!startup.IsReadyToPlay || IsPaused || IsTransitioning) return;
        IsPaused = true;
        openedFrame = Time.frameCount;
        previousTimeScale = Time.timeScale;
        audioWasPaused = AudioListener.pause;
        movementWasEnabled = movement.enabled;
        inputWasEnabled = playerInput.enabled;
        platformWasEnabled = platformMotion.enabled;
        movement.enabled = false;
        playerInput.enabled = false;
        platformMotion.enabled = false;
        Time.timeScale = 0f;
        AudioListener.pause = true;
        IsTransitioning = true;
        settingsMenu.SetActive(false);
        startup.SetBlackoutOpacity(0f);
        windowBlackout.SetActive(true);
        transition = StartCoroutine(OpenPauseMenu());
    }

    private IEnumerator OpenPauseMenu()
    {
        yield return FadeWindows(0f, 1f);
        settingsMenu.SetActive(true);
        menuNavigation.OpenSettings();
        openedFrame = Time.frameCount;
        IsTransitioning = false;
        transition = null;
    }

    public void Resume()
    {
        if (!IsPaused || IsTransitioning) return;
        IsTransitioning = true;
        settingsMenu.SetActive(false);
        transition = StartCoroutine(ClosePauseMenu());
    }

    private IEnumerator ClosePauseMenu()
    {
        yield return FadeWindows(1f, 0f);
        RestoreGameplay();
        transition = null;
    }

    private IEnumerator FadeWindows(float from, float to)
    {
        float elapsed = 0f;
        startup.SetBlackoutOpacity(from);
        while (elapsed < windowFadeDuration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / windowFadeDuration));
            startup.SetBlackoutOpacity(Mathf.Lerp(from, to, t));
            yield return null;
        }
        startup.SetBlackoutOpacity(to);
    }

    private void RestoreGameplay()
    {
        if (windowBlackout != null) windowBlackout.SetActive(false);
        if (settingsMenu != null) settingsMenu.SetActive(false);
        if (startup != null) startup.SetBlackoutOpacity(1f);
        IsPaused = false;
        IsTransitioning = false;
        Time.timeScale = previousTimeScale;
        AudioListener.pause = audioWasPaused;
        if (movement != null) movement.enabled = movementWasEnabled;
        if (playerInput != null) playerInput.enabled = inputWasEnabled;
        if (platformMotion != null) platformMotion.enabled = platformWasEnabled;
    }

    public void NextSong()
    {
        if (!startup.IsReadyToPlay) return;
        musicSource.Stop();
        playbackObserved = false;
        lastMusicSample = 0;
        for (int i = CurrentTrack + 1; i < songs.Length; i++)
        {
            if (songs[i] == null) continue;
            CurrentTrack = i;
            musicSource.clip = songs[i];
            musicSource.Play();
            playbackObserved = musicSource.isPlaying;
            return;
        }
        CurrentTrack = -1;
        musicSource.clip = null;
    }

    public void RestoreMusicAfterAudioReset()
    {
        if (CurrentTrack < 0 || CurrentTrack >= songs.Length || songs[CurrentTrack] == null || musicSource.isPlaying) return;
        musicSource.clip = songs[CurrentTrack];
        musicSource.ignoreListenerPause = true;
        musicSource.Play();
        musicSource.timeSamples = Mathf.Clamp(lastMusicSample, 0, musicSource.clip.samples - 1);
        playbackObserved = musicSource.isPlaying;
    }

    private void OnDisable()
    {
        if (transition != null) StopCoroutine(transition);
        transition = null;
        if (IsPaused) RestoreGameplay();
    }
}

