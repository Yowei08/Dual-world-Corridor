// GateOpensOnShieldDrop.cs —— 盾巡卫掉落物被拾取后，打开指定的机关门
// 挂在门（或门附近任意物体）上；gate 留空时自动在本物体/子物体/场景里找 MechanismGate。

using UnityEngine;

public class GateOpensOnShieldDrop : MonoBehaviour
{
    [Header("要打开的门")]
    [Tooltip("留空则自动找本物体或最近的 MechanismGate")]
    public MechanismGate gate;
    [Tooltip("也可以直接驱动门板升降（MechanismGate 不存在时用这个）")]
    public DoorPanelAnimation doorPanel;

    [Header("规则")]
    [Tooltip("只要盾巡卫的掉落被拾取就开门")]
    public bool reactToShieldDrop = true;
    [Tooltip("只开一次")]
    public bool onlyOnce = true;

    private bool opened;

    private void Awake()
    {
        // 只在自身层级里找控制器，避免误绑到远处的门
        if (gate == null) gate = GetComponent<MechanismGate>();
        if (gate == null) gate = GetComponentInParent<MechanismGate>();
        if (gate == null) gate = GetComponentInChildren<MechanismGate>();

        if (doorPanel == null) doorPanel = GetComponent<DoorPanelAnimation>();
        if (doorPanel == null) doorPanel = GetComponentInParent<DoorPanelAnimation>();
        if (doorPanel == null) doorPanel = GetComponentInChildren<DoorPanelAnimation>();

        if (gate == null && doorPanel == null)
            Debug.LogWarning("[DropGate] " + name + " 既没有 MechanismGate 也没有 DoorPanelAnimation，拾取后无法开门");
    }

    private int seenCount = -1;

    private void OnEnable()
    {
        GuardDropFactory.OnCollected += HandleCollected;
        seenCount = GuardDropFactory.CollectedCount;   // 避免把之前的拾取当成新事件
    }

    private void Update()
    {
        // 轮询兜底：事件订阅万一没生效（对象启停时序），这里一样能开
        int now = GuardDropFactory.CollectedCount;
        if (seenCount < 0) { seenCount = now; return; }
        if (now != seenCount)
        {
            seenCount = now;
            HandleCollected(GuardDropFactory.LastCollectedId);
        }
    }

    private void OnDisable()
    {
        GuardDropFactory.OnCollected -= HandleCollected;
    }

    private void HandleCollected(string dropId)
    {
        if (onlyOnce && opened) return;

        if (reactToShieldDrop && !string.IsNullOrEmpty(dropId) && !dropId.StartsWith("ShieldDrop")) return;

        opened = true;

        if (doorPanel != null)
        {
            doorPanel.Open();
            Debug.Log("[DropGate] 拾取掉落物(" + dropId + ") → 门板升起: " + doorPanel.name);
        }
        else if (gate != null)
        {
            gate.Open();
            Debug.Log("[DropGate] 拾取掉落物(" + dropId + ") → 开门(MechanismGate): " + gate.name);
        }
        else
        {
            Debug.LogWarning("[DropGate] 拾取掉落物但没找到可开的门: " + name);
        }
    }

    private MechanismGate FindNearestGate()
    {
        MechanismGate best = null;
        float bestD = float.MaxValue;

        foreach (MechanismGate g in Object.FindObjectsByType<MechanismGate>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (g == null) continue;
            float d = Vector3.Distance(g.transform.position, transform.position);
            if (d < bestD) { bestD = d; best = g; }
        }

        return best;
    }

    /// <summary>调试用：直接开门</summary>
    public void ForceOpen() { HandleCollected("ShieldDrop_Debug"); }
}
