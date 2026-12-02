// AnchorProbe.cs —— 只读：列出指定 X 区间的锚点
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class AnchorProbe
{
    public static void RunBatch()
    {
        Scene s = EditorSceneManager.OpenScene("Assets/Scenes/Map1_Whitebox_Flow_v2.unity", OpenSceneMode.Single);
        Physics.SyncTransforms();
        Transform w2 = null;
        foreach (GameObject r in s.GetRootGameObjects()) if (r.name == "2DWorld") w2 = r.transform;

        StringBuilder sb = new StringBuilder();
        sb.AppendLine("===== 锚点探针 X 130~240 =====");
        foreach (GameObject r in s.GetRootGameObjects())
        {
            foreach (Transform t in r.GetComponentsInChildren<Transform>(true))
            {
                if (t.position.x < 130f || t.position.x > 240f) continue;
                if (t.name == "Art_Sanctum_Stone_Surface") continue;
                bool in2D = w2 != null && t.IsChildOf(w2);
                Collider c3 = t.GetComponent<Collider>();
                Collider2D c2 = t.GetComponent<Collider2D>();
                Renderer[] rs = t.GetComponentsInChildren<Renderer>(true);
                if (c3 == null && c2 == null && rs.Length == 0) continue;
                sb.AppendLine(string.Format("  {0,-40} {1} pos=({2}) 碰撞={3} 网格={4}",
                    t.name, in2D ? "[2D]" : "[3D]", t.position.ToString("F1"),
                    c3 != null ? c3.GetType().Name : (c2 != null ? c2.GetType().Name : "—"), rs.Length));
            }
        }
        Debug.Log(sb.ToString());
    }
}
