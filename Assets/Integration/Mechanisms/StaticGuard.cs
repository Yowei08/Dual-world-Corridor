// StaticGuard.cs
// 静态巡卫：只做"能被砍死"，不做任何 AI。
// 实现 Yowei 他们的 GetHit 接口，所以玩家左键（PlayerAttack → TakeDamage）就能打掉。
//
// 白模里 Sentinel_A / Sentinel_B 是空物体，没有碰撞体也没有脚本，
// 所以这里同时负责：给一个 trigger 碰撞体（只用于攻击命中，不挡路）+ 受击反馈 + 死亡表现。

using UnityEngine;
using UnityEngine.Events;

public class StaticGuard : MonoBehaviour, GetHit
{
    [Header("数值")]
    [Tooltip("需要打几下（策划案：普通静滞巡卫 2 刀）")]
    public int hitPoints = 2;

    [Header("引用")]
    [Tooltip("外观根（留空则用自己）")]
    public Transform body;

    [Header("表现")]
    public float hitPunchScale = 1.15f;
    public float punchDuration = 0.12f;
    public bool hideOnDeath = true;

    [Header("事件")]
    public UnityEvent onHit;
    public UnityEvent onKilled;

    public bool IsDead { get; private set; }
    public int Hits { get; private set; }

    private float punchTimer = -1f;
    private Vector3 bodyHomeScale;

    private void Awake()
    {
        if (onHit == null) onHit = new UnityEvent();
        if (onKilled == null) onKilled = new UnityEvent();
        if (body == null) body = transform;
        bodyHomeScale = body.localScale;
    }

    /// <summary>Yowei 的 PlayerAttack 命中后调用。</summary>
    public void TakeDamage(int damage)
    {
        if (IsDead) return;

        Hits += Mathf.Max(1, damage);
        Debug.Log("[StaticGuard] " + name + " 受击 " + Hits + "/" + hitPoints);

        punchTimer = 0f;
        if (onHit != null) onHit.Invoke();

        if (Hits >= hitPoints) Die();
    }

    /// <summary>GetHit 接口要求的死亡处理。</summary>
    public void Die()
    {
        if (IsDead) return;
        IsDead = true;

        foreach (Collider c in GetComponentsInChildren<Collider>(true)) c.enabled = false;
        foreach (Collider2D c in GetComponentsInChildren<Collider2D>(true)) c.enabled = false;

        if (hideOnDeath && body != null) body.gameObject.SetActive(false);

        Debug.Log("[StaticGuard] " + name + " 被击倒");
        if (onKilled != null) onKilled.Invoke();
    }

    private void Update()
    {
        if (punchTimer < 0f || body == null) return;

        punchTimer += Time.deltaTime;
        float t = punchDuration > 0f ? Mathf.Clamp01(punchTimer / punchDuration) : 1f;
        float k = 1f + (hitPunchScale - 1f) * Mathf.Sin(t * Mathf.PI);
        body.localScale = bodyHomeScale * k;

        if (t >= 1f)
        {
            body.localScale = bodyHomeScale;
            punchTimer = -1f;
        }
    }
}
