
using System.Collections;

using UnityEngine;

using UnityEngine.SceneManagement;

public class GameManager : MonoBehaviour
{
    public static GameManager Instance { get; private set; }

    [Header("��������")]
    public int totalTraps = 5;

    private int completedTraps;

    private bool won;
    [SerializeField] private GameResultScreen resultScreen;

    public int CompletedTraps => completedTraps;

    void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
    }

    public void RegisterTrapExplosion(int trapNumber)
    {
        completedTraps++;
        CockpitMessages.Instance?.UpdateCounter(completedTraps);

        Debug.Log("������� �������� �������: " +
                  completedTraps + "/" + totalTraps);
    }

    public void Win()
    {
        if (won)
            return;

        won = true;
        CockpitMessages.Instance?.Victory();
        Debug.Log("Победа! Враг побеждён!");
        resultScreen?.ShowVictory();
    }

    private void OnDestroy() { if (Instance == this) Instance = null; }
}
