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

        // 玩家脚下是否真有映射（复刻 PlayerCenter.GroundCheck 的 3D→2D 判定）
        sb.AppendLine("--- 关键点位能否切 2D（脚下有 Import3D 才能切）---");
        foreach (string n in new[] { "Split_Left_Reality", "Conservatory_Tier_01", "Conservatory_Tier_02", "Step_Tier01_02" })
        {
            Transform t = all.Find(x => x.name == n && (w2 == null || !x.IsChildOf(w2)));
            if (t == null) continue;

            Collider c3 = t.GetComponent<Collider>();
            float topY = c3 != null ? c3.bounds.max.y : t.position.y;
            Vector3 probe = new Vector3(t.position.x, topY + 0.1f, t.position.z);

            RaycastHit hit;
            if (Physics.Raycast(probe + Vector3.up * 1.2f, Vector3.down, out hit, 4f, ~0, QueryTriggerInteraction.Ignore))
            {
                Import3D imp = hit.collider.GetComponent<Import3D>();
                sb.AppendLine(string.Format("  {0,-26} 脚下命中 {1,-24} Import3D={2}",
                    n, hit.collider.name,
                    imp == null ? "✗ 无（按 Q 会被拒）" : (imp.object3D != null ? "✓ → " + imp.object3D.name : "⚠ 空")));
            }
            else sb.AppendLine("  " + n + " 射线没打到地面");
        }

        Debug.Log(sb.ToString());
    }
}
