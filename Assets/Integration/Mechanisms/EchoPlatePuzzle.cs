// EchoPlatePuzzle.cs —— 残影双压板机关（一次判定到底，不再依赖链式组件）
//
// 设计（按策划要求）：
//   · 2D 压力板被残影（或玩家）踩住  → 对应 3D 压力板 A 变成"被踩"（bool = true）
//   · 玩家站上 3D 压力板 B          → B 变成"被踩"
//   · A 与 B 同时为 true            → 开门
//   · 任何一边松开                  → 各自回 false（门可保持，看 latch）
//   · 两块板都有下沉动画
//
// 挂载位置：门（Gate_205_Echo）或任意常驻物体上均可。

using UnityEngine;

[DefaultExecutionOrder(200)]
public class EchoPlatePuzzle : MonoBehaviour
{
    [Header("压力板")]
    [Tooltip("2D 那块（残影踩）")]
    public MechanismPlate plate2D;

    [Tooltip("与 2D 板对应的 3D 板（由 2D 带动，玩家不用踩）")]
    public MechanismPlate plate3D_A;

    [Tooltip("玩家自己要踩的 3D 板")]
    public MechanismPlate plate3D_B;

    [Header("门")]
    public MechanismGate gate;

    [Tooltip("门开之后不再关")]
    public bool latch = false;

    [Header("调试")]
    public bool logState = true;

    // ---- 状态（唯一真相） ----
    public bool A { get; private set; }   // 3D 板 A：由 2D 板带动
    public bool C { get; private set; }   // 3D 板 B：由玩家踩

    private float logTimer;

    private void Awake()
    {
        AutoBind();
    }

    private void AutoBind()
    {
        if (plate2D == null || plate3D_A == null || plate3D_B == null)
        {
            foreach (var p in Object.FindObjectsByType<MechanismPlate>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (p == null) continue;

                if (p.transform.position.z > 100f && plate2D == null)
                    plate2D = p;
            }
        }

        if (gate == null) gate = GetComponent<MechanismGate>();
        if (gate == null) gate = GetComponentInParent<MechanismGate>();
    }

    private void LateUpdate()
    {
        // ---- 2D 板：残影/玩家是否踩着 ----
        bool aDown = Pressed(plate2D);

        // ---- 3D 板：玩家是否踩着（两块任意一块都算：B 板或 A 板）
        // 只用"人在板上"判定，不看 IsPressed —— A 板会被我们自己 ForcePress，
        // 用 IsPressed 会自我满足。
        bool cDown = BodyOnPlate(plate3D_B) || BodyOnPlate(plate3D_A);

        A = aDown;
        C = cDown;

        // 把 A 的结果写进 3D 板 A 的状态（这一步就是"2D 带动 3D"）
        Apply(plate3D_A, aDown);

        // 两块都满足 → 开门
        if (gate != null && A && C && !gate.IsOpen)
        {
            gate.Open();
            Debug.Log("[EchoPuzzle] A(2D带动)=" + A + " B(玩家)=" + C + " → 开门");
        }
        else if (gate != null && !latch && gate.IsOpen && !(A && C))
        {
            gate.Close();
            Debug.Log("[EchoPuzzle] 有一块板松开 → 关门");
        }

        if (logState && Time.time - logTimer > 1f)
        {
            logTimer = Time.time;
            if (A || C || (gate != null && gate.IsOpen))
                Debug.Log("[EchoPuzzle] A=" + A + " B=" + C + " gateOpen=" + (gate != null && gate.IsOpen));
        }
    }

    /// <summary>板是否被踩：触发器重量或其自带的状态，或玩家/残影站在板范围内</summary>
    private bool Pressed(MechanismPlate p)
    {
        if (p == null) return false;
        if (p.IsPressed) return true;
        return BodyOnPlate(p);
    }

    /// <summary>直接把板压下去 / 抬起来（含动画状态与颜色）</summary>
    private void Apply(MechanismPlate p, bool down)
    {
        if (p == null) return;
        if (p.IsForced == down) return;
        p.ForcePress(down);
    }

    /// <summary>玩家 / 残影是否站在板面范围内（按板碰撞体包围盒，水平紧、竖直 ±2.2 米）</summary>
    private bool BodyOnPlate(MechanismPlate p)
    {
        Bounds area;
        if (!AreaOf(p, out area)) return false;

        foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (t == null) continue;
            if (t.IsChildOf(p.transform)) continue;      // 板自己的零件不算
            if (!IsBody(t)) continue;

            Vector3 v = t.position;
            if (v.x < area.min.x - 0.2f || v.x > area.max.x + 0.2f) continue;
            if (v.z < area.min.z - 0.2f || v.z > area.max.z + 0.2f) continue;
            if (v.y < area.min.y - 2.2f || v.y > area.max.y + 2.2f) continue;

            return true;
        }
        return false;
    }

    private static bool AreaOf(MechanismPlate p, out Bounds area)
    {
        area = new Bounds(p.transform.position, new Vector3(2.5f, 0.6f, 2.5f));

        Collider c3 = p.GetComponent<Collider>();
        if (c3 != null) { area = c3.bounds; return true; }

        Collider2D c2 = p.GetComponent<Collider2D>();
        if (c2 != null) { area = c2.bounds; area.Expand(new Vector3(0f, 0f, 2f)); return true; }

        Renderer rd = p.GetComponent<Renderer>();
        if (rd != null) { area = rd.bounds; return true; }

        return false;
    }

    /// <summary>只认玩家与残影；机关本体、生成器、美术占位一律排除</summary>
    private static bool IsBody(Transform t)
    {
        string go = t.name;
        if (go.StartsWith("Mech_") || go.StartsWith("A2_") || go.StartsWith("A3_")) return false;
        if (go.Contains("Mechanism")) return false;

        if (go.Contains("Player")) return true;
        if (go.Contains("Echo")) return true;
        if (go.Contains("Clone")) return true;
        if (t.gameObject.CompareTag("Player")) return true;

        foreach (var c in t.GetComponents<Component>())
        {
            if (c == null) continue;
            string n = c.GetType().Name;
            if (n.Contains("Player")) return true;
            if (n.Contains("Clone")) return true;
            if (n.Contains("Echo") && !n.Contains("Mechanism")) return true;
        }

        return false;
    }
}
