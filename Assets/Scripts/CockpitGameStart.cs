using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;

[DefaultExecutionOrder(-300)]
public sealed class CockpitGameStart : MonoBehaviour
{
    [SerializeField] private PlayerController playerMovement;
    [SerializeField] private PlayerInput playerInput;
    [SerializeField] private PlatformMotion platformMotion;
    [SerializeField] private GameObject enemy;
    [SerializeField] private GameObject menu;
    [SerializeField] private GameObject windowBlackout;
    [SerializeField] private Material blackoutFadeMaterial;
    [SerializeField, Min(.1f)] private float revealDuration = 2.5f;
    [SerializeField, Min(.05f)] private float menuFadeDuration = .4f;
    [SerializeField, Min(0f)] private float enemyDelayAfterStart = 15f;

    private CanvasGroup menuGroup;
    private MainMenuController menuNavigation;
    private Material runtimeBlackoutMaterial;
    public static bool StartNextGameAutomatically { get; set; }
    public bool SessionEnded { get; private set; }
    public bool HasStarted { get; private set; }
    public bool IsRevealing { get; private set; }
    public bool IsReadyToPlay => HasStarted && !IsRevealing && !SessionEnded;
    public bool EnemySpawned => enemy != null && enemy.activeInHierarchy;

    private void Awake()
    {
        playerMovement.enabled = false;
        playerInput.enabled = false;
        platformMotion.enabled = false;
        enemy.SetActive(false);
        enemy.GetComponent<EnemyController>().player = playerMovement.transform;
        var renderers = windowBlackout.GetComponentsInChildren<Renderer>(true);
        runtimeBlackoutMaterial = new Material(blackoutFadeMaterial != null ? blackoutFadeMaterial : renderers[0].sharedMaterial);
        foreach (var renderer in renderers) renderer.sharedMaterial = runtimeBlackoutMaterial;
        SetBlackoutOpacity(1f);
        menuGroup = menu.GetComponent<CanvasGroup>();
        if (menuGroup == null) menuGroup = menu.AddComponent<CanvasGroup>();
        menuGroup.alpha = 1f;
        menuGroup.interactable = true;
        menuGroup.blocksRaycasts = true;
        menuNavigation = menu.GetComponent<MainMenuController>();
        windowBlackout.SetActive(true);
        menu.SetActive(true);
    }

    private void Start()
    {
        if (!StartNextGameAutomatically) return;
        StartNextGameAutomatically = false;
        BeginGame();
    }

    public void EndSession()
    {
        SessionEnded = true;
        StopAllCoroutines();
    }

    public void BeginGame()
    {
        if (HasStarted || SessionEnded) return;
        HasStarted = true;
        IsRevealing = true;
        if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
        menuGroup.interactable = false;
        menuGroup.blocksRaycasts = false;
        if (menuNavigation != null) menuNavigation.enabled = false;
        StartCoroutine(SpawnEnemyAfterStart());
        StartCoroutine(RevealCabin());
    }

    private IEnumerator RevealCabin()
    {
        // Hide the opaque menu first so it cannot add a second layer over the front window.
        float elapsed = 0f;
        while (elapsed < menuFadeDuration)
        {
            elapsed += Time.unscaledDeltaTime;
            menuGroup.alpha = 1f - Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / menuFadeDuration));
            yield return null;
        }
        menu.SetActive(false);
        elapsed = 0f;
        while (elapsed < revealDuration)
        {
            elapsed += Time.unscaledDeltaTime;
            SetBlackoutOpacity(1f - Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / revealDuration)));
            yield return null;
        }
        windowBlackout.SetActive(false);
        // Pause reuses these panels and must always open fully opaque.
        SetBlackoutOpacity(1f);
        IsRevealing = false;
        playerInput.enabled = true;
        playerMovement.enabled = true;
        platformMotion.enabled = true;
        CockpitMessages.Instance?.BeginIntroduction();
    }

    public void SetBlackoutOpacity(float alpha)
    {
        if (runtimeBlackoutMaterial != null)
            runtimeBlackoutMaterial.SetColor("_BaseColor", new Color(0f, 0f, 0f, Mathf.Clamp01(alpha)));
    }

    private IEnumerator SpawnEnemyAfterStart()
    {
        yield return new WaitForSeconds(enemyDelayAfterStart);
        enemy.GetComponent<EnemyController>().player = playerMovement.transform;
        enemy.SetActive(true);
    }

    private void OnDestroy()
    {
        if (runtimeBlackoutMaterial != null) Destroy(runtimeBlackoutMaterial);
    }
}
