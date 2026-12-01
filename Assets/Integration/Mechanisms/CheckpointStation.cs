// CheckpointStation.cs
// 存档 / 回溯（服务玩家的自动检查点）
//
// 规则（策划口径）：
//   1) 自动存档：走到存档点附近自动记录；捡到手稿也自动记录一次
//   2) 掉落回退：玩家掉到虚空（比存档点低太多）→ 自动送回最近存档点
//   3) 不能跳关：存档点只在"玩家已经走过的地方"，回退永远往回送，不会往前
//
// 组成：
//   CheckpointSystem    —— 静态存档数据（位置/名称）
//   CheckpointStation   —— 场景里的存档点（走进去自动激活，光柱变色）
//   CheckpointRestore   —— 掉落自动回退 + F9 手动回退

using UnityEngine;

/// <summary>存档数据（静态，跨组件共享）。</summary>
public static class CheckpointSystem
{
    public static Vector3 Saved3D { get; private set; }
    public static Vector3 Saved2D { get; private set; }
    public static string Label { get; private set; } = "（未存档）";
    public static bool HasSave { get; private set; }

    public static void Save(Vector3 pos3D, Vector3 pos2D, string label)
    {
        Saved3D = pos3D;
        Saved2D = pos2D;
        Label = label;
        HasSave = true;

        Debug.Log("[Checkpoint] 自动存档：" + label + "  " + pos3D.ToString("F1"));
    }
}

public class CheckpointStation : MonoBehaviour
{
    [Header("配置")]
    public string label = "存档点";
    [Tooltip("走进去就自动存档，不用按 E")]
    public float radius = 6f;
    public Transform player3D;
    public Transform player2D;

    [Header("表现")]
    public Color idleColor = new Color(0.4f, 0.7f, 0.9f, 0.25f);
    public Color activeColor = new Color(0.3f, 1f, 0.75f, 0.55f);

    public bool IsCurrent { get; private set; }

    private Renderer[] renderers;

    private void Awake()
    {
        renderers = GetComponentsInChildren<Renderer>(true);
    }

    private void Start()
    {
        Paint(idleColor);
    }

    private void Update()
    {
        if (player3D == null || IsCurrent) return;

        float sqr = (player3D.position - transform.position).sqrMagnitude;
        if (sqr > radius * radius) return;

        Activate();
    }

    /// <summary>玩家进入范围 → 自动存档。</summary>
    public void Activate()
    {
        foreach (CheckpointStation other in FindObjectsByType<CheckpointStation>(FindObjectsSortMode.None))
        {
            if (other != this) other.SetCurrent(false);
        }

        SetCurrent(true);

        Vector3 p3 = player3D != null ? player3D.position : transform.position;
        Vector3 p2 = new Vector3(p3.x, p3.y, 200f);
        CheckpointSystem.Save(p3, p2, label);
    }

    private void SetCurrent(bool value)
    {
        IsCurrent = value;
        Paint(value ? activeColor : idleColor);
    }

    private void Paint(Color c)
    {
        if (renderers == null) return;
        foreach (Renderer r in renderers)
        {
            if (r == null) continue;
            if (r.material != null) r.material.color = c;
        }
    }
}

/// <summary>掉落虚空自动回退 + F9 手动回退。</summary>
public class CheckpointRestore : MonoBehaviour
{
    public Transform player3D;
    public Transform player2D;

    [Header("掉落判定")]
    [Tooltip("从最后一次站稳的高度往下掉多少米算掉进虚空")]
    public float fallFromGround = 6f;
    [Tooltip("绝对下限（低于这个高度一定算掉落）")]
    public float absoluteFloor = -25f;

    private float cooldownUntil;
    private float lastLogTime;

    private float lastGroundedY = float.NegativeInfinity;
    private bool wasGrounded;

    private void Update()
    {
        if (player3D == null) return;

        // 手动回退（调试用）
        if (Input.GetKeyDown(KeyCode.F9))
        {
            Restore("手动按 F9");
            return;
        }

        if (Time.time < cooldownUntil) return;

        // 记录"最后一次站稳的高度"：判断掉落用相对高度，不依赖关卡绝对高度
        CharacterController cc = player3D.GetComponent<CharacterController>();
        bool grounded = cc != null ? cc.isGrounded : false;

        if (grounded)
        {
            lastGroundedY = player3D.position.y;
            wasGrounded = true;
        }

        if (!CheckpointSystem.HasSave) return;

        float y = player3D.position.y;
        bool fellRelatively = wasGrounded && lastGroundedY > float.NegativeInfinity
                              && y < lastGroundedY - fallFromGround;
        bool fellAbsolute = y < absoluteFloor;

        if (fellRelatively || fellAbsolute)
        {
            Restore(fellAbsolute ? "掉出关卡边界" : "掉落虚空");
        }
    }

    public void Restore(string reason)
    {
        if (!CheckpointSystem.HasSave)
        {
            if (Time.time - lastLogTime > 3f)
            {
                lastLogTime = Time.time;
                Debug.Log("[Checkpoint] 还没有存档点（先走过任意大场景入口）");
            }
            return;
        }

        Vector3 p = CheckpointSystem.Saved3D;

        CharacterController cc = player3D.GetComponent<CharacterController>();
        if (cc != null) cc.enabled = false;
        player3D.position = p;
        if (cc != null) cc.enabled = true;

        if (player3D.TryGetComponent(out Rigidbody rb))
        {
            rb.linearVelocity = Vector3.zero;
        }

        if (player2D != null)
        {
            player2D.position = new Vector3(p.x, p.y, 200f);
        }

        // 给一点缓冲，避免刚回去又被判定为掉落
        cooldownUntil = Time.time + 1.2f;

        Debug.Log("[Checkpoint] " + reason + " → 回到存档点：" + CheckpointSystem.Label + " " + p.ToString("F1"));
    }
}
