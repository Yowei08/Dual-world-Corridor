// MechanismGate.cs
// 极简开门：收到 Open() 就沿指定方向让门板滑开，并关掉它的碰撞。
// 版式：门框 + 门板分离，门板只做表现，阻挡取决于 collider。

using UnityEngine;
using UnityEngine.Events;

public class MechanismGate : MonoBehaviour
{
    [Header("引用")]
    public Transform doorPanel;

    [Header("表现")]
    public Vector3 openOffset = new Vector3(0f, 4f, 0f);
    public float openSpeed = 3f;

    [Header("事件")]
    public UnityEvent onOpened;

    public bool IsOpen { get; private set; }

    private Vector3 closedPosition;
    private Collider[] blockers;

    private void Awake()
    {
        if (onOpened == null) onOpened = new UnityEvent();

        if (doorPanel == null) doorPanel = transform;
        closedPosition = doorPanel.localPosition;
        blockers = doorPanel.GetComponentsInChildren<Collider>();
    }

    public void Open()
    {
        if (IsOpen) return;
        IsOpen = true;

        for (int i = 0; i < blockers.Length; i++)
        {
            if (blockers[i] != null) blockers[i].enabled = false;
        }

        if (onOpened != null) onOpened.Invoke();
    }

    public void Close()
    {
        if (!IsOpen) return;
        IsOpen = false;

        for (int i = 0; i < blockers.Length; i++)
        {
            if (blockers[i] != null) blockers[i].enabled = true;
        }
    }

    private void Update()
    {
        if (!IsOpen || doorPanel == null) return;

        Vector3 target = closedPosition + openOffset;
        doorPanel.localPosition = Vector3.MoveTowards(doorPanel.localPosition, target,
            openSpeed * Time.deltaTime);
    }
}
