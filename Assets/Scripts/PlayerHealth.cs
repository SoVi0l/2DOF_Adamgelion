using UnityEngine;

public sealed class PlayerHealth : MonoBehaviour
{
    public const int MaximumHealth = 100;
    [SerializeField] private CockpitGameStart startup;
    [SerializeField] private GameResultScreen resultScreen;
    [SerializeField] private UnityEngine.UI.Text durabilityText;
    public int CurrentHealth { get; private set; } = MaximumHealth;
    public bool IsDead => CurrentHealth == 0;

    private void Awake()
    {
        CurrentHealth = MaximumHealth;
        RefreshDisplay();
    }

    public void TakeDamage(int damage)
    {
        if (damage <= 0 || IsDead || (startup != null && !startup.IsReadyToPlay) ||
            (resultScreen != null && resultScreen.HasEnded) || Time.timeScale <= 0f) return;
        CurrentHealth = Mathf.Max(0, CurrentHealth - damage);
        RefreshDisplay();
        if (IsDead) resultScreen?.ShowDefeat();
    }

    public static int CollisionDamage(float speedFraction)
    {
        if (speedFraction <= .25f) return 0;
        if (speedFraction <= .5f) return 5;
        if (speedFraction <= .75f) return 10;
        return 15;
    }

    public void TakeCollisionDamage(float speedFraction) => TakeDamage(CollisionDamage(speedFraction));

    public void RestoreFullHealth()
    {
        if (IsDead || (resultScreen != null && resultScreen.HasEnded)) return;
        CurrentHealth = MaximumHealth;
        RefreshDisplay();
    }

    private void RefreshDisplay()
    {
        if (durabilityText != null) durabilityText.text = "прочность: " + CurrentHealth;
    }
}
