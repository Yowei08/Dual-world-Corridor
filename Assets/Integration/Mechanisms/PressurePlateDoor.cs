// PressurePlateDoor.cs —— 压力板双压开门（完全重做，不依赖任何旧组件）
//
// 需求：
//   1. 每块压力板内部只有一个 bool：被踩 = true，松开 = false
//   2. 2D 压力板被踩 → 对应 3D 压力板 bool 变 true；没踩 → false
//   3. 两块 3D 压力板都为 true → 开门
//   4. 压力板有被踩下沉画动画
//
// 判定不依赖触发器事件、不依赖 IMechanismWeight、不依赖其他脚本：
//   每帧用"板范围内的玩家/残影"直接算 bool。

using System.Collections.Generic;
using UnityEngine;

[DefaultExecutionOrder(500)]
public class PressurePlateDoor : MonoBehaviour
{
    [System.Serializable]
    public class Plate
    {
        public string name = "板";
        public Transform root;          // 判定中心（用它的碰撞体/渲染器算范围）
        public Transform visual;        // 下沉动画的对象（留空则用 root）
        public float sinkDepth = 0.12f; // 下沉深度
        public float sinkSpeed = 10f;   // 下沉速度
        public bool is2D;               // 是否 2D 世界的板

        [System.NonSerialized] public bool pressed;
        [System.NonSerialized] public Vector3 home;
        [System.NonSerialized] public bool homed;
    }

    [Header("板（2D 板 + 两块 3D 板）")]
    public Plate plate2D = new Plate { name = "2D板", is2D = true };
    public Plate plate3D_A = new Plate { name = "3D板A" };   // 由 2D 板带动
    public Plate plate3D_B = new Plate { name = "3D板B" };   // 玩家自己踩

    [Header("门")]
    public MechanismGate gate;
    public bool latch = true;

    [Header("识别")]
    [Tooltip("判定高度：板面往上多少米内算站在板上")]
    public float bodyHeight = 2.5f;
    public float edgeTolerance = 0.35f;

    [Header("调试")]
    public bool logState = true;

    private float logTimer;

    // ================= 每帧 =================

    private void LateUpdate()
    {
        EnsureHome();

        // 1) 2D 板：残影或玩家踩着？
        plate2D.pressed = BodyOn(plate2D);

        // 2) 3D 板 A：状态由 2D 板决定（这就是"2D 带动 3D"）
        plate3D_A.pressed = plate2D.pressed;

        // 3) 3D 板 B：玩家踩着？
        plate3D_B.pressed = BodyOn(plate3D_B);

        // 4) 动画
        Animate(plate2D);
        Animate(plate3D_A);
        Animate(plate3D_B);

        // 5) 两块 3D 板都为 true → 开门
        bool bothDown = plate3D_A.pressed && plate3D_B.pressed;

        if (gate != null)
        {
            if (bothDown && !gate.IsOpen)
            {
                gate.Open();
                Log("两块压力板都为 true → 开门");
            }
            else if (!bothDown && !latch && gate.IsOpen)
            {
                gate.Close();
                Log("有板松开 → 关门");
            }
        }

        if (logState && Time.time - logTimer > 1f)
        {
            logTimer = Time.time;
            if (plate2D.pressed || plate3D_A.pressed || plate3D_B.pressed || (gate != null && gate.IsOpen))
                Log("2D=" + plate2D.pressed + " A=" + plate3D_A.pressed + " B=" + plate3D_B.pressed
                    + " 门=" + (gate != null && gate.IsOpen));
        }
    }

    // ================= 判定 =================

    /// <summary>板范围内有没有玩家 / 残影</summary>
    private bool BodyOn(Plate p)
    {
        if (p == null || p.root == null) return false;

        Bounds area = AreaOf(p.root);

        foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (t == null) continue;
            if (t.IsChildOf(p.root)) continue;       // 板自己的零件
            if (p.visual != null && t.IsChildOf(p.visual)) continue;

            string go = t.name;
            if (go.StartsWith("Mech_") || go.StartsWith("A2_") || go.StartsWith("A3_")) continue;
            if (go.Contains("Mechanism")) continue;
            if (!IsBody(t)) continue;

            Vector3 v = t.position;
            if (v.x < area.min.x - edgeTolerance || v.x > area.max.x + edgeTolerance) continue;
            if (v.z < area.min.z - edgeTolerance || v.z > area.max.z + edgeTolerance) continue;
            if (v.y < area.min.y - bodyHeight || v.y > area.max.y + bodyHeight) continue;

            return true;
        }

        return false;
    }

    private static Bounds AreaOf(Transform root)
    {
        Collider c3 = root.GetComponent<Collider>();
        if (c3 != null) return c3.bounds;

        Collider2D c2 = root.GetComponent<Collider2D>();
        if (c2 != null)
        {
            Bounds b = c2.bounds;
            b.Expand(new Vector3(0f, 0f, 2f));
            return b;
        }

        Renderer rd = root.GetComponent<Renderer>();
        if (rd == null) rd = root.GetComponentInChildren<Renderer>();
        if (rd != null) return rd.bounds;

        return new Bounds(root.position, new Vector3(2.5f, 0.5f, 2.5f));
    }

    private static bool IsBody(Transform t)
    {
        string go = t.name;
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

    // ================= 动画 =================

    private void EnsureHome()
    {
        Home(plate2D);
        Home(plate3D_A);
        Home(plate3D_B);
    }

    private static void Home(Plate p)
    {
        if (p == null || p.homed) return;
        Transform v = p.visual != null ? p.visual : p.root;
        if (v == null) return;
        p.home = v.localPosition;
        p.homed = true;
    }

    private static void Animate(Plate p)
    {
        if (p == null || !p.homed) return;
        Transform v = p.visual != null ? p.visual : p.root;
        if (v == null) return;

        Vector3 target = p.pressed ? p.home + Vector3.down * p.sinkDepth : p.home;
        float k = 1f - Mathf.Exp(-p.sinkSpeed * Time.deltaTime);
        v.localPosition = Vector3.Lerp(v.localPosition, target, k);
    }

    // ================= 调试 =================

    private void Log(string msg)
    {
        Debug.Log("[PlateDoor] " + msg);
    }
}
