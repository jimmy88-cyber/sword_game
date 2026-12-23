using UnityEngine;

public class Actor : MonoBehaviour
{
    int currentHealth;
    public int maxHealth;
    [Tooltip("จำนวน Kill ที่ได้เมื่อฆ่าศัตรูตัวนี้")]
    public int killScore = 1;

    bool isDead;

    public bool IsDead => isDead;
    public int CurrentHealth => currentHealth;

    // Fired for every death (enemy kills, player kills). Used by the game flow
    // manager for gold, victory tracking and the kill feed.
    public static event System.Action<Actor, bool> OnActorDied;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetDeathEvent()
    {
        OnActorDied = null;
    }

    void Awake()
    {
        currentHealth = maxHealth;
    }

    public void TakeDamage(int amount, Vector3 hitPoint, Vector3 hitDirection, bool headshot = false)
    {
        if (isDead) return;

        EnemyChase chase = GetComponent<EnemyChase>();
        if (chase != null && chase.isActiveAndEnabled)
        {
            if (chase.TryInterceptIncomingDamage(ref amount, hitPoint, hitDirection, headshot))
                return;
        }

        currentHealth -= amount;

        if (currentHealth <= 0)
        {
            Death(hitPoint, hitDirection, headshot);
            return;
        }

        if (chase != null)
            chase.OnHit();
    }

    public void TakeDamage(int amount)
    {
        TakeDamage(amount, transform.position + Vector3.up, transform.forward);
    }

    void Death(Vector3 hitPoint, Vector3 hitDirection, bool headshot)
    {
        isDead = true;

        ScoreManager.AddKillScore(killScore > 0 ? killScore : 1);

        if (OnActorDied != null) OnActorDied(this, headshot);

        EnemyChase chase = GetComponent<EnemyChase>();
        if (chase != null)
            chase.enabled = false;

        WeaponDrop drop = GetComponent<WeaponDrop>();
        if (drop != null && drop.enabled)
            drop.Drop(hitPoint, hitDirection);

        Ragdoll ragdoll = GetComponent<Ragdoll>();

        if (ragdoll != null)
        {
            ragdoll.Activate(hitPoint, hitDirection);
            enabled = false;
        }
        else
        {
            Destroy(gameObject);
        }
    }
}
