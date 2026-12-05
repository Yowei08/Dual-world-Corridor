using UnityEngine;
public class PickupItem : MonoBehaviour
{
    [Header("Item")]
    [SerializeField] private string itemName = "Health Potion";

    /// 被player拾取的时候触发下面的
    public void Pickup(GameObject picker)
    {
        BossSounds.PlayFragment();
        Debug.Log($"[Pickup] {picker.name} picked up {itemName}.");

        // 先广播拾取（机关门等靠它触发），再销毁
        GuardDropLink link = GetComponent<GuardDropLink>();
        if (link != null) link.NotifyCollected();

        Destroy(gameObject);
    }
}
