// ShieldGuard.cs
// 正面盾巡卫（对应策划案 5.2 第二段）：正面攻击被弹开，背后两刀击碎。
// 不做 AI：站桩、不移动、不反击。
//
// 判定方式：用玩家（3D）相对守卫的方位角。
//   玩家落在守卫正前方 ±shieldHalfAngle 内 → 弹刀（不掉血）
//   否则 → 正常掉血，2 刀击碎
// 2D 里它是"变静止雕像"的表现，任何攻击都不生效。

using UnityEngine;
using UnityEngine.Events;

public class ShieldGuard : MonoBehaviour, GetHit
{
    [Header("数值")]
    public int hitPoints = 2;
    [Tooltip("正面护盾的半角（度）；玩家在这个扇区内攻击会被弹开。绕过方式是切 2D 走到背后再切回来")]
    public float shieldHalfAngle = 60f;

    [Header("引用")]
    [Tooltip("外观根（留空用自己）")]
    public Transform body;
    [Tooltip("3D 玩家（留空自动找）")]
    public Transform player3D;

    [Header("事件")]
    public UnityEvent onBlocked;
    public UnityEvent onKilled;

    public bool IsDead { get; private set; }
    public int Hits { get; private set; }

    private float punchTimer = -1f;
    private Vector3 bodyHomeScale;

    private void Awake()
    {
        if (onBlocked == null) onBlocked = new UnityEvent();
        if (onKilled == null) onKilled = new UnityEvent();
        if (body == null) body = transform;
        bodyHomeScale = body.localScale;
    }

    public void TakeDamage(int damage)
    {
        if (IsDead) return;

        // 2D 里是雕像，打不动
        if (DimensionState.Is2D)
        {
            Debug.Log("[ShieldGuard] 2D 里它是静止雕像，砍不动（切回 3D 绕到背后）");
            return;
        }

        // 策划案：正面弹刀；绕过方式是"切 2D 变雕像 → 在 2D 走到背后 → 切回 3D"
        Transform who = player3D != null ? player3D : FindPlayer();
        if (who != null)
        {
            Vector3 dir = who.position - transform.position;
            dir.y = 0f;
            float angle = Vector3.Angle(transform.forward, dir);
            if (angle <= shieldHalfAngle)
            {
                Debug.Log("[ShieldGuard] 正面被盾弹开（角度 " + angle.ToString("F0")
                    + "°）→ 按 Q 切 2D（它变雕像），绕到背后再切回 3D");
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

        Debug.Log("[ShieldGuard] 盾巡卫被击碎");
        if (onKilled != null) onKilled.Invoke();
    }

    private Transform FindPlayer()
    {
        PlayerController3D[] all = Object.FindObjectsByType<PlayerController3D>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        if (all.Length > 0) { player3D = all[0].transform; return player3D; }
        return null;
    }

    private void Update()
    {
        if (punchTimer < 0f || body == null) return;

        punchTimer += Time.deltaTime;
        float t = Mathf.Clamp01(punchTimer / 0.12f);
        body.localScale = bodyHomeScale * (1f + 0.15f * Mathf.Sin(t * Mathf.PI));
        if (t >= 1f) { body.localScale = bodyHomeScale; punchTimer = -1f; }
    }
}
