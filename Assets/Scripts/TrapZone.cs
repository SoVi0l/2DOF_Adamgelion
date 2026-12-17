
using UnityEngine;

public class TrapZone : MonoBehaviour
{
    [Header("Номер ловушки")]
    public int trapNumber = 1;

    [Header("Управление")]
    public PlayerInput playerInput;

    [Header("Урон")]
    public float damage = 20f;

    [Header("Визуальный эффект")]
    public GameObject explosionEffect;
    public GameObject bombGroup;
    public BoxCollider playerSafetyZone;
    [Header("Explosion audio")]
    [SerializeField] private AudioSource explosionAudio;
    [SerializeField] private AudioClip[] explosionSounds;

    public bool IsPlayerInSafetyZone
    {
        get
        {
            if (playerInput == null || playerSafetyZone == null)
                return true;

            var controller = playerInput.GetComponent<CharacterController>();
            if (controller != null && controller.enabled)
                return playerSafetyZone.bounds.Intersects(controller.bounds);

            return playerSafetyZone.bounds.Contains(playerInput.transform.position);
        }
    }

    private EnemyHealth currentEnemy;
    private EnemyController currentEnemyController;

    private bool isUsed;
    private GameObject activeExplosion;
    private readonly System.Collections.Generic.HashSet<Collider> enemyColliders = new();

    void ClearExplosion()
    {
        if (activeExplosion != null)
            Destroy(activeExplosion);
        activeExplosion = null;
    }

    void OnDisable()
    {
        ClearExplosion();
        enemyColliders.Clear();
    }

    void Update()
    {
        if (isUsed || playerInput == null || !playerInput.enabled)
            return;

        if (!playerInput.DetonatePressed)
            return;

        // Враг должен находиться внутри зоны
        // и быть остановленным ловушкой.
        if (currentEnemy == null ||
            currentEnemyController == null)
            return;

        if (currentEnemy.IsDead ||
            !currentEnemyController.IsFrozen)
            return;

        Detonate();
    }

    void OnTriggerEnter(Collider other)
    {
        EnemyHealth enemy = other.GetComponentInParent<EnemyHealth>();

        if (enemy == null || enemy.IsDead)
            return;

        bool firstEntry = currentEnemy != enemy || enemyColliders.Count == 0;

        if (enemy == currentEnemy)
            enemyColliders.Add(other);

        if (isUsed)
            return;

        enemyColliders.Add(other);
        currentEnemy = enemy;
        currentEnemyController =
            enemy.GetComponent<EnemyController>();

        if (currentEnemyController == null)
        {
            currentEnemy = null;
            return;
        }

        currentEnemyController.FreezeInTrap();
        if (firstEntry) CockpitMessages.Instance?.EnemyInTrap();

        Debug.Log("Ловушка " + trapNumber +
                  ": враг в зоне поражения!");
    }

    void OnTriggerExit(Collider other)
    {
        EnemyHealth enemy = other.GetComponentInParent<EnemyHealth>();

        if (enemy != null && enemy == currentEnemy)
        {
            enemyColliders.Remove(other);
            if (enemyColliders.Count > 0)
                return;

            ClearExplosion();
            currentEnemy = null;
            currentEnemyController = null;

            Debug.Log("Враг покинул ловушку " + trapNumber);
        }
    }

    void Detonate()
    {
        if (isUsed || IsPlayerInSafetyZone || playerInput.GetComponent<PlayerHealth>()?.IsDead == true)
            return;

        isUsed = true;
        if (explosionAudio != null && explosionSounds != null && explosionSounds.Length > 0)
        {
            explosionAudio.clip = explosionSounds[Random.Range(0, explosionSounds.Length)];
            explosionAudio.Play();
        }
        playerInput.GetComponent<PlatformMotion>()?.Explosion();

        if (bombGroup != null)
            bombGroup.SetActive(false);

        Debug.Log("ВЗРЫВ! Ловушка " + trapNumber);

        playerInput.GetComponent<PlayerHealth>()?.RestoreFullHealth();
        currentEnemy.TakeDamage(damage);

        if (explosionEffect != null)
        {
            activeExplosion = Instantiate(
                explosionEffect,
                transform.position,
                Quaternion.identity
            );

            if (currentEnemy.IsDead)
                Destroy(activeExplosion, 5f);
        }

        // Здесь позже добавим:
        // звук взрыва;
        // вибрацию всех тактильных устройств;
        // импульс платформы 2DOF.

        if (GameManager.Instance != null)
            GameManager.Instance.RegisterTrapExplosion(trapNumber);
    }
}
