// TwoPlatesGate.cs
// 两块压力板同时被踩 → 开门。任一抬起 → 关门（可在 Inspector 改 latch）。
// 配合 Plate2DTo3DLink 使用：2D 残影踩板会把对应 3D 板 ForcePress。

using UnityEngine;

public class TwoPlatesGate : MonoBehaviour
{
    [Header("压力板")]
    public MechanismPlate plateA;
    public MechanismPlate plateB;

    [Header("门")]
    public MechanismGate gate;

    [Tooltip("一旦打开就不再关闭")]
    public bool latch = false;

    [Tooltip("两块都满足后延迟多久开门")]
    public float delay = 0f;

    private bool opened;
    private float clock;

    public bool BothPressed
    {
        get { return IsDown(plateA) && IsDown(plateB); }
    }

    /// <summary>触发器状态 或 位置判定（兜底）任一成立即算被踩</summary>
    private static bool IsDown(MechanismPlate p)
    {
        if (p == null) return false;
        return p.IsPressed || PlateProximity.Occupied(p);
    }

    private void Update()
    {
        if (plateA == null || plateB == null) return;

        if (BothPressed)
        {
            if (opened && latch) return;

            clock += Time.deltaTime;
            if (clock < delay) return;

            if (gate != null) gate.Open();
            if (!opened)
            {
                opened = true;
                Debug.Log("[TwoPlates] 两块压力板都已压下 → 开门（" + plateA.name + " + " + plateB.name + "）");
            }
        }
        else
        {
            clock = 0f;
            if (latch) return;

            if (opened)
            {
                opened = false;
                if (gate != null) gate.Close();
                Debug.Log("[TwoPlates] 压力板抬起 → 关门");
            }
        }
    }
}
