// Act1MappingAudit.cs
// 查两件事：
//   1) 第一幕各 3D 平台有没有 Import3D 映射（Yowei 的 3D→2D 切换要求"脚下有映射"，否则按 Q 被拒）
//   2) Split_mid_cross_2 这类"疑似挡路物"的真实包围盒（判断是头顶横梁还是实心墙）
// 菜单：Tools / 机关 v2 / 7. 第一幕映射体检
// 批处理：-executeMethod Act1MappingAudit.RunBatch

using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class Act1MappingAudit
{
    private const string ScenePath = "Assets/Scenes/Map1_Whitebox_Flow_v2_第一幕机关版.unity";

    private static readonly string[] Platforms =
    {
        "Reception_Entry", "Carpet_Approach", "Carpet_Landing", "Transept_Plaza", "Split_Approach",
        "Split_Left_Reality", "Split_Right_Reality", "Split_mid_cross_2", "Split_Far_Landing",
        "Conservatory_Tier_01", "Conservatory_Tier_02", "Conservatory_Tier_03", "Conservatory_Ramp_02",
        "Step_Tier01_02", "Step_Tier02_03", "Split_Connector_Past_2D",
    };

    [MenuItem("Tools/机关 v2/7. 第一幕映射体检", false, 7)]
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
        sb.AppendLine("===== 第一幕映射体检 =====");

        foreach (string n in Platforms)
        {
            bool found = false;
            foreach (Transform t in all)
            {
                if (t.name != n) continue;
                bool in2D = w2 != null && t.IsChildOf(w2);
                found = true;

                Collider c3 = t.GetComponent<Collider>();
                Collider2D c2 = t.GetComponent<Collider2D>();
                Bounds b = c3 != null ? c3.bounds : (c2 != null ? (Bounds)c2.bounds : new Bounds(t.position, Vector3.zero));

                Import3D imp = t.GetComponent<Import3D>();
                string map = imp == null ? "✗ 无映射"
                    : (imp.object3D == null ? "⚠ 映射为空" : "✓ → " + imp.object3D.name);

                sb.AppendLine(string.Format("  {0,-26} {1}  Y[{2:F2},{3:F2}] 层{4}  {5}",
                    n, in2D ? "[2D]" : "[3D]", b.min.y, b.max.y,
                    LayerMask.LayerToName(t.gameObject.layer), in2D ? "-" : map));
            }
            if (!found) sb.AppendLine("  " + n + " 不存在");
        }

        // 复刻 PlayerCenter 的真实切换判定（3D→2D 与 2D→3D 各一套），逐点检查
        sb.AppendLine("--- 切换判定复刻（3D→2D：脚下2D地面 + 无2D墙；2D→3D：脚下2D地面必须有 Import3D）---");
        LayerMask ground = LayerMask.GetMask("Ground");
        LayerMask wall = LayerMask.GetMask("Wall");

        Vector2[] spots =
        {
            new Vector2(117f, 4.9f),      // 拉杆/齿轮
            new Vector2(155.33f, 4.9f),   // 左断桥尽头（用户卡住的位置）
            new Vector2(170f, 4.9f),      // 我补的连接桥中段
            new Vector2(190f, 4.9f),      // 连接桥近右桥
            new Vector2(200f, 4.9f),      // Tier_01
            new Vector2(205.75f, 5.5f),   // 台阶 A
        };

        foreach (Vector2 pos in spots)
        {
            RaycastHit2D hit = Physics2D.Raycast(pos, Vector2.down, 200f, ground);
            bool wallBlocked = Physics2D.OverlapBox(pos, new Vector2(0.2f, 0.2f), 0f, wall) != null;
            string groundName = hit.collider != null ? hit.collider.name : "无";
            Import3D link = hit.collider != null ? hit.collider.GetComponent<Import3D>() : null;
            string linkInfo = hit.collider == null ? "-" : (link == null ? "✗无" : (link.object3D != null ? "✓→" + link.object3D.name : "⚠空"));

            sb.AppendLine(string.Format("  ({0:F1}, {1:F2})  3D→2D: 2D地面={2,-24} 2D墙={3}   |   2D→3D 映射={4}",
                pos.x, pos.y, groundName, wallBlocked ? "⚠有" : "无", linkInfo));
        }

        Debug.Log(sb.ToString());
    }
}
