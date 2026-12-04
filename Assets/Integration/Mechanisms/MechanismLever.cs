// MechanismLever.cs
// 拉杆：玩家靠近按 E 切换一次，触发 UnityEvent。用于白模的 Central_Lever / Bell_Lever。

using UnityEngine;
using UnityEngine.Events;

public class MechanismLever : MonoBehaviour
{
    [Header("引用")]
    public Transform pivot;
    public Transform player;
    [Tooltip("2D 玩家（可选）")]
    public Transform player2D;

    [Header("规则")]
    public float interactRadius = 4f;
    public float pullAngle = 35f;

    [Header("事件")]
    public UnityEvent onPulled;
    public UnityEvent onReleased;

    public bool IsPulled { get; private set; }

    private void Awake()
    {
        if (onPulled == null) onPulled = new UnityEvent();
        if (onReleased == null) onReleased = new UnityEvent();
    }

    private void Update()
    {
        if (DimensionState.Busy) return;

        Transform who = (DimensionState.Is2D && player2D != null) ? player2D : player;
        if (who == null) return;

        // 2D 世界里玩家的 z 固定在 200 附近，而拉杆在 z≈0：判定前先把拉杆投到玩家所在的平面
        Vector3 leverPos = transform.position;
        if (DimensionState.Is2D) leverPos.z = who.position.z;

        if ((who.position - leverPos).sqrMagnitude > interactRadius * interactRadius) return;
        if (!MechanismInput.InteractDown) return;

        IsPulled = !IsPulled;

        if (pivot != null)
        {
            pivot.localRotation = Quaternion.Euler(0f, 0f, IsPulled ? pullAngle : 0f);
        }

        if (IsPulled) { if (onPulled != null) onPulled.Invoke(); }
        else { if (onReleased != null) onReleased.Invoke(); }
    }
}
