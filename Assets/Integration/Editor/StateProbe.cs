using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class StateProbe
{
    public static void RunBatch()
    {
        Scene s = EditorSceneManager.OpenScene("Assets/Scenes/Map1_Whitebox_Flow_v2.unity", OpenSceneMode.Single);
        Physics.SyncTransforms();
        Physics2D.SyncTransforms();
        Transform w2 = null;
        foreach (GameObject r in s.GetRootGameObjects()) if (r.name == "2DWorld") w2 = r.transform;

        StringBuilder sb = new StringBuilder();

        Dump(sb, "Fragment_01", w2, true);
        Dump(sb, "Counterweight", w2, true);
        Dump(sb, "Weight_Pressure_Plate", w2, true);

        Debug.Log(sb.ToString());
    }

    private static void Dump(StringBuilder sb, string name, Transform w2, bool verbose)
    {
        sb.AppendLine("===== " + name + " =====");
        foreach (GameObject r in SceneManager.GetActiveScene().GetRootGameObjects())
            foreach (Transform t in r.GetComponentsInChildren<Transform>(true))
            {
                if (t.name != name) continue;
                bool in2D = w2 != null && t.IsChildOf(w2);
                sb.AppendLine(string.Format("  {0} pos={1} activeSelf={2} activeInHierarchy={3}",
                    in2D ? "[2D]" : "[3D]", t.position.ToString("F1"), t.gameObject.activeSelf, t.gameObject.activeInHierarchy));

                // 父链 active 状态
                string chain = "";
                Transform p = t.parent;
                while (p != null) { chain += p.name + "(active=" + p.gameObject.activeSelf + ") <- "; p = p.parent; }
                sb.AppendLine("     父链: " + (chain.Length == 0 ? "root" : chain));

                Renderer[] rs = t.GetComponentsInChildren<Renderer>(true);
                int on = 0; Bounds b = new Bounds(t.position, Vector3.zero); bool first = true;
                foreach (var r2 in rs)
                {
                    if (r2.enabled) on++;
                    if (first) { b = r2.bounds; first = false; } else b.Encapsulate(r2.bounds);
                }
                sb.AppendLine(string.Format("     渲染器 {0} 个（启用 {1}）  包围盒 中心={2} 尺寸={3}",
                    rs.Length, on, b.center.ToString("F2"), b.size.ToString("F2")));
                foreach (var r2 in rs)
                    sb.AppendLine("       - " + r2.name + " enabled=" + r2.enabled + " bounds=" + r2.bounds.size.ToString("F2")
                        + " mat=" + (r2.sharedMaterial != null ? r2.sharedMaterial.name : "null"));
                sb.AppendLine("     层=" + LayerMask.LayerToName(t.gameObject.layer) + " tag=" + t.tag);
            }
    }
}
