using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class GateProbe
{
    public static void RunBatch()
    {
        Scene s = EditorSceneManager.OpenScene("Assets/Scenes/Map1_Whitebox_Flow_v2.unity", OpenSceneMode.Single);
        Physics.SyncTransforms();
        StringBuilder sb = new StringBuilder();

        sb.AppendLine("===== 所有 MechanismGate =====");
        foreach (var mg in Object.FindObjectsByType<MechanismGate>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            string p1 = "null", p2 = "null", c1 = "无", c2 = "无";
            if (mg.doorPanel != null)
            {
                p1 = mg.doorPanel.name + " @ " + mg.doorPanel.position.ToString("F1");
                var cs = mg.doorPanel.GetComponentsInChildren<Collider>(true);
                c1 = cs.Length == 0 ? "无碰撞体!" : cs.Length + "个 " + cs[0].GetType().Name
                    + " 尺寸" + cs[0].bounds.size.ToString("F1");
            }
            if (mg.doorPanel2D != null)
            {
                p2 = mg.doorPanel2D.name + " @ " + mg.doorPanel2D.position.ToString("F1");
                var cs2 = mg.doorPanel2D.GetComponentsInChildren<Collider2D>(true);
                c2 = cs2.Length == 0 ? "无2D碰撞体!" : cs2.Length + "个 " + cs2[0].GetType().Name
                    + " 尺寸" + cs2[0].bounds.size.ToString("F1");
            }
            sb.AppendLine("  " + mg.name + " openOffset=" + mg.openOffset.ToString("F1")
                + " disableCol=" + mg.disableCollidersOnOpen);
            sb.AppendLine("      3D扇: " + p1 + "  碰撞: " + c1);
            sb.AppendLine("      2D扇: " + p2 + "  碰撞: " + c2);
        }

        sb.AppendLine("===== 残留空气墙检查 =====");
        int air = 0;
        foreach (GameObject r in s.GetRootGameObjects())
            foreach (Transform t in r.GetComponentsInChildren<Transform>(true))
                if (t.name.Contains("AirWall")) { air++; sb.AppendLine("  " + t.name + " @ " + t.position.ToString("F1")); }
        sb.AppendLine("  空气墙数量: " + air);

        Debug.Log(sb.ToString());
    }
}
