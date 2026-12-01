// Act3Audit.cs
// 第二展厅收尾盘点（X 465~540）+ 第三展厅锚点普查（X 540~800）。
// 批处理：-executeMethod Act3Audit.RunBatch

using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class Act3Audit
{
    private const string ScenePath = "Assets/Scenes/Map1_Whitebox_Flow_v2_第一幕机关版.unity";

    private static readonly string[] Keywords =
    {
        "Laser", "Eye", "Cover", "Column", "Pillar", "Sentinel", "Prism", "Crystal", "Wheel",
        "Gear", "Chain", "Bell", "Lamp", "Tree", "Sprout", "Ramp", "Gate", "Door", "Lintel",
        "Plate", "Fragment", "Archives", "Sanctum", "Archive", "Painting", "Velvet", "Lev", "Elevator",
    };

    [MenuItem("Tools/机关 v2/7. 第二/三展厅锚点普查", false, 7)]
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
        sb.AppendLine("===== 锚点普查：第二展厅收尾 (465~545) + 第三展厅 (545~800) =====");

        float lastSection = -1f;
        foreach (Transform t in all)
        {
            if (t.position.x < 465f || t.position.x > 800f) continue;

            bool match = false;
            foreach (string k in Keywords) if (t.name.Contains(k)) { match = true; break; }
            if (!match) continue;

            // 同名锚点只打印一次
            bool printed = false;
            // 简化：全部打印，但 2D/3D 标注
            bool in2D = w2 != null && t.IsChildOf(w2);

            if (t.position.x > 545f && lastSection < 545f)
            {
                sb.AppendLine("---------- 以下为第三展厅区间 (X>545) ----------");
                lastSection = 545f;
            }

            Collider c3 = t.GetComponent<Collider>();
            Collider2D c2 = t.GetComponent<Collider2D>();
            string col = c3 != null ? c3.GetType().Name : (c2 != null ? c2.GetType().Name : "—");

            sb.AppendLine(string.Format("  {0,-44} {1} pos={2} 碰撞={3} 子={4} 父={5}",
                t.name, in2D ? "[2D]" : "[3D]", t.position.ToString("F1"), col, t.childCount,
                t.parent != null ? t.parent.name : "root"));
        }

        Debug.Log(sb.ToString());
    }
}
