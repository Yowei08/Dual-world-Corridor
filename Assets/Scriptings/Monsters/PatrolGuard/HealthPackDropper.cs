// HealthPackDropper.cs —— 任意小怪阵亡后掉一个红色血包。
//
// 覆盖范围：
//   · 普通小怪（Sentinel_A / Sentinel_B，带 StaticGuard）
//   · 盾巡卫（Shield_Sentinel_Staging，带 ShieldGuard）—— 它原本还有一个钥匙掉落，血包是额外那一个
//
// 为什么自动挂载：'所有小怪'要一直成立，靠手动给每个怪拖组件迟早漏。
// 开局扫描场景里所有带 StaticGuard / ShieldGuard 的怪，没有本组件就补上；
// 以后新加怪只要带这两个之一，血包掉落自动就位。
//
// 死亡时机：StaticGuard / ShieldGuard 的 onKilled（它们自己的血量脚本判定阵亡后 Invoke）。

using UnityEngine;
using UnityEngine.SceneManagement;

public class HealthPackDropper : MonoBehaviour
{
    [Tooltip("阵亡后掉几个血包")]
    public int packs = 1;

    [Tooltip("掉落位置相对怪物的随机水平偏移（米），避免和钥匙掉在同一格")]
    public float scatterRadius = 0.45f;

    private StaticGuard staticGuard;
    private ShieldGuard shieldGuard;
    private bool dropped;

    /// <summary>
    /// ★ 每个 Play 会话注册一次场景加载钩子 ★
    /// 只用 [RuntimeInitializeOnLoadMethod(AfterSceneLoad)] 是不够的：它整个会话只跑一次，
    /// 而本作有"暂停菜单 → Startup → 再进地图"的重启流程。重载场景后怪是新实例、
    /// 身上没有掉落器，于是那一整局都不掉血包（实测：重载后 3 只怪 0 个掉落器）。
    /// 这里挂 SceneManager.sceneLoaded，每次场景加载都补挂一遍。
    /// </summary>
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void RegisterSceneHook()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        AttachToAllMonsters();
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void AttachAfterFirstScene()
    {
        AttachToAllMonsters();
    }

    /// <summary>给场景里所有小怪/盾怪补挂掉落器（幂等：已有就跳过）。</summary>
    private static void AttachToAllMonsters()
    {
        int added = 0;

        foreach (StaticGuard g in Object.FindObjectsByType<StaticGuard>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (g == null) continue;
            if (g.GetComponent<HealthPackDropper>() != null) continue;
            g.gameObject.AddComponent<HealthPackDropper>();
            added++;
        }

        foreach (ShieldGuard g in Object.FindObjectsByType<ShieldGuard>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (g == null) continue;
            if (g.GetComponent<HealthPackDropper>() != null) continue;
            g.gameObject.AddComponent<HealthPackDropper>();
            added++;
        }

        if (added > 0) Debug.Log("[HealthPack] 自动给 " + added + " 只小怪挂了血包掉落器");
    }

    private void Start()
    {
        staticGuard = GetComponent<StaticGuard>();
        shieldGuard = GetComponent<ShieldGuard>();

        if (staticGuard != null && staticGuard.onKilled != null) staticGuard.onKilled.AddListener(DropOnce);
        if (shieldGuard != null && shieldGuard.onKilled != null) shieldGuard.onKilled.AddListener(DropOnce);

        if (staticGuard == null && shieldGuard == null)
        {
            Debug.LogWarning("[HealthPack] " + name + " 上既没有 StaticGuard 也没有 ShieldGuard，永远不会掉血包");
        }
    }

    private void OnDestroy()
    {
        if (staticGuard != null && staticGuard.onKilled != null) staticGuard.onKilled.RemoveListener(DropOnce);
        if (shieldGuard != null && shieldGuard.onKilled != null) shieldGuard.onKilled.RemoveListener(DropOnce);
    }

    private void DropOnce()
    {
        if (dropped) return;
        dropped = true;

        int n = Mathf.Max(1, packs);
        for (int i = 0; i < n; i++)
        {
            // 只在水平面散开，别把血包甩到平台外面
            Vector3 offset = Vector3.zero;
            if (scatterRadius > 0f)
            {
                Vector2 circle = Random.insideUnitCircle * scatterRadius;
                offset = new Vector3(circle.x, 0f, circle.y);
            }

            GuardDropFactory.SpawnHealthPack(transform.position + offset, name);
        }

        Debug.Log("[HealthPack] " + name + " 阵亡 → 掉落 " + n + " 个血包");
    }
}
