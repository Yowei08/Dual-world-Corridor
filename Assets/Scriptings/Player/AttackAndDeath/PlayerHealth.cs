using UnityEngine;

public class PlayerHealth : MonoBehaviour, GetHit
{
    public const int MaxHealth = 3;
    private static int health = MaxHealth;
    private float limit = -5f ;
    public bool is3D;
    public GameObject player;

    /// <summary>当前血量（static，2D/3D 玩家共享同一管血），供血条 UI 读取</summary>
    public static int CurrentHealth
    {
        get { return health; }
    }

    [Header("受击保护")]
    [Tooltip("受击后的无敌时间（秒），防止被多只怪连续命中瞬间打死")]
    public float invincibleDuration = 0.8f;

    // 和 health 一样是 static：2D/3D 玩家共享同一管血，无敌时间也必须共享，否则切世界会绕过无敌
    private static float invincibleUntil = -1f;

    private void Start()
    {
        
    }

    private void Update()
    {
        Falling();
    }

    public void Falling()
    {
        if (player == null)
        {
            return;
        }

        if (player.transform.position.y <= limit)
        {
            SetPosition(false);
        }
    }

    public void TakeDamage(int damage)
    {
        PlayerSounds.PlayHurt();
        // 无敌期间不受伤害：防止被多只怪/连续攻击瞬间打死
        if (Time.time < invincibleUntil)
        {
            return;
        }

        health -= damage;
        invincibleUntil = Time.time + invincibleDuration;

        if (health <= 0)
        {
            Die();
        }
    }

    /// <summary>
    /// 回血（血包用）。不会超过 <see cref="MaxHealth"/>，返回实际回复量（满血时是 0）。
    /// 只碰血量，不动无敌计时和死亡流程。
    /// </summary>
    public static int Heal(int amount)
    {
        if (amount <= 0) return 0;

        int before = health;
        health = Mathf.Min(MaxHealth, health + amount);
        return health - before;
    }

    private void SetPosition(bool isStart)
    {
        Vector3 pos = PlayerSavePointManage.Instance.Get(isStart).position;
        player.SetActive(false);
        bool haveSet = false;
        // 表示2D
        if (is3D == false)
        {
            player.transform.position = new Vector3(pos.x, pos.y, player.transform.position.z);
            haveSet = true;
        }
        // 表示3D
        if (is3D == true)
        {
            player.transform.position = pos;
            haveSet = true;
        }
        // 暂时关闭玩家逻辑，进行传送，防止位移异常
        if (haveSet)
        {
            player.SetActive(true);
        }
    }

    public void Die()
    {
        EventManage.Instance.UseDieEvent();
        SetPosition(false);
        health = MaxHealth;
        invincibleUntil = -1f;
    }
}
