using System.Collections;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;

public sealed class GameResultScreen : MonoBehaviour
{
    [SerializeField] private CockpitGameStart startup;
    [SerializeField] private PlayerController movement;
    [SerializeField] private PlayerInput playerInput;
    [SerializeField] private PlatformMotion platformMotion;
    [SerializeField] private InGameSettings pauseController;
    [SerializeField] private GameObject enemy;
    [SerializeField] private GameObject windowBlackout;
    [SerializeField] private GameObject resultPanel;
    [SerializeField] private UnityEngine.UI.Text title;
    [SerializeField] private UnityEngine.UI.Text status;
    [SerializeField] private GameObject leftWarning;
    [SerializeField] private GameObject rightWarning;
    [SerializeField] private GameObject sideWarningRoot;
    [SerializeField] private GameObject[] sideWarnings;
    [SerializeField, Min(0f)] private float victoryDelay = 15f;
    [SerializeField, Min(.1f)] private float fadeDuration = 2.5f;
    public bool HasEnded { get; private set; }
    public bool IsVictory { get; private set; }
    private bool loading;

    private void Awake()
    {
        resultPanel.SetActive(false);
        if (sideWarningRoot != null) sideWarningRoot.SetActive(false);
    }

    public void ShowDefeat() => Show(false);
    public void ShowVictory() => Show(true);

    private void Show(bool victory)
    {
        if (HasEnded) return;
        HasEnded = true;
        IsVictory = victory;
        startup.EndSession();
        // Disable pause first: its cleanup can restore movement and the time scale.
        pauseController.enabled = false;
        if (!victory)
        {
            movement.enabled = false;
            playerInput.enabled = false;
            platformMotion.enabled = false;
        }
        var enemyController = enemy.GetComponent<EnemyController>();
        if (enemyController != null) { enemyController.StopAllCoroutines(); enemyController.enabled = false; }
        var agent = enemy.GetComponent<NavMeshAgent>();
        if (agent != null && agent.enabled && agent.isOnNavMesh) agent.isStopped = true;
        Time.timeScale = victory ? 1f : 0f;
        AudioListener.pause = false;
        title.text = victory ? "Победа!" : "Критическая поломка!";
        title.color = victory ? new Color(.68f, .95f, .3f) : new Color(1f, .16f, .12f);
        status.text = victory ? "МИССИЯ ЗАВЕРШЕНА" : "АВАРИЙНОЕ ОТКЛЮЧЕНИЕ";
        leftWarning.SetActive(false);
        rightWarning.SetActive(false);
        startup.SetBlackoutOpacity(0f);
        windowBlackout.SetActive(!victory);
        if (victory) StartCoroutine(VictoryEnding());
        else StartCoroutine(DarkenWindows());
    }

    private IEnumerator VictoryEnding()
    {
        // Keep the death animation, its impact sound and the cockpit messages running.
        yield return new WaitForSecondsRealtime(victoryDelay);
        movement.enabled = false;
        playerInput.enabled = false;
        platformMotion.enabled = false;
        Time.timeScale = 0f;
        windowBlackout.SetActive(true);
        yield return DarkenWindows();
    }

    private IEnumerator DarkenWindows()
    {
        float elapsed = 0f;
        while (elapsed < fadeDuration)
        {
            elapsed += Time.unscaledDeltaTime;
            startup.SetBlackoutOpacity(Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / fadeDuration)));
            yield return null;
        }
        startup.SetBlackoutOpacity(1f);
        resultPanel.SetActive(true);
        if (sideWarningRoot != null) sideWarningRoot.SetActive(!IsVictory);
    }

    private void Update()
    {
        if (!HasEnded || !resultPanel.activeSelf) return;
        bool warningVisible = !IsVictory && Mathf.Repeat(Time.unscaledTime, .8f) < .4f;
        leftWarning.SetActive(warningVisible);
        rightWarning.SetActive(warningVisible);
        if (sideWarnings != null)
            foreach (var warning in sideWarnings)
                if (warning != null) warning.SetActive(warningVisible);
    }

    public void Replay() => Reload(true);
    public void MainMenu() => Reload(false);

    private void Reload(bool startImmediately)
    {
        if (!HasEnded || !resultPanel.activeSelf || loading) return;
        loading = true;
        CockpitGameStart.StartNextGameAutomatically = startImmediately;
        Time.timeScale = 1f;
        AudioListener.pause = false;
        SceneManager.LoadScene("Game");
    }

    private void OnDestroy()
    {
        if (HasEnded) { Time.timeScale = 1f; AudioListener.pause = false; }
    }
}
