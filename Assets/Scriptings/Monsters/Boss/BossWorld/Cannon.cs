using UnityEngine;

/// <summary>
/// 加农炮，当2D激活会击碎boss的护盾
/// </summary>
public class Cannon : MonoBehaviour, GetUse
{
    private GameObject cannon2D; // 2D加农炮对象
    public GameObject cannonSwitch; // 加农炮开关

    private void Awake()
    {
        EventManage.Instance.AddDieEvent(Reset);
    }

    private void OnDestroy()
    {
        // 防止玩家死亡后，克隆到2D的加农炮被销毁但逻辑还在运行，导致报错
        EventManage.Instance.RemoveDieEvent(Reset);
    }
    private void Start()
    {
        
    }

    private void Update()
    {
        
    }

    public void Use()
    {
        // 加农炮开炮音效
        BossBattleAudio.PlayCannon();
        // 加农炮攻击特效：圆环向外扩散（新增）
        SpawnAttackRing();
        // 发射
        if (cannon2D != null)
        {
            Debug.Log("111111111111111111");
            Boss boss = FindFirstObjectByType<Boss>();
            if (boss != null)
            {
                boss.CleanProtect();
            }
            // 移除机关
            if (cannon2D != null)
            {
                Destroy(cannon2D);
                cannon2D = null;
            }
            cannonSwitch.SetActive(false);
            gameObject.SetActive(false);
        }
    }

    // 克隆到2D
    public void Clone()
    {
        if (cannon2D != null || BossWorld.Instance == null || BossWorld.Instance.boss2D == null)
        {
            return;
        }

        Vector3 position2D = transform.position;
        position2D.z = BossWorld.Instance.boss2D.transform.position.z;
        cannon2D = Instantiate(gameObject, position2D, transform.rotation);
        cannon2D.name = gameObject.name + "_2D";
        Vector3 scale2D = cannon2D.transform.localScale;
        scale2D.x = 0.1f;
        cannon2D.transform.localScale = scale2D;
    }

    private void Reset()
    {
        if (this == null || gameObject == null)
        {
            return;
        }

        if (cannon2D != null)
        {
            Destroy(cannon2D);
            cannon2D = null;
        }

        if (cannonSwitch != null)
        {
            cannonSwitch.SetActive(true);
        }

        gameObject.SetActive(true);
    }

    // ==================== 加农炮攻击特效（新增，独立方法） ====================

    private GameObject attackRing;   // 当前圆环实例

    /// <summary>
    /// 开炮时生成一个圆环，从加农炮位置向外扩散。
    /// 3D 用粒子冲击环，2D 用手绘序列帧圆环；到时自动销毁。
    /// </summary>
    private void SpawnAttackRing()
    {
        CannonVfxConfig config = CannonVfxConfig.Get();

        if (config == null)
        {
            return;
        }

        bool is3D = WorldSwitchManage.Instance != null && WorldSwitchManage.Instance.nowWorld;
        GameObject prefab = config.GetRing(is3D);

        if (prefab == null)
        {
            return;
        }

        // 先清掉上一次还没播完的
        if (attackRing != null)
        {
            Destroy(attackRing);
            attackRing = null;
        }

        Vector3 position = transform.position + Vector3.up * config.heightOffset;

        // 2D 世界里 z 固定在 2D 平面
        if (!is3D && BossWorld.Instance != null && BossWorld.Instance.boss2D != null)
        {
            position.z = BossWorld.Instance.boss2D.transform.position.z;
        }

        attackRing = Instantiate(prefab, position, Quaternion.identity);
        attackRing.name = prefab.name + "_Instance";
        attackRing.transform.localScale = Vector3.one * Mathf.Max(0.01f, config.scale);

        // 到时间自动销毁（3D 粒子自己也会在播完后销毁，这里只是兜底清理引用）
        Destroy(attackRing, Mathf.Max(0.1f, config.lifetime));
        attackRing = null;
    }
}
