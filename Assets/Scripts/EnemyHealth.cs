
using UnityEngine;

public class EnemyHealth : MonoBehaviour
{
    [Header("Здоровье врага")]
    public float maxHealth = 100f;

    public float CurrentHealth { get; private set; }

    public bool IsDead { get; private set; }

    void Awake()
    {
        CurrentHealth = maxHealth;
    }

    public void TakeDamage(float damage)
    {
        if (IsDead)
            return;

        CurrentHealth = Mathf.Max(0f, CurrentHealth - damage);

        Debug.Log("Враг получил урон: " + damage +
                  ". Осталось HP: " + CurrentHealth);

        if (CurrentHealth <= 0f)
        {
            Die();
        }
    }

    void Die()
    {
        IsDead = true;

        Debug.Log("ВРАГ УНИЧТОЖЕН!");

        if (GameManager.Instance != null)
            GameManager.Instance.Win();

        var animation = GetComponent<EnemyAnimation>();
        if (animation != null)
            animation.PlayDeath();
        else
            gameObject.SetActive(false);
    }
}
