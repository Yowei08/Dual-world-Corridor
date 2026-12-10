// GuardBypassAudit.cs
// 验证"切 2D 绕到盾巡卫背后"这条路是否走得通：
//   - 3D：守卫（X=328, Z=-5.8）前后有没有地面
//   - 2D：同 X 处有没有 2D 地面，且有没有 Import3D 能切回 3D
// 批处理：-executeMethod GuardBypassAudit.RunBatch

using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class GuardBypassAudit
{
    private const string ScenePath = "Assets/Scenes/Map1_Whitebox_Flow_v2_第一幕机关版.unity";

    [MenuItem("Tools/机关 v2/2. 盾巡卫绕背路线体检", false, 2)]
    public static void RunMenu() { Run(); }

    public static void RunBatch() { Run(); }

    public static void Run()
    {
        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        Physics.SyncTransforms();
        Physics2D.SyncTransforms();

        LayerMask ground2D = LayerMask.GetMask("Ground");

        StringBuilder sb = new StringBuilder();
        sb.AppendLine("===== 盾巡卫绕背路线体检（守卫在 X=328, Z=-5.8）=====");
        sb.AppendLine(" X     3D 地面(俯视 Z=-5.8)            2D 地面 / 能否切回 3D");
        sb.AppendLine("------------------------------------------------------------------");

        for (float x = 320f; x <= 340f; x += 2f)
        {
            // 3D
            RaycastHit h3;
            string s3 = "无";
            if (Physics.Raycast(new Vector3(x, 30f, -5.8f), Vector3.down, out h3, 80f, ~0, QueryTriggerInteraction.Ignore))
                s3 = h3.collider.name + "(y=" + h3.point.y.ToString("F2") + ")";

            // 2D
            RaycastHit2D h2 = Physics2D.Raycast(new Vector2(x, 14f), Vector2.down, 30f, ground2D);
            string s2 = "无";
            if (h2.collider != null)
            {
                Import3D link = h2.collider.GetComponent<Import3D>();
                s2 = h2.collider.name + "(y=" + h2.point.y.ToString("F2") + ")"
                     + " " + (link == null ? "✗无映射" : (link.object3D != null ? "→" + link.object3D.name : "⚠映射空"));
            }

            sb.AppendLine(string.Format("  {0,4:F0}  {1,-34} {2}", x, s3, s2));
        }

        Debug.Log(sb.ToString());
    }
}
