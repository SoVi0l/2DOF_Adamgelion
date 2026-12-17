using UnityEngine;
using UnityEngine.UI;
using UnityEngine.InputSystem;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using LogitechG29.Sample.Input;

public class MainMenuController : MonoBehaviour
{
    public GameObject mainPanel, settingsPanel;
    public Button startButton, settingsButton, quitButton, backButton;
    public Selectable[] mainItems, settingsItems;
    public InputControllerReader wheelReader;
    public CockpitGameStart cockpitStart;
    public InGameSettings pauseController;
    public GameResultScreen resultScreen;
    private int index;
    private Vector2 previousHat;
    private bool previousSubmit, previousBack;
    private float nextMove;
    private int activatedFrame;
    private Selectable[] Items => settingsPanel != null && settingsPanel.activeSelf ? settingsItems : mainItems;

    void Start()
    {
        activatedFrame = Time.frameCount;
        var initialWheel = LogitechWheelInput.Read(wheelReader);
        previousSubmit = initialWheel.South;
        previousBack = initialWheel.East;
        if (resultScreen != null)
        {
            startButton.onClick.AddListener(resultScreen.Replay);
            quitButton.onClick.AddListener(resultScreen.MainMenu);
            var wheel = LogitechWheelInput.Read(wheelReader);
            previousSubmit = wheel.South;
            previousBack = wheel.East;
            FocusFirst();
            return;
        }
        if (cockpitStart == null && pauseController == null) ConfigureHeadsetCanvas();
        startButton.onClick.AddListener(StartGame);
        settingsButton.onClick.AddListener(OpenSettings);
        quitButton.onClick.AddListener(QuitGame);
        backButton.onClick.AddListener(CloseSettings);
        if (pauseController != null) OpenSettings();
        else CloseSettings();
    }

    private void ConfigureHeadsetCanvas()
    {
        if (!UnityEngine.XR.XRSettings.isDeviceActive || Camera.main == null)
            return;

        var canvas = GetComponent<Canvas>();
        var rect = (RectTransform)canvas.transform;
        canvas.renderMode = RenderMode.WorldSpace;
        canvas.worldCamera = Camera.main;
        rect.SetParent(Camera.main.transform, false);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.sizeDelta = new Vector2(1920f, 1080f);
        rect.localPosition = new Vector3(0f, 0f, 2f);
        rect.localRotation = Quaternion.identity;
        rect.localScale = Vector3.one * 0.001f;
    }

    public void StartGame()
    {
        if (cockpitStart != null) cockpitStart.BeginGame();
        else SceneManager.LoadScene("Game");
    }
    public void OpenSettings()
    {
        mainPanel.SetActive(false);
        settingsPanel.SetActive(true);
        // A held circle that opened pause must not immediately close its menu.
        var wheel = LogitechWheelInput.Read(wheelReader);
        previousBack = wheel.East;
        previousSubmit = wheel.South;
        nextMove = Time.unscaledTime + .25f;
        FocusFirst();
    }
    public void CloseSettings()
    {
        if (pauseController != null) { pauseController.Resume(); return; }
        settingsPanel.SetActive(false); mainPanel.SetActive(true); FocusFirst();
    }
    public void QuitGame()
    {
        pauseController?.Resume();
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }
    void FocusFirst() { index = 0; Items[0].Select(); }

    void Update()
    {
        if (Time.frameCount == activatedFrame) return;
        if (pauseController != null && (pauseController.OpenedThisFrame || pauseController.IsTransitioning)) return;
        var keyboard = Keyboard.current;
        var wheel = LogitechWheelInput.Read(wheelReader);
        var hat = wheel.Hat;
        bool submit = wheel.South;
        bool back = wheel.East;
        int vertical = 0, horizontal = 0;
        if (keyboard != null)
        {
            if (keyboard.upArrowKey.wasPressedThisFrame) vertical = -1;
            if (keyboard.downArrowKey.wasPressedThisFrame) vertical = 1;
            if (keyboard.leftArrowKey.wasPressedThisFrame) horizontal = -1;
            if (keyboard.rightArrowKey.wasPressedThisFrame) horizontal = 1;
        }
        if (Time.unscaledTime >= nextMove)
        {
            if (hat.y > .5f) vertical = -1;
            if (hat.y < -.5f) vertical = 1;
            if (hat.x > .5f) horizontal = 1;
            if (hat.x < -.5f) horizontal = -1;
            if (hat.sqrMagnitude > .1f) nextMove = Time.unscaledTime + .25f;
        }
        var selected = EventSystem.current.currentSelectedGameObject;
        for (int i = 0; i < Items.Length; i++) if (Items[i].gameObject == selected) index = i;
        if (vertical != 0) { index = (index + vertical + Items.Length) % Items.Length; Items[index].Select(); }
        if (horizontal != 0 && Items[index] is Slider slider) slider.value += horizontal * .05f;
        bool confirm = (submit && !previousSubmit) || (keyboard != null && (keyboard.fKey.wasPressedThisFrame || keyboard.enterKey.wasPressedThisFrame));
        if (confirm && Items[index] is Button button) button.onClick.Invoke();
        if (settingsPanel != null && settingsPanel.activeSelf && ((back && !previousBack) || (keyboard != null && keyboard.escapeKey.wasPressedThisFrame))) CloseSettings();
        previousHat = hat; previousSubmit = submit; previousBack = back;
    }
}
