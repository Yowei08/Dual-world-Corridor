// Act3VisualAudit.cs
// 找大厅里"现成可用"的模型：门板 / 棱镜 / 水晶 / 齿轮 / 拉杆
// 批处理：-executeMethod Act3VisualAudit.RunBatch

using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class Act3VisualAudit
{
    private const string ScenePath = "Assets/Scenes/Map1_Whitebox_Flow_v2_第一幕机关版.unity";

    private static readonly string[] Keys =
    {
        "Prism", "Crystal", "Slider", "Door", "Gate", "Panel", "Leaf", "Armillary",
        "Lever", "Gear", "Seal", "Scope", "Manuscript", "Orb", "Lens",
    };

    [MenuItem("Tools/机关 v2/8. 大厅可用模型普查", false, 8)]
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
        sb.AppendLine("===== 大厅/工坊 可用模型普查 =====");

        foreach (Transform t in all)
        {
            bool match = false;
            foreach (string k in Keys) if (t.name.Contains(k)) { match = true; break; }
            if (!match) continue;

            bool in2D = w2 != null && t.IsChildOf(w2);
            Renderer[] rs = t.GetComponentsInChildren<Renderer>(true);
            if (rs.Length == 0) continue;   // 只列有网格的

            Bounds b = rs[0].bounds;
            for (int i = 1; i < rs.Length; i++) b.Encapsulate(rs[i].bounds);

            sb.AppendLine(string.Format("  {0,-42} {1} pos=({2}) 尺寸=({3}) 网格数={4} 子={5}",
                t.name, in2D ? "[2D]" : "[3D]",
                t.position.ToString("F1"),
                b.size.ToString("F2"),
                rs.Length, t.childCount));
        }

        Debug.Log(sb.ToString());
    }
}
