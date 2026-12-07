// FragmentDoubleJump.cs
// 碎片一【共鸣之眼】：拾取后解锁二段跳。
//
// 拾取本身走同学写的 PickupItem / PlayerPickup（按 E、半径 2 m）。
// PickupItem.Pickup() 里直接 Destroy(gameObject)，没有回调，所以这里的做法是：
//   把 PickupItem 挂在一个子物体 PickupTag 上，
//   本组件每帧检测 pickupTag 是否已被销毁 —— 销毁即视为拾取成功，然后解锁二段跳。
//
// 二段跳开关在 PlayerBlackboard.doubleJump，但两个 PlayerController 都把它设为 private，
// 因此这里用反射取到实例并置位（不改他们的脚本）。

using System.Reflection;
using UnityEngine;
using UnityEngine.Events;

public class FragmentDoubleJump : MonoBehaviour
{
    [Header("拾取")]
    [Tooltip("挂 PickupItem 的物体；它被 Destroy 就代表拾取成功")]
    public PickupItem pickupTag;

    [Tooltip("策划案里的名字，用于日志/HUD")]
    public string displayName = "共鸣之眼";

    [Header("目标玩家")]
    public Transform player3D;
    public Transform player2D;

    [Header("表现")]
    [Tooltip("拾取后隐藏碎片外观")]
    public bool hideOnPickup = true;

    [Tooltip("勾上则解锁【过去残影】（碎片二），否则解锁二段跳（碎片一）")]
    public bool unlockEcho = false;

    [Header("事件")]
    public UnityEvent onPickedUp;

    public bool IsPickedUp { get; private set; }
    public bool DoubleJumpUnlocked { get; private set; }

    private static readonly FieldInfo Bb3DField =
        typeof(PlayerController3D).GetField("playerBlackboard", BindingFlags.Instance | BindingFlags.NonPublic);
    private static readonly FieldInfo Bb2DField =
        typeof(PlayerController2D).GetField("playerBlackboard", BindingFlags.Instance | BindingFlags.NonPublic);

    private void Awake()
    {
        if (onPickedUp == null) onPickedUp = new UnityEvent();
    }

    private void Update()
    {
        if (IsPickedUp) return;
        if (pickupTag != null) return;      // 还没被拾取

        IsPickedUp = true;
        if (hideOnPickup)
        {
            foreach (Renderer r in GetComponentsInChildren<Renderer>(true)) r.enabled = false;
            foreach (Collider c in GetComponentsInChildren<Collider>(true)) c.enabled = false;
            foreach (Collider2D c in GetComponentsInChildren<Collider2D>(true)) c.enabled = false;
        }
        UnlockDoubleJump();

        // 能力解锁弹窗（碎片一 = 二段跳；碎片二 = 过去残影）
        string toast = unlockEcho
            ? "已激活过去残影（鼠标右键释放）"
            : "已激活二段跳";
        PickupToast.Show(toast);

        Debug.Log("[Fragment] 拾取【" + displayName + "】：" + toast);
        if (onPickedUp != null) onPickedUp.Invoke();
    }

    /// <summary>也可以被别的逻辑直接调用（调试/剧情）。</summary>
    public void UnlockDoubleJump()
    {
        if (unlockEcho)
        {
            AbilityState.Echo = true;
            DoubleJumpUnlocked = true;
            Debug.Log("[Fragment] 已解锁【过去残影】：2D 下按右键留影");
            return;
        }

        bool ok3D = SetDoubleJump(FindController<PlayerController3D>(), Bb3DField);
        bool ok2D = SetDoubleJump(FindController<PlayerController2D>(), Bb2DField);

        DoubleJumpUnlocked = ok3D || ok2D;
        if (DoubleJumpUnlocked) AbilityState.DoubleJump = true;

        if (!DoubleJumpUnlocked)
        {
            Debug.LogWarning("[Fragment] 二段跳解锁失败：找不到 PlayerController 或 playerBlackboard 字段");
        }
    }

    private static T FindController<T>() where T : Component
    {
        T[] all = Object.FindObjectsByType<T>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        return all.Length > 0 ? all[0] : null;
    }

    private static bool SetDoubleJump(Component controller, FieldInfo blackboardField)
    {
        if (controller == null || blackboardField == null) return false;

        object bb = blackboardField.GetValue(controller);
        if (bb == null) return false;

        FieldInfo dj = bb.GetType().GetField("doubleJump", BindingFlags.Instance | BindingFlags.Public);
        if (dj == null) return false;

        dj.SetValue(bb, true);
        return true;
    }
}
