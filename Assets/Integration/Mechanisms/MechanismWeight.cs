// MechanismWeight.cs
// 「我有多少重量，且此刻算不算数」——踏板只认这个组件，不认标签、不认名字。
// 单独一份是为了不依赖川的 PressureWeight（那个绑在他自己的维度判定上）。

using UnityEngine;

public interface IMechanismWeight
{
    float Weight { get; }
    bool Counts { get; }
}

public class MechanismWeight : MonoBehaviour, IMechanismWeight
{
    [Header("规则")]
    public float weight = 1f;
    public DimensionMode activeIn = DimensionMode.Both;

    public float Weight { get { return weight; } }

    /// <summary>只有“在这个维度存在”的重量才算数。</summary>
    public bool Counts
    {
        get { return isActiveAndEnabled && DimensionState.ActiveIn(activeIn); }
    }
}
