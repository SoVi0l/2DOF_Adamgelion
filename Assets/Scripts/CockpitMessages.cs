using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public sealed class CockpitMessages : MonoBehaviour
{
    public static CockpitMessages Instance { get; private set; }
    [SerializeField] private Canvas display;
    [SerializeField] private GameObject messagePanel;
    [SerializeField] private UnityEngine.UI.Text messageText;
    [SerializeField] private GameObject attention;
    [SerializeField] private GameObject counterPanel;
    [SerializeField] private UnityEngine.UI.Text counterText;
    [SerializeField] private UnityEngine.UI.Text damageText;

    private readonly Queue<string> messages = new Queue<string>();
    private Coroutine messageRoutine;
    private Coroutine attentionRoutine;
    private Coroutine damageRoutine;
    private bool started, won, introductionFinished;
    private static readonly string[] DamageNames = {
        "повреждена спина", "повреждена левая рука", "повреждена правая рука",
        "повреждена левая нога", "повреждена правая нога", "повреждён живот"
    };
    private void Awake()
    {
        Instance = this;
        messagePanel.SetActive(true); messageText.text = string.Empty; attention.SetActive(false);
        counterPanel.SetActive(true); counterText.enabled = false; damageText.gameObject.SetActive(false);
    }
    private void OnDestroy() { if (Instance == this) Instance = null; }
    private void Update() { display.enabled = started && Time.timeScale > 0f; }
    public void BeginIntroduction()
    {
        if (started) return;
        started = true;
        display.enabled = true;
        messageRoutine = StartCoroutine(Introduction());
    }
    private IEnumerator Introduction()
    {
        Show("Он обезумел... Его нужно остановить");
        yield return new WaitForSeconds(5f);
        Show("Мы подготовили 5 ловушек");
        yield return new WaitForSeconds(5f);
        Show("Замани его в них и взорви");
        yield return new WaitForSeconds(5f);
        introductionFinished = true;
        counterText.enabled = true;
        UpdateCounter(GameManager.Instance != null ? GameManager.Instance.CompletedTraps : 0);
        messageText.text = string.Empty;
        yield return DrainMessages();
        messageRoutine = null;
    }
    private void Show(string text)
    {
        messagePanel.SetActive(true); messageText.text = "A: " + text;
        attention.SetActive(true);
        if (attentionRoutine != null) StopCoroutine(attentionRoutine);
        attentionRoutine = StartCoroutine(HideAttention());
    }
    private IEnumerator HideAttention()
    {
        yield return new WaitForSeconds(1f);
        attention.SetActive(false); attentionRoutine = null;
    }
    private IEnumerator DrainMessages()
    {
        while(messages.Count > 0)
        {
            Show(messages.Dequeue()); yield return new WaitForSeconds(5f);
        }
        messageText.text = string.Empty;
    }
    private IEnumerator RunMessages()
    {
        yield return DrainMessages(); messageRoutine = null;
    }
    private void Notify(string text)
    {
        if (!started || won) return;
        // Trap instructions are urgent and replace an older non-intro message.
        if (introductionFinished && messageRoutine != null)
        { StopCoroutine(messageRoutine); messageRoutine = null; messages.Clear(); }
        messages.Enqueue(text);
        if (messageRoutine == null) messageRoutine = StartCoroutine(RunMessages());
    }
    public void EnemyStartedChasing() => Notify("Он сел тебе на хвост! Веди его к ловушке.");
    public void LostPlayer() => Notify("он потерял тебя.");
    public void EnemyInTrap() => Notify("скорее! отходи и взрывай!");
    public void UpdateCounter(int count) { counterText.text = Mathf.Clamp(count,0,5) + "/5"; }
    public void PlayerHit(int bodyPart)
    {
        if (!started || won) return;
        damageText.text = DamageNames[Mathf.Clamp(bodyPart,0,DamageNames.Length-1)];
        damageText.gameObject.SetActive(true);

        if (damageRoutine != null) StopCoroutine(damageRoutine);
        damageRoutine = StartCoroutine(HideDamage());
    }
    private IEnumerator HideDamage()
    {
        yield return new WaitForSeconds(4f);
        damageText.gameObject.SetActive(false); damageRoutine = null;
    }
    public void Victory()
    {
        if (!started || won) return;
        won = true; messages.Clear();
        if(messageRoutine != null) StopCoroutine(messageRoutine);
        messageRoutine = StartCoroutine(VictoryMessages());
    }
    private IEnumerator VictoryMessages()
    {
        counterText.enabled = true; UpdateCounter(5);
        Show("Ты справился! Враг остановлен.");
        yield return new WaitForSeconds(5f);
        Show("Так держать. Мы в тебя верили.");
    }
}

