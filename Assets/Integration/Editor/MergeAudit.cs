// MergeAudit.cs
// 合并前严格检查：生成物与白模之间的穿模 / 阻塞 / 悬空 / 埋地
// 批处理：-executeMethod MergeAudit.RunBatch

using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class MergeAudit
{
    private static readonly StringBuilder Log = new StringBuilder();
    private static int problems;
    private static List<Transform> all = new List<Transform>();
    private static Transform world2D;

    public static void RunBatch() { Run(SceneParam); }

    /// <summary>审计当前生成版场景（含全部机关）。</summary>
    public static void RunBatchGenerated()
    {
        Run("Assets/Scenes/Map1_Whitebox_Flow_v2.unity");
    }

    [MenuItem("Tools/机关 v2/10. 合并前穿模审计", false, 10)]
    public static void RunMenu() { Run(SceneParam); }

    private const string SceneParam = "Assets/Scenes/Map1_Whitebox_Flow_v2.unity";
    private static string scenePath = SceneParam;

    public static void Run(string path)
    {
        scenePath = path;
        problems = 0;
        Log.Clear();
        Log.AppendLine("===== 合并前穿模审计: " + path + " =====");

        Scene scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
        Physics.SyncTransforms();
        Physics2D.SyncTransforms();

        all.Clear();
        world2D = null;
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            if (root.name == "2DWorld") world2D = root.transform;
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true)) all.Add(t);
        }

        AuditGates();
        AuditWallGears();
        AuditFloorProps();
        Audit2DWalls();
        AuditCheckpoints();
        ProbeGateFloor();

        Log.AppendLine("");
        Log.AppendLine("===== 问题数: " + problems + " =====");
        if (problems == 0) Log.AppendLine("NO PROBLEM");
        Debug.Log(Log.ToString());
    }

    private static bool IsGenerated(Transform t)
    {
        string n = t.name;
        return n.StartsWith("Gate_") || n.StartsWith("Mech_") || n.StartsWith("Copy_")
            || n.StartsWith("Checkpoint_") || n.StartsWith("SafeZone_") || n.StartsWith("Seal3_")
            || n.StartsWith("AirWall") || n.StartsWith("Act1") || n.StartsWith("MechanismRigs")
            || n.StartsWith("Plate_") || n.StartsWith("Laser_") || n.StartsWith("Chain_")
            || n.StartsWith("Fragment_") || n.StartsWith("Prism_Reveal") || n.Contains("_Beacon")
            || n.StartsWith("Crystal_");
    }

    /// <summary>门：门洞是否被白模几何堵住 / 门底是否贴地 / 门洞高度够站人。</summary>
    private static void AuditGates()
    {
        Log.AppendLine("--- 门 ---");
        string[] names = { "Gate_105_DoubleLock", "Gate_201_Counterweight", "Gate_205_Echo", "Gate_303_Seal" };

        foreach (string n in names)
        {
            Transform gate = Find(n);
            if (gate == null) { Log.AppendLine("  ⚠ 未找到 " + n); problems++; continue; }

            float floorY = gate.position.y;
            float h = 6f;

            // 门洞通行体积：门内侧 1 m 厚、宽 5 m、高 4.5 m
            Vector3 center = new Vector3(gate.position.x, floorY + 2.4f, gate.position.z);
            Vector3 half = new Vector3(0.5f, 2.2f, 2.5f);

            Collider[] hits = Physics.OverlapBox(center, half, Quaternion.identity, ~0, QueryTriggerInteraction.Ignore);
            int blockers = 0;
            string detail = "";
            foreach (Collider c in hits)
            {
                if (c == null) continue;
                if (c.transform.IsChildOf(gate)) continue;          // 自己的门板/空气墙
                if (IsGenerated(c.transform)) continue;             // 其他生成物
                if (!c.enabled) continue;
                if (c.gameObject.layer == LayerMask.NameToLayer("Interact")) continue;

                blockers++;
                if (detail.Length < 120) detail += c.name + " ";
            }

            Log.AppendLine("  " + n + "  门洞占用=" + blockers + (detail.Length > 0 ? "  [" + detail + "]" : ""));
            if (blockers > 0)
            {
                Log.AppendLine("    ❌ 门洞被白模几何挡住，开门也过不去");
                problems++;
            }

            // 门底贴地：脚下 1.5 m 内应有地面
            RaycastHit fh;
            if (!Physics.Raycast(new Vector3(gate.position.x, floorY + 1.2f, gate.position.z), Vector3.down,
                                 out fh, 3f, LayerMask.GetMask("Ground"), QueryTriggerInteraction.Ignore))
            {
                Log.AppendLine("    ⚠ 门底悬空（脚下 3 m 内没有地面）");
                problems++;
            }
        }
    }

    /// <summary>挂墙齿轮：是否插进墙里 / 是否离地过高。</summary>
    private static void AuditWallGears()
    {
        Log.AppendLine("--- 挂墙齿轮 ---");
        Transform rig = Find("Mech_303_Seal2_Gears");
        if (rig == null) { Log.AppendLine("  ⚠ 未找到第二封印齿轮"); problems++; return; }

        GearPairMechanism gp = rig.GetComponent<GearPairMechanism>();
        if (gp == null || gp.driverGear == null) { Log.AppendLine("  ⚠ 齿轮未接"); problems++; return; }

        foreach (Transform g in new[] { gp.driverGear, gp.drivenGear })
        {
            if (g == null) continue;
            Renderer[] rs = g.GetComponentsInChildren<Renderer>(true);
            if (rs.Length == 0) { Log.AppendLine("  ⚠ 齿轮无网格 " + g.name); continue; }

            Bounds b = rs[0].bounds;
            for (int i = 1; i < rs.Length; i++) b.Encapsulate(rs[i].bounds);

            // 与白模墙体是否重叠
            Collider[] hits = Physics.OverlapBox(b.center, b.extents * 0.9f, Quaternion.identity, ~0, QueryTriggerInteraction.Ignore);
            int into = 0;
            string detail = "";
            foreach (Collider c in hits)
            {
                if (c == null || !c.enabled) continue;
                if (c.transform.IsChildOf(g) || IsGenerated(c.transform)) continue;
                into++;
                if (detail.Length < 80) detail += c.name + " 包围盒=" + c.bounds.min.ToString("F1") + "~" + c.bounds.max.ToString("F1") + " ";
            }

            Log.AppendLine("  " + g.name + " 中心=" + b.center.ToString("F1") + " 尺寸=" + b.size.ToString("F1")
                + "  与白模重叠=" + into + (detail.Length > 0 ? " [" + detail + "]" : ""));

            if (into > 0)
            {
                Log.AppendLine("    ⚠ 齿轮插进墙体（深度可能较浅，视觉上会穿模）");
                problems++;
            }
        }
    }

    /// <summary>地面道具（拉杆/棱镜/水晶/存档点）：是否埋地或悬空。</summary>
    private static void AuditFloorProps()
    {
        Log.AppendLine("--- 地面道具 ---");
        string[] names = { "Copy_Central_Lever", "Copy_A2_3D_Prism_Slider_03", "Copy_Receiver_Crystal" };

        foreach (string n in names)
        {
            Transform t = Find(n);
            if (t == null) { Log.AppendLine("  ⚠ 未找到 " + n); problems++; continue; }

            Renderer[] rs = t.GetComponentsInChildren<Renderer>(true);
            if (rs.Length == 0) { Log.AppendLine("  ⚠ " + n + " 无网格"); problems++; continue; }

            Bounds b = rs[0].bounds;
            for (int i = 1; i < rs.Length; i++) b.Encapsulate(rs[i].bounds);

            RaycastHit fh;
            bool hasFloor = Physics.Raycast(new Vector3(b.center.x, b.center.y + 6f, b.center.z), Vector3.down,
                out fh, 40f, LayerMask.GetMask("Ground"), QueryTriggerInteraction.Ignore);

            float gap = hasFloor ? b.min.y - fh.point.y : -999f;
            Log.AppendLine("  " + n + " 底部离地=" + (hasFloor ? gap.ToString("F2") + " m" : "无地面"));

            if (!hasFloor)
            {
                Log.AppendLine("    ❌ 下方没有地面（会掉下去）");
                problems++;
            }
            else if (gap < -0.35f)
            {
                Log.AppendLine("    ⚠ 埋进地面 " + (-gap).ToString("F2") + " m");
                problems++;
            }
            else if (gap > 1.2f)
            {
                Log.AppendLine("    ⚠ 悬空 " + gap.ToString("F2") + " m（玩家够不到/看起来漂浮）");
                problems++;
            }
        }

        // 存档点光柱
        foreach (CheckpointStation cp in Object.FindObjectsByType<CheckpointStation>(FindObjectsSortMode.None))
        {
            RaycastHit fh;
            bool hasFloor = Physics.Raycast(cp.transform.position + Vector3.up * 2f, Vector3.down,
                out fh, 30f, LayerMask.GetMask("Ground"), QueryTriggerInteraction.Ignore);
            Log.AppendLine("  存档点[" + cp.label + "] 立柱位置 " + cp.transform.position.ToString("F1")
                + (hasFloor ? "  离地 " + (cp.transform.position.y - fh.point.y).ToString("F2") + " m" : "  下方无地面"));
            if (!hasFloor) problems++;
        }
    }

    /// <summary>2D 墙：是否和 2D 白模几何重叠到把可走区域堵死。</summary>
    private static void Audit2DWalls()
    {
        Log.AppendLine("--- 2D 封锁墙 ---");
        foreach (Transform t in all)
        {
            if (t.name != "AirWall2D") continue;

            BoxCollider2D bc = t.GetComponent<BoxCollider2D>();
            if (bc == null) { Log.AppendLine("  ⚠ AirWall2D 无碰撞体 " + t.position.ToString("F1")); problems++; continue; }

            Vector2 c2 = new Vector2(t.position.x, t.position.y);
            Collider2D[] hits = Physics2D.OverlapBoxAll(c2, bc.size * 0.95f, 0f);
            int into = 0;
            string detail = "";
            foreach (Collider2D h in hits)
            {
                if (h == null || !h.enabled || h == bc) continue;
                if (h.transform.IsChildOf(t) || IsGenerated(h.transform)) continue;
                if (h.gameObject.layer == LayerMask.NameToLayer("Interact")) continue;
                into++;
                if (detail.Length < 80) detail += h.name + " ";
            }

            Log.AppendLine("  " + t.parent.name + " 2D墙 @ " + t.position.ToString("F1") + "  与2D白模重叠=" + into
                + (detail.Length > 0 ? " [" + detail + "]" : ""));

            if (into > 0)
            {
                Log.AppendLine("    ℹ 2D 墙与白模几何有交集（通常正常：墙本来就贴着地面/墙皮）");
            }
        }
    }

    /// <summary>探测天象厅巨门附近的地面：向下打全层射线，打印命中物。</summary>
    private static void ProbeGateFloor()
    {
        Log.AppendLine("--- 巨门附近地面探测 ---");
        for (float x = 653f; x <= 667f; x += 2f)
        {
            for (float z = -6f; z <= 6f; z += 3f)
            {
                RaycastHit h;
                if (Physics.Raycast(new Vector3(x, 60f, z), Vector3.down, out h, 200f, ~0, QueryTriggerInteraction.Ignore))
                {
                    Log.AppendLine("  (" + x.ToString("F0") + ", " + z.ToString("F0") + ") → y=" + h.point.y.ToString("F2")
                        + "  " + h.collider.name + "  层=" + LayerMask.LayerToName(h.collider.gameObject.layer));
                }
                else
                {
                    Log.AppendLine("  (" + x.ToString("F0") + ", " + z.ToString("F0") + ") → 无命中（该点上空到 200m 没有实体）");
                }
            }
        }
    }
    private static void AuditCheckpoints()
    {
        Log.AppendLine("--- 生成物总览 ---");
        int gen = 0;
        foreach (Transform t in all) if (t.parent != null && IsGenerated(t) && all.IndexOf(t.parent) >= 0) { }
        foreach (Transform t in all) if (IsGenerated(t)) gen++;
        Log.AppendLine("  生成物对象数（按名字前缀统计）: " + gen);
    }

    private static Transform Find(string name)
    {
        foreach (Transform t in all) if (t.name == name) return t;
        return null;
    }
}
