// ShieldGuard.cs
// 正面盾巡卫（按设计规则）：
//   1) 盾牌始终朝向玩家（每帧水平转向 3D 玩家）
//   2) 维度切换时守卫停滞约 2 秒 —— 这就是绕到背后的窗口
//   3) 正面攻击 → 弹刀：把玩家往远处击退
//   4) 背后攻击 → 正常掉血，2 刀击碎
//   5) 2D 里它就是静止雕像，打不动

using UnityEngine;
using UnityEngine.Events;

public class ShieldGuard : MonoBehaviour, GetHit
{
    [Header("数值")]
    public int hitPoints = 2;
    [Tooltip("正面护盾的半角（度）；盾牌始终朝向玩家，所以只有绕到背后才打得到")]
    public float shieldHalfAngle = 75f;
    [Tooltip("维度切换后的停滞时长（秒），这是绕背的窗口")]
    public float freezeDuration = 2f;
    [Tooltip("正面弹刀时把玩家击退多远")]
    public float knockback = 2.5f;

    [Header("攻击")]
    [Tooltip("玩家靠近时的盾击伤害")]
    public int attackDamage = 1;
    [Tooltip("盾击判定距离")]
    public float attackRange = 2.2f;
    [Tooltip("两次盾击的最小间隔（秒）")]
    public float attackCooldown = 1.5f;

    [Header("引用")]
    [Tooltip("外观根（留空用自己）")]
    public Transform body;
    [Tooltip("3D 玩家（留空自动找）")]
    public Transform player3D;

    [Header("死亡")]
    [Tooltip("死亡后把整个 3D 实体隐藏（不只是外观子节点）")]
    public bool hideRootOnDeath = true;

    [Header("双世界联动")]
    [Tooltip("2D 世界里对应的实体：3D 这具被击碎时一并清除")]
    public GameObject twin2D;

    [Header("事件")]
    public UnityEvent onBlocked;
    public UnityEvent onKilled;

    public bool IsDead { get; private set; }
    public int Hits { get; private set; }
    public bool Frozen { get { return Time.time < freezeUntil; } }
    public float FrozenLeft { get { return Mathf.Max(0f, freezeUntil - Time.time); } }

    private float freezeUntil = -1f;
    private DimensionMode lastDim;
    private bool dimInit;
    private float punchTimer = -1f;
    private float nextAttackTime;
    private Vector3 bodyHomeScale;

    private void Awake()
    {
        if (onBlocked == null) onBlocked = new UnityEvent();
        if (onKilled == null) onKilled = new UnityEvent();
        if (body == null) body = transform;
        bodyHomeScale = body.localScale;
    }

    private void Update()
    {
        if (IsDead) return;

        // 1) 维度切换检测：切换瞬间停滞 2 秒（绕背窗口）
        DimensionMode cur = DimensionState.Current;
        if (!dimInit) { dimInit = true; lastDim = cur; }
        if (cur != lastDim)
        {
            lastDim = cur;
            freezeUntil = Time.time + freezeDuration;
            Debug.Log("[ShieldGuard] 维度切换，盾巡卫停滞 " + freezeDuration.ToString("F1") + " 秒（现在绕背！）");
        }

        // 2) 停滞期：不转向、不动
        if (Frozen) return;

        // 3) 2D 里就是雕像，不动
        if (DimensionState.Is2D) return;

        // 4) 盾牌始终朝向玩家
        if (player3D == null) FindPlayer();
        if (player3D != null)
        {
            Vector3 dir = player3D.position - transform.position;
            dir.y = 0f;
            if (dir.sqrMagnitude > 0.01f)
            {
                transform.rotation = Quaternion.LookRotation(dir.normalized, Vector3.up);
            }
        }

        // 5) 盾击：玩家进入攻击范围 → 扣血 + 击退
        TryShieldBash();

        // 6) 受击缩放反馈
        if (punchTimer >= 0f && body != null)
        {
            punchTimer += Time.deltaTime;
            float t = Mathf.Clamp01(punchTimer / 0.12f);
            body.localScale = bodyHomeScale * (1f + 0.15f * Mathf.Sin(t * Mathf.PI));
            if (t >= 1f) { body.localScale = bodyHomeScale; punchTimer = -1f; }
        }
    }

    /// <summary>盾击：玩家进入攻击范围时造成伤害并击退。</summary>
    private void TryShieldBash()
    {
        if (player3D == null || Time.time < nextAttackTime)
        {
            return;
        }

        if (Vector3.Distance(transform.position, player3D.position) > attackRange)
        {
            return;
        }

        PlayerHealth health = player3D.GetComponent<PlayerHealth>();
        if (health == null)
        {
            return;
        }

        health.TakeDamage(attackDamage);
        nextAttackTime = Time.time + attackCooldown;

        Vector3 away = player3D.position - transform.position;
        away.y = 0f;
        if (away.sqrMagnitude < 0.01f) away = transform.forward;
        away = away.normalized;

        CharacterController cc = player3D.GetComponent<CharacterController>();
        if (cc != null) cc.Move(away * knockback);
        else player3D.position += away * knockback;

        Debug.Log("[ShieldGuard] 盾击！玩家 -" + attackDamage + " 血，击退 " + knockback + " m");
    }

    public void TakeDamage(int damage)
    {
        if (IsDead) return;

        // 2D 里是雕像，打不动
        if (DimensionState.Is2D)
        {
            Debug.Log("[ShieldGuard] 2D 里它是静止雕像，砍不动");
            return;
        }

        Transform who = player3D != null ? player3D : FindPlayer();
        if (who != null)
        {
            Vector3 dir = who.position - transform.position;
            dir.y = 0f;
            float angle = Vector3.Angle(transform.forward, dir);

            if (angle <= shieldHalfAngle)
            {
                // 正面弹刀：击退玩家
                Vector3 away = dir.normalized;
                if (away.sqrMagnitude < 0.01f) away = transform.forward;

                CharacterController cc = who.GetComponent<CharacterController>();
                if (cc != null) cc.Move(away * knockback);
                else who.position += away * knockback;

                punchTimer = 0f;
                Debug.Log("[ShieldGuard] 正面弹刀！玩家被击退 " + knockback + " m（角度 " + angle.ToString("F0") + "°）");
                if (onBlocked != null) onBlocked.Invoke();
                return;
            }
        }

        Hits += Mathf.Max(1, damage);
        Debug.Log("[ShieldGuard] 背后命中 " + Hits + "/" + hitPoints);
        punchTimer = 0f;

        if (Hits >= hitPoints) Die();
    }

    public void Die()
    {
        if (IsDead) return;
        IsDead = true;

        foreach (Collider c in GetComponentsInChildren<Collider>(true)) c.enabled = false;
        if (body != null) body.gameObject.SetActive(false);

        // 登记死亡位置：即使 2D 世界当时没加载，切过去时 2D 实体也会自检自毁
        MonsterDeathRegistry.Mark(transform.position);

        // 双世界联动：3D 实体被击碎 → 2D 世界里对应的实体也一起清除
        // twin2D 没在 Inspector 接上时（运行时生成的怪），按"最近的 2D 同名/同类实体"兜底
        GameObject target2D = twin2D;

        if (target2D == null) target2D = FindTwin2DInScene();

        if (target2D != null)
        {
            Debug.Log("[ShieldGuard] 清除 2D 对应实体: " + target2D.name);
            // 立刻移除（死亡瞬间就该消失；编辑器暂停时 Destroy 的延迟销毁不会执行）
            DestroyImmediate(target2D);
            twin2D = null;
        }

        Debug.Log("[ShieldGuard] 盾巡卫被击碎");
        if (onKilled != null) onKilled.Invoke();

        // 3D 实体彻底消失：整个根物体隐藏（body 只是外观子节点，可能还有别的子物体残留）
        if (hideRootOnDeath) gameObject.SetActive(false);
    }

    /// <summary>在 2D 世界里找与本体平面位置最近的对应实体（同名优先）</summary>
    private GameObject FindTwin2DInScene()
    {
        GameObject best = null;
        float bestScore = float.MaxValue;

        foreach (GameObject go in Object.FindObjectsByType<GameObject>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (go == null) continue;
            if (go.transform.position.z < 100f) continue;                 // 只看 2D 世界
            if (go.name == gameObject.name) continue;                     // 跳过自己（不可能，保险）

            string n = go.name.ToLowerInvariant();
            bool nameHit = n.Contains("monster") || n.Contains("sentinel") || n.Contains("guard");
            if (!nameHit) continue;
            if (go.transform.parent != null && go.transform.parent.name.ToLowerInvariant().Contains("monster")) continue; // 只取根

            float dx = Mathf.Abs(go.transform.position.x - transform.position.x);
            float dy = Mathf.Abs(go.transform.position.y - transform.position.y);
            float score = dx + dy * 0.3f;

            if (dx > 6f) continue;                                        // 太远的不要

            if (score < bestScore) { bestScore = score; best = go; }
        }

        return best;
    }

    private Transform FindPlayer()    {
        PlayerController3D[] all = Object.FindObjectsByType<PlayerController3D>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        if (all.Length > 0) { player3D = all[0].transform; return player3D; }
        return null;
    }

}
