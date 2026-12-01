// CheckpointStation.cs
// 每个大场景一个存档点（对应第一/二/三/四展厅入口）
//
// 玩家走到存档点旁按 E → 记录当前位置（3D + 2D 两个世界）
// 之后按 F9 → 两个玩家一起回到最后记录的存档点（方便回溯/试错）
//
// 视觉：存档点上方一根青色半透明光柱 + 地面圆环，未激活时暗色，激活后变亮。

using UnityEngine;

public class CheckpointStation : MonoBehaviour
{
    [Header("配置")]
    public string label = "存档点";
    public float radius = 4f;
    public Transform player3D;
    public Transform player2D;

    [Header("表现")]
    public Color idleColor = new Color(0.4f, 0.7f, 0.9f, 0.25f);
    public Color activeColor = new Color(0.3f, 1f, 0.75f, 0.55f);

    public bool IsCurrent { get; private set; }
    public static CheckpointStation Current { get; private set; }

    public static Vector3 Saved3D { get; private set; }
    public static Vector3 Saved2D { get; private set; }
    public static string SavedLabel { get; private set; } = "（未存档）";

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
        if (player3D == null) return;

        float sqr = (player3D.position - transform.position).sqrMagnitude;
        if (sqr > radius * radius) return;

        if (MechanismInput.InteractDown) Activate();
    }

    public void Activate()
    {
        if (Current != null && Current != this) Current.SetCurrent(false);

        SetCurrent(true);
        Current = this;

        Saved3D = player3D != null ? player3D.position : transform.position;
        Saved2D = player2D != null ? new Vector3(Saved3D.x, Saved3D.y, 200f) : Saved3D;
        SavedLabel = label;

        Debug.Log("[Checkpoint] 已存档：" + label + "  位置 " + Saved3D.ToString("F1")
            + "（按 F9 回到这里）");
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

/// <summary>F9 回溯：把两个玩家送回最后激活的存档点。</summary>
public class CheckpointRestore : MonoBehaviour
{
    public Transform player3D;
    public Transform player2D;

    private void Update()
    {
        if (!Input.GetKeyDown(KeyCode.F9)) return;
        if (CheckpointStation.Current == null)
        {
            Debug.Log("[Checkpoint] 还没有存档点（走到存档点旁按 E）");
            return;
        }

        Vector3 p = CheckpointStation.Saved3D;

        if (player3D != null)
        {
            CharacterController cc = player3D.GetComponent<CharacterController>();
            if (cc != null) cc.enabled = false;
            player3D.position = p;
            if (cc != null) cc.enabled = true;
        }

        if (player2D != null)
        {
            player2D.position = new Vector3(p.x, p.y, 200f);
        }

        Debug.Log("[Checkpoint] 已回到存档点：" + CheckpointStation.SavedLabel + " " + p.ToString("F1"));
    }
}
