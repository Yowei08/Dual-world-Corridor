// Monster2DLinkXY.cs —— 让 2D 怪跟随 3D 怪的 X/Y（保持自己的 Z）
// 用途：玩家切到 2D 绕到怪背后 → 切回 3D 时，3D 怪与 2D 怪的平面位置一致，
//       玩家仍在它背后，可以打背刺。
//
// 挂在 2D 怪身上，source 指向 3D 怪。

using UnityEngine;

[DefaultExecutionOrder(50)]
public class Monster2DLinkXY : MonoBehaviour
{
    [Header("绑定")]
    [Tooltip("3D 世界里的本体")]
    public Transform source3D;

    [Header("复制规则")]
    [Tooltip("复制 X")]
    public bool copyX = true;
    [Tooltip("复制 Y（高度）")]
    public bool copyY = true;
    [Tooltip("是否保留自己的 Z（2D 世界通常固定在 200）")]
    public bool keepOwnZ = true;

    [Header("启动")]
    [Tooltip("Awake 时立刻对齐一次")]
    public bool snapOnAwake = true;

    private void Awake()
    {
        if (snapOnAwake) Sync();
    }

    private void LateUpdate()
    {
        Sync();
    }

    private void Sync()
    {
        // 3D 本体已经死了（或不存在了）→ 自己也没必要留着
        if (source3D == null || MonsterDeathRegistry.IsDeadAt(source3D.position))
        {
            Destroy(gameObject);
            return;
        }

        Vector3 s = source3D.position;
        Vector3 p = transform.position;

        transform.position = new Vector3(
            copyX ? s.x : p.x,
            copyY ? s.y : p.y,
            keepOwnZ ? p.z : s.z);
    }
}
