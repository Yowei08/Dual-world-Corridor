// MechanismGate.cs
// 极简开门：收到 Open() 就沿指定方向让门板滑开，并关掉它的碰撞。
// 版式：门框 + 门板分离，门板只做表现，阻挡取决于 collider。

using UnityEngine;
using UnityEngine.Events;

public class MechanismGate : MonoBehaviour
{
    [Header("引用")]
    public Transform doorPanel;
    [Tooltip("2D 世界里的同一扇门（一起升起，否则切 2D 能绕过）")]
    public Transform doorPanel2D;

    [Header("表现")]
    public Vector3 openOffset = new Vector3(0f, 4f, 0f);
    public float openSpeed = 3f;
    [Tooltip("开门时是否关掉碰撞体。false = 实体门靠向上移开，碰撞体跟着走（推荐）")]
    public bool disableCollidersOnOpen = false;

    [Header("事件")]
    public UnityEvent onOpened;

    public bool IsOpen { get; private set; }

    private Vector3 closedPosition;
    private Vector3 closedPosition2D;
    private Vector3 doorPanel2DOffset = new Vector3(0f, 6f, 0f);
    private Collider[] blockers;
    private Collider2D[] blockers2D;
    private bool verified;

    private void Awake()
    {
        if (onOpened == null) onOpened = new UnityEvent();

        if (doorPanel == null) doorPanel = transform;
        closedPosition = doorPanel.localPosition;
        blockers = doorPanel.GetComponentsInChildren<Collider>(true);
        blockers2D = doorPanel.GetComponentsInChildren<Collider2D>(true);
        if (doorPanel2D != null) closedPosition2D = doorPanel2D.localPosition;
    }

    public void Open()
    {
        MechanismSounds.PlayGateOpen();
        if (IsOpen) return;
        IsOpen = true;

        // 实体门：默认保持碰撞体，靠门扇整体上移把路让开
        if (disableCollidersOnOpen)
        {
            for (int i = 0; i < blockers.Length; i++)
                if (blockers[i] != null) blockers[i].enabled = false;
        }

        doorPanel2DOffset = new Vector3(openOffset.x, openOffset.y, 0f);

        if (onOpened != null) onOpened.Invoke();
    }

    public void Close()
    {
        if (!IsOpen) return;
        IsOpen = false;

        for (int i = 0; i < blockers.Length; i++)
            if (blockers[i] != null) blockers[i].enabled = true;
    }

    private void Update()
    {
        if (!IsOpen || doorPanel == null) return;

        Vector3 target = closedPosition + openOffset;
        doorPanel.localPosition = Vector3.MoveTowards(doorPanel.localPosition, target,
            openSpeed * Time.deltaTime);

        if (doorPanel2D != null)
        {
            doorPanel2D.localPosition = Vector3.MoveTowards(doorPanel2D.localPosition,
                closedPosition2D + doorPanel2DOffset, openSpeed * Time.deltaTime);
        }

        // 开门后自检一次：门口还剩下什么碰撞体（排查"显示已开但过不去"）
        if (!verified && Vector3.Distance(doorPanel.localPosition, target) < 0.05f)
        {
            verified = true;
            VerifyDoorway();
        }
    }

    private void VerifyDoorway()
    {
        Collider[] hits = Physics.OverlapBox(transform.position + Vector3.up * 2f,
            new Vector3(1.5f, 2.5f, 5f), Quaternion.identity, ~0, QueryTriggerInteraction.Ignore);

        System.Text.StringBuilder sb = new System.Text.StringBuilder();
        sb.Append("[Gate] " + name + " 已开，门口仍存在的碰撞体: ");
        int n = 0;
        foreach (Collider h in hits)
        {
            if (h == null || h.transform.IsChildOf(transform)) continue;
            sb.Append(h.name + "(层" + LayerMask.LayerToName(h.gameObject.layer) + ") ");
            n++;
        }
        sb.Append(n == 0 ? "无（可以通行）" : "");
        Debug.Log(sb.ToString());
    }
}
