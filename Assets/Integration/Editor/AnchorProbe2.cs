using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class AnchorProbe2
{
    public static void RunBatch()
    {
        Scene s = EditorSceneManager.OpenScene("Assets/Scenes/Map1_Whitebox_Flow_v2.unity", OpenSceneMode.Single);
        Physics.SyncTransforms();
        Transform w2 = null;
        foreach (GameObject r in s.GetRootGameObjects()) if (r.name == "2DWorld") w2 = r.transform;

        StringBuilder sb = new StringBuilder();

        sb.AppendLine("===== Fragment_01 状态 =====");
        foreach (GameObject r in s.GetRootGameObjects())
            foreach (Transform t in r.GetComponentsInChildren<Transform>(true))
                if (t.name == "Fragment_01")
                {
                    bool in2D = w2 != null && t.IsChildOf(w2);
                    Renderer[] rs = t.GetComponentsInChildren<Renderer>(true);
                    int enabledRs = 0; foreach (var x in rs) if (x.enabled) enabledRs++;
                    sb.AppendLine(string.Format("  [1D] {0} pos={1} activeSelf={2} 网格={3}/启用={4} 层={5}",
                        in2D ? "[2D]" : "[3D]", t.position.ToString("F1"), t.gameObject.activeSelf,
                        rs.Length, enabledRs, LayerMask.LayerToName(t.gameObject.layer)));
                }

        sb.AppendLine("===== 2.01 砍链关 X 235~265 =====");
        foreach (GameObject r in s.GetRootGameObjects())
            foreach (Transform t in r.GetComponentsInChildren<Transform>(true))
            {
                if (t.position.x < 235f || t.position.x > 265f) continue;
                if (t.name.StartsWith("Art_") || t.name == "Art_Visual") continue;
                bool in2D = w2 != null && t.IsChildOf(w2);
                Collider c3 = t.GetComponent<Collider>();
                Collider2D c2 = t.GetComponent<Collider2D>();
                Renderer[] rs = t.GetComponentsInChildren<Renderer>(true);
                if (c3 == null && c2 == null && rs.Length == 0) continue;
                sb.AppendLine(string.Format("  {0,-38} {1} pos={2} active={3} 碰撞={4} 网格={5}",
                    t.name, in2D ? "[2D]" : "[3D]", t.position.ToString("F1"), t.gameObject.activeSelf,
                    c3 != null ? c3.GetType().Name : (c2 != null ? c2.GetType().Name : "—"), rs.Length));
            }

        Debug.Log(sb.ToString());
    }
}
