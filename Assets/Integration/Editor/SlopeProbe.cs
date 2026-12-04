using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class SlopeProbe
{
    public static void RunBatch()
    {
        Scene s = EditorSceneManager.OpenScene("Assets/Scenes/Map1_Whitebox_Flow_v2.unity", OpenSceneMode.Single);
        Physics.SyncTransforms();
        Transform w2 = null;
        foreach (GameObject r in s.GetRootGameObjects()) if (r.name == "2DWorld") w2 = r.transform;

        StringBuilder sb = new StringBuilder();
        sb.AppendLine("===== 2.01 区域 3D 锚点（X 235~268, Y 5~16）=====");
        foreach (GameObject r in s.GetRootGameObjects())
            foreach (Transform t in r.GetComponentsInChildren<Transform>(true))
            {
                if (w2 != null && t.IsChildOf(w2)) continue;
                if (t.position.x < 235f || t.position.x > 268f) continue;
                if (t.position.y < 5f || t.position.y > 16f) continue;
                if (t.name.StartsWith("Art_") || t.name == "Art_Visual") continue;
                Collider c = t.GetComponent<Collider>();
                Renderer[] rs = t.GetComponentsInChildren<Renderer>(true);
                if (c == null && rs.Length == 0) continue;
                sb.AppendLine(string.Format("  {0,-40} pos={1} 碰撞={2} 网格={3}",
                    t.name, t.position.ToString("F1"),
                    c != null ? c.GetType().Name + (c.enabled ? "" : "(关)") : "—", rs.Length));
            }

        sb.AppendLine("===== 陡坡/斜坡方向的射线探测（从链子正下方向外）=====");
        Vector3 chainPos = new Vector3(245.8f, 14.3f, 7.0f);
        for (float dx = -6f; dx <= 6f; dx += 2f)
        {
            for (float dz = -6f; dz <= 6f; dz += 3f)
            {
                RaycastHit h;
                Vector3 from = new Vector3(chainPos.x + dx, 30f, chainPos.z + dz);
                if (Physics.Raycast(from, Vector3.down, out h, 60f, ~0, QueryTriggerInteraction.Ignore))
                    sb.AppendLine(string.Format("  ({0:F0},{1:F0}) → 地面 y={2:F2}  {3}",
                        chainPos.x + dx, chainPos.z + dz, h.point.y, h.collider.name));
            }
        }

        Debug.Log(sb.ToString());
    }
}
