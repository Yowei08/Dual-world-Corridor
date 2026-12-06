// ActivateOnEvent.cs
// 把"某个事件发生"翻译成"某个物体出现/消失"。
// 用于：拾取后让另一世界的碎片副本 / 光柱消失；或让某个门/提示消失。

using UnityEngine;
using UnityEngine.Events;

public class ActivateOnEvent : MonoBehaviour
{
    [Header("目标")]
    public GameObject target;
    public bool setActive = true;

    [Header("可选：给目标上的碎片也解锁能力")]
    public bool alsoUnlockEcho;

    [Header("事件（供外部反查）")]
    public UnityEvent onApplied;

    private void Awake()
    {
        if (onApplied == null) onApplied = new UnityEvent();
    }

    /// <summary>挂给 UnityEvent（持久化监听可直接选这个无参方法）。</summary>
    public void Activate()
    {
        if (target != null) target.SetActive(setActive);
        if (alsoUnlockEcho) AbilityState.Echo = true;
        Debug.Log("[Activate] " + name + " → " + (target != null ? target.name + " = " + setActive : "无目标"));
        if (onApplied != null) onApplied.Invoke();
    }
}
