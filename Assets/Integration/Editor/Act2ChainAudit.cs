// Act2ChainAudit.cs
// 2.01 砍链配重体检：链条 / 配重 / 压板 / 门梁 的真实位置、碰撞体、以及配重正下方有什么。
// 批处理：-executeMethod Act2ChainAudit.RunBatch

using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class Act2ChainAudit
{
    private const string ScenePath = "Assets/Scenes/Map1_Whitebox_Flow_v2_第一幕机关版.unity";

    [MenuItem("Tools/机关 v2/5. 2.01 链条体检", false, 5)]
    public static void RunMenu() { Run(); }

    public static void RunBatch() { Run(); }

    public static void Run()
    {
        Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        Physics.SyncTransforms();

        Transform w2 = null;
        List<Transform> all = new List<Transform>();
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            if (root.name == "2DWorld") w2 = root.transform;
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true)) all.Add(t);
        }

        StringBuilder sb = new StringBuilder();
        sb.AppendLine("===== 2.01 砍链配重体检 =====");

        string[] keys = { "Chain", "Counterweight", "Pressure_Plate", "Gate_Lintel", "Weight" };
        foreach (Transform t in all)
        {
            bool match = false;
            foreach (string k in keys) if (t.name.Contains(k)) { match = true; break; }
            if (!match) continue;

            bool in2D = w2 != null && t.IsChildOf(w2);
            Collider c3 = t.GetComponent<Collider>();
            Collider2D c2 = t.GetComponent<Collider2D>();
            Rigidbody rb = t.GetComponent<Rigidbody>();

            string colInfo = c3 != null ? c3.GetType().Name + (c3.isTrigger ? "(trigger)" : "") : (c2 != null ? c2.GetType().Name : "❌无碰撞体");
            string rbInfo = rb != null ? ("rigidbody kinematic=" + rb.isKinematic + " mass=" + rb.mass) : "";

            sb.AppendLine(string.Format("  {0,-34} {1}  pos={2}  碰撞={3}  {4}",
                t.name, in2D ? "[2D]" : "[3D]", t.position.ToString("F2"), colInfo, rbInfo));
        }

        // 配重正下方
        Transform weight = null;
        foreach (Transform t in all)
        {
            if (t.name != "Counterweight") continue;
            if (w2 != null && t.IsChildOf(w2)) continue;
            weight = t;
            break;
        }

        if (weight != null)
        {
            sb.AppendLine("--- 配重正下方（X=" + weight.position.x.ToString("F1") + ", Z=" + weight.position.z.ToString("F1") + "）---");
            RaycastHit hit;
            if (Physics.Raycast(weight.position + Vector3.down * 0.1f, Vector3.down, out hit, 60f, ~0, QueryTriggerInteraction.Ignore))
            {
                sb.AppendLine(string.Format("  命中 {0}  y={1:F2}  距离 {2:F2} m", hit.collider.name, hit.point.y, weight.position.y - hit.point.y));
            }
            else sb.AppendLine("  下方 60 m 内没有任何碰撞体（配重会掉穿）");
        }

        // 压板与配重的水平距离
        Transform plate = null;
        foreach (Transform t in all)
        {
            if (!t.name.Contains("Weight_Pressure_Plate")) continue;
            if (w2 != null && t.IsChildOf(w2)) continue;
            plate = t;
            break;
        }
        if (weight != null && plate != null)
        {
            Vector3 d = plate.position - weight.position;
            Vector3 flat = new Vector3(d.x, 0f, d.z);
            sb.AppendLine("--- 配重 vs 压板 ---");
            sb.AppendLine(string.Format("  配重 {0}  压板 {1}", weight.position.ToString("F2"), plate.position.ToString("F2")));
            sb.AppendLine(string.Format("  水平距离 {0:F2} m（竖直差 {1:F2} m）", flat.magnitude, d.y));
        }

        Debug.Log(sb.ToString());
    }
}
