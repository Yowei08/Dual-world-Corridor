// DoorwayAudit.cs
// 查 2.01 门口（X≈252）到底有哪些碰撞体在挡路，以及压板触发区与配重静止时的重叠情况。
// 批处理：-executeMethod DoorwayAudit.RunBatch

using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class DoorwayAudit
{
    private const string ScenePath = "Assets/Scenes/Map1_Whitebox_Flow_v2_第一幕机关版.unity";

    [MenuItem("Tools/机关 v2/3. 门口碰撞体检", false, 3)]
    public static void RunMenu() { Run(); }

    public static void RunBatch() { Run(); }

    public static void Run()
    {
        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        Physics.SyncTransforms();

        StringBuilder sb = new StringBuilder();
        sb.AppendLine("===== 2.01 门口碰撞体检 =====");

        for (float x = 248f; x <= 258f; x += 2f)
        {
            sb.AppendLine("--- X = " + x + "（门口竖直切片，Y 4~12，Z -8~8）---");
            Collider[] hits = Physics.OverlapBox(new Vector3(x, 8f, 0f), new Vector3(0.6f, 4f, 8f),
                Quaternion.identity, ~0, QueryTriggerInteraction.Collide);

            if (hits.Length == 0) sb.AppendLine("   空（可通行）");
            foreach (Collider c in hits)
            {
                sb.AppendLine(string.Format("   {0,-38} layer={1,-8} trigger={2} bounds=Y[{3:F1},{4:F1}] Z[{5:F1},{6:F1}]",
                    c.name, LayerMask.LayerToName(c.gameObject.layer), c.isTrigger,
                    c.bounds.min.y, c.bounds.max.y, c.bounds.min.z, c.bounds.max.z));
            }
        }

        // 压板与配重静止时的重叠检查
        sb.AppendLine("--- 压板触发区 vs 配重静止位置 ---");
        GameObject plate = GameObject.Find("Plate_201_UnderWeight");
        GameObject floor = GameObject.Find("Plate_201_CatchFloor");
        GameObject weight = GameObject.Find("Counterweight");

        if (plate != null && floor != null && weight != null)
        {
            BoxCollider pc = plate.GetComponent<BoxCollider>();
            Collider fc = floor.GetComponent<Collider>();
            BoxCollider wc = weight.GetComponent<BoxCollider>();

            float floorTop = fc != null ? fc.bounds.max.y : floor.transform.position.y;
            float halfH = wc != null ? wc.bounds.extents.y : 1.8f;
            float restCenter = floorTop + halfH;

            sb.AppendLine("   场地顶面 y=" + floorTop.ToString("F2"));
            sb.AppendLine("   配重静止中心 y=" + restCenter.ToString("F2") + "（半高 " + halfH.ToString("F2") + "）");
            if (pc != null)
            {
                sb.AppendLine("   压板触发区 Y[" + pc.bounds.min.y.ToString("F2") + ", " + pc.bounds.max.y.ToString("F2")
                    + "] Z[" + pc.bounds.min.z.ToString("F2") + ", " + pc.bounds.max.z.ToString("F2") + "]");
                bool overlapY = restCenter + halfH > pc.bounds.min.y && restCenter - halfH < pc.bounds.max.y;
                sb.AppendLine("   竖直重叠: " + (overlapY ? "✅ 有" : "❌ 无"));
            }
        }
        else sb.AppendLine("   找不到 Plate_201_UnderWeight / CatchFloor / Counterweight");

        // 门口到斜坡的高度剖面
        sb.AppendLine("--- X 250~266 地面剖面（Z=0）---");
        float prev = float.NaN;
        for (float x = 250f; x <= 266f; x += 1f)
        {
            RaycastHit h;
            if (Physics.Raycast(new Vector3(x, 30f, 0f), Vector3.down, out h, 80f, ~0, QueryTriggerInteraction.Ignore))
            {
                string delta = float.IsNaN(prev) ? "" : (" Δ=" + (h.point.y - prev).ToString("+0.00;-0.00"));
                sb.AppendLine(string.Format("   x={0:F0} y={1:F2}  {2}{3}", x, h.point.y, h.collider.name, delta));
                prev = h.point.y;
            }
            else sb.AppendLine("   x=" + x.ToString("F0") + " 空");
        }

        Debug.Log(sb.ToString());
    }
}
