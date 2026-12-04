using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class SealGateProbe
{
    public static void RunBatch()
    {
        Scene s = EditorSceneManager.OpenScene("Assets/Scenes/Map1_Whitebox_Flow_v2.unity", OpenSceneMode.Single);
        Physics.SyncTransforms();
        Transform w2 = null;
        foreach (GameObject r in s.GetRootGameObjects()) if (r.name == "2DWorld") w2 = r.transform;

        StringBuilder sb = new StringBuilder();
        sb.AppendLine("===== 3.03 门区域 X 650~670 =====");
        foreach (GameObject r in s.GetRootGameObjects())
            foreach (Transform t in r.GetComponentsInChildren<Transform>(true))
            {
                if (t.position.x < 650f || t.position.x > 670f) continue;
                if (t.name.StartsWith("Art_")) continue;
                Renderer[] rs = t.GetComponentsInChildren<Renderer>(true);
                if (rs.Length == 0) continue;
                Bounds b = rs[0].bounds;
                for (int i = 1; i < rs.Length; i++) b.Encapsulate(rs[i].bounds);
                bool in2D = w2 != null && t.IsChildOf(w2);
                Collider c = t.GetComponent<Collider>();
                sb.AppendLine(string.Format("  {0,-40} {1} pos={2} 尺寸={3} 碰撞={4}",
                    t.name, in2D ? "[2D]" : "[3D]", t.position.ToString("F1"),
                    b.size.ToString("F1"), c != null ? c.GetType().Name : "—"));
            }
        Debug.Log(sb.ToString());
    }
}
