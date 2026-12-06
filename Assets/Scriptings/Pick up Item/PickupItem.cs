using UnityEngine;
public class PickupItem : CanBeUseBehaviour
{
    [Header("Item")]
    [SerializeField] private string itemName = "Health Potion";

    /// <summary>
    /// 拾取回调（代码内注册，不序列化）：在销毁前调用。
    /// 回血、计数这类"拾取效果"挂这里，别改 Pickup 的实现。
    /// </summary>
    public event System.Action<GameObject> onPicked;

    /// 被player拾取的时候触发下面的
    public void Pickup(GameObject picker)
    {
        BossSounds.PlayFragment();
        Debug.Log($"[Pickup] {picker.name} picked up {itemName}.");

        // 先跑拾取效果（回血等），再广播机关、最后销毁
        if (onPicked != null) onPicked(picker);

        // 先广播拾取（机关门等靠它触发），再销毁
        GuardDropLink link = GetComponent<GuardDropLink>();
        if (link != null) link.NotifyCollected();

        Destroy(gameObject);
    }

    // ---------------- 交互提示（CanBeUse）----------------
    // 拾取判定写在 PlayerPickup 里（半径 2 m），提示范围必须跟它对齐，
    // 否则会出现"提示了但按 E 没反应"。

    public override bool CanUse { get { return true; } }

    public override float UseRange { get { return 2f; } }
}
