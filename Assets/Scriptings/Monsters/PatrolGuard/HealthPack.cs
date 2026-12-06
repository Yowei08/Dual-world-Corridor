// HealthPack.cs —— 红色血包：拾取回复 1 点血（不超过生命上限）。
//
// 生成：GuardDropFactory.SpawnHealthPack()，同物体上挂了
//   · PickupItem → 按 E 拾取（PlayerPickup 走的入口）+ 走近出 E 提示（CanBeUse）
//   · HealthPack → 本组件，接住 PickupItem.onPicked 做回血
//
// 为什么不在 PickupItem 里写回血：PickupItem 是所有拾取物共用的，回血只是血包的效果。
// 用 onPicked 回调挂效果，别的拾取物不受影响。

using UnityEngine;

[RequireComponent(typeof(PickupItem))]
public class HealthPack : MonoBehaviour
{
    [Tooltip("拾取回复多少血（上限由 PlayerHealth.MaxHealth 管）")]
    public int healAmount = 1;

    private PickupItem item;

    private void Awake()
    {
        item = GetComponent<PickupItem>();
        if (item != null) item.onPicked += OnPicked;
    }

    private void OnDestroy()
    {
        if (item != null) item.onPicked -= OnPicked;
    }

    private void OnPicked(GameObject picker)
    {
        int healed = PlayerHealth.Heal(healAmount);

        // 满血时 healed = 0：包照样被吃掉（和大多数游戏一致），但日志说清楚，
        // 免得以后有人查"为什么捡了没回血"。
        Debug.Log("[HealthPack] " + (picker != null ? picker.name : "?") + " 拾取血包 +" + healed
                  + "（当前 " + PlayerHealth.CurrentHealth + "/" + PlayerHealth.MaxHealth + "）");
    }
}
