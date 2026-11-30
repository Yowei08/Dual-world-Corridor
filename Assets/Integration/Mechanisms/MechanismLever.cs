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

        if ((who.position - transform.position).sqrMagnitude > interactRadius * interactRadius) return;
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
