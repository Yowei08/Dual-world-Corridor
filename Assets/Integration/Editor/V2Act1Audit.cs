// V2Act1Audit.cs
// 第一展厅体检：把 1.01~1.06 用到的锚点，在 v2 场景里的真实世界坐标、渲染体、碰撞体、
// 以及"门下方真正的地面高度"打印出来，用于精确修机关，而不是靠猜。
//
// 菜单：Tools / 机关 v2 / 9. 第一幕体检
// 批处理：-executeMethod V2Act1Audit.RunBatch

using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class V2Act1Audit
{
    private const string ScenePath = "Assets/Scenes/Map1_Whitebox_Flow_v2.unity";

    private static readonly string[] Act1Anchors =
    {
        // 1.01 / 1.02 红毯
        "Start_Act01", "Reception_Entry", "Carpet_Approach", "Carpet_Bridge_Past", "Carpet_Landing",
        // 1.03 树木
        "Watering_Can", "Sprout_And_Stump", "Past_Glass_Barrier", "Living_Tree_Ramp_Reality", "Tree_Bridge_Landing",
        // 1.04 守卫
        "Sentinel_A", "Sentinel_B", "Cover_Block_Left",
        // 1.05 齿轮 / 门
        "Central_Lever", "Gear_Left", "Gear_Right", "Double_Lock_Gate_Lintel", "Double_Lock_Gate_Frame",
        // 1.06 断桥 / 碎片
        "Split_Left_Reality", "Split_Right_Reality", "Split_Straight_Past", "Split_Far_Landing",
        "Fragment_01", "Conservatory_Tier_01",
        // 运行时
        "Player3D", "Player2D", "2DWorld", "3DWorld",
    };

    [MenuItem("Tools/机关 v2/9. 第一幕体检", false, 9)]
    public static void RunMenu() { Run(); }

    public static void RunBatch() { Run(); }

    public static void Run()
    {
        Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);

        Transform w3 = null, w2 = null;
        List<Transform> all = new List<Transform>();
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            if (root.name == "3DWorld") w3 = root.transform;
            if (root.name == "2DWorld") w2 = root.transform;
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true)) all.Add(t);
        }

        StringBuilder sb = new StringBuilder();
        sb.AppendLine("===== 第一展厅体检 =====");
        sb.AppendLine("3DWorld=" + (w3 != null ? w3.position.ToString("F1") : "缺失")
            + "  2DWorld=" + (w2 != null ? w2.position.ToString("F1") : "缺失"));

        foreach (string name in Act1Anchors)
        {
            List<Transform> hits = all.FindAll(t => t.name == name);
            if (hits.Count == 0) { sb.AppendLine("  ✗ " + name + " 不存在"); continue; }

            foreach (Transform t in hits)
            {
                bool in2D = w2 != null && t.IsChildOf(w2);
                Renderer r = t.GetComponent<Renderer>();
                Collider c3 = t.GetComponent<Collider>();
                Collider2D c2 = t.GetComponent<Collider2D>();
                sb.AppendLine(string.Format("  {0,-30} {1}  pos={2}  父={3}  active={4}  renderer={5} collider3D={6} collider2D={7}",
                    name,
                    in2D ? "[2D]" : "[3D]",
                    t.position.ToString("F2"),
                    t.parent != null ? t.parent.name : "root",
                    t.gameObject.activeInHierarchy,
                    r != null ? "有" : "—",
                    c3 != null ? c3.GetType().Name : "—",
                    c2 != null ? c2.GetType().Name : "—"));
            }
        }

        // 每扇门下方真正的地面高度
        sb.AppendLine("--- 门下方地面探测（从 lintel 往下打射线）---");
        foreach (string gateName in new[] { "Double_Lock_Gate_Lintel", "Counterweight_Gate_Lintel", "Echo_Double_Lock_Lintel" })
        {
            Transform lintel = all.Find(t => t.name == gateName && (w2 == null || !t.IsChildOf(w2)));
            if (lintel == null) { sb.AppendLine("  " + gateName + " 缺失"); continue; }

            float groundY = float.NaN;
            RaycastHit hit;
            if (Physics.Raycast(lintel.position + Vector3.up * 2f, Vector3.down, out hit, 80f, ~0, QueryTriggerInteraction.Ignore))
            {
                groundY = hit.point.y;
                sb.AppendLine(string.Format("  {0,-32} lintel={1}  地面 y={2:F2}（命中 {3}）",
                    gateName, lintel.position.ToString("F1"), groundY, hit.collider.name));
            }
            else sb.AppendLine("  " + gateName + " 下方没有地面");
        }

        // 跳跃段：断桥 / 温室跳台的真实高差与跨度
        sb.AppendLine("--- 跳跃段几何（判断是否能跳过）---");
        float jumpH = 1.6f;   // PlayerBlackboard.jumpHeight 的默认值（玩家组件里是 private，这里用默认口径）

        foreach (string n in new[] { "Split_Left_Reality", "Split_Right_Reality", "Split_Straight_Past", "Split_Far_Landing",
                                     "Conservatory_Tier_01", "Conservatory_Tier_02", "Conservatory_Tier_03" })
        {
            foreach (Transform t in all)
            {
                if (t.name != n) continue;
                bool in2D = w2 != null && t.IsChildOf(w2);
                Bounds b = new Bounds(t.position, Vector3.zero);
                bool has = false;
                foreach (Renderer r in t.GetComponentsInChildren<Renderer>(true))
                {
                    if (!has) { b = r.bounds; has = true; }
                    else b.Encapsulate(r.bounds);
                }
                float groundY = float.NaN;
                RaycastHit gh;
                if (Physics.Raycast(new Vector3(t.position.x, t.position.y + 30f, t.position.z), Vector3.down, out gh, 120f, ~0, QueryTriggerInteraction.Ignore))
                    groundY = gh.point.y;

                sb.AppendLine(string.Format("  {0,-26} {1}  顶面 y={2:F2}  地面 y={3:F2}  高差={4:F2}  X 范围 [{5:F1}, {6:F1}]",
                    n, in2D ? "[2D]" : "[3D]",
                    has ? b.max.y : t.position.y, groundY,
                    (has ? b.max.y : t.position.y) - groundY,
                    has ? b.min.x : t.position.x, has ? b.max.x : t.position.x));
            }
        }
        sb.AppendLine("  玩家跳跃高度 jumpHeight = " + jumpH.ToString("F2") + " m（超过这个高差就跳不上去）");

        Debug.Log(sb.ToString());
    }
}
