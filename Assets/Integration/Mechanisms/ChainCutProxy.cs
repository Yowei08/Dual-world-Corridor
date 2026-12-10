// ChainCutProxy.cs
// 链条的"可砍点"：挂一个子物体在玩家胸口高度，把 TakeDamage 转发给真正的 ChainWeightMechanism。
//
// 为什么需要它：Yowei 的 PlayerAttack 用 hit.transform.position 算攻击扇区角度。
// 链条本体很长（中心 y≈14.3），玩家站在 12.9 时方向明显偏上，容易超出 110° 被判不合格。
// 这个代理放在玩家高度附近，角度就正常了。

using UnityEngine;

public class ChainCutProxy : MonoBehaviour, GetHit
{
    public ChainWeightMechanism target;

    public void TakeDamage(int damage)
    {
        if (target != null) target.TakeDamage(damage);
    }

    public void Die() { }
}
