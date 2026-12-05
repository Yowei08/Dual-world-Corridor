// Plate2DTo3DLink.cs
// 让 2D 压力板被踩时，把对应 3D 压力板也视为被踩。
// 用法：挂在 2D 那块板（带 MechanismPlate）上，target 指向 3D 那块。

using UnityEngine;

[DefaultExecutionOrder(100)]
public class Plate2DTo3DLink : MonoBehaviour
{
    [Tooltip("2D 这块板的 MechanismPlate（留空则自动取本物体）")]
    public MechanismPlate source2D;

    [Tooltip("对应到 3D 世界的压力板")]
    public MechanismPlate target3D;

    [Tooltip("找不到时按最近的 3D 板自动绑定")]
    public bool autoBindNearest = true;

    private void Awake()
    {
        if (source2D == null) source2D = GetComponent<MechanismPlate>();
        if (target3D == null && autoBindNearest) target3D = FindNearest3D();
    }

    private MechanismPlate FindNearest3D()
    {
        if (source2D == null) return null;

        MechanismPlate best = null;
        float bestD = 999f;

        foreach (var p in Object.FindObjectsByType<MechanismPlate>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (p == null || p == source2D) continue;
            if (p.transform.position.z > 100f) continue;      // 只要 3D 世界的

            float d = Vector2.Distance(
                new Vector2(p.transform.position.x, p.transform.position.y),
                new Vector2(source2D.transform.position.x, source2D.transform.position.y));

            if (d < bestD) { bestD = d; best = p; }
        }

        return best;
    }

    private void LateUpdate()
    {
        if (source2D == null || target3D == null) return;

        // 2D 被踩（触发器 或 残影/玩家站在板上）→ 3D 强制被踩
        bool down = source2D.IsPressed || PlateProximity.Occupied(source2D);

        if (target3D.IsForced != down)
            target3D.ForcePress(down);
    }

    /// <summary>给 TwoPlatesGate 用：3D 板是否被 2D 侧顶着</summary>
    public bool IsDriving
    {
        get { return source2D != null && (source2D.IsPressed || PlateProximity.Occupied(source2D)); }
    }
}
