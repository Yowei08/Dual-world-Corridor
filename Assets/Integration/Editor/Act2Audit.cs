// Act2Audit.cs
// 第二展厅（5.2）锚点体检：盾巡卫 / 棱镜 / 接收水晶 / 碎片二 / 残影 A·B 板 / 出口门。
// 批处理：-executeMethod Act2Audit.RunBatch

using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class Act2Audit
{
    private const string ScenePath = "Assets/Scenes/Map1_Whitebox_Flow_v2_第一幕机关版.unity";

    private static readonly string[] Keywords =
    {
        "Sentinel", "Prism", "Crystal", "Fragment", "Echo", "Clone", "Reality_Exit",
        "Double_Lock", "Gate", "Lever", "Handwheel", "Wheel", "Beam", "Sun",
    };

    [MenuItem("Tools/机关 v2/4. 第二幕锚点体检", false, 4)]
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
        sb.AppendLine("===== 第二展厅锚点体检（X 240~520）=====");

        foreach (Transform t in all)
        {
            if (t.position.x < 240f || t.position.x > 520f) continue;

            bool match = false;
            foreach (string k in Keywords) if (t.name.Contains(k)) { match = true; break; }
            if (!match) continue;

            bool in2D = w2 != null && t.IsChildOf(w2);
            Collider c3 = t.GetComponent<Collider>();
            Collider2D c2 = t.GetComponent<Collider2D>();
            string col = c3 != null ? c3.GetType().Name : (c2 != null ? c2.GetType().Name : "—");

            sb.AppendLine(string.Format("  {0,-42} {1} pos={2} 碰撞={3} 子={4}",
                t.name, in2D ? "[2D]" : "[3D]", t.position.ToString("F1"), col, t.childCount));
        }

        Debug.Log(sb.ToString());
    }
}
