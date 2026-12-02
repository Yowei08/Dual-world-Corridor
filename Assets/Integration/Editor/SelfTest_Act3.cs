// SelfTest_Act3.cs
// 无头自检：验证第三展厅/存档/门/齿轮等接线是否符合预期
// 批处理：-executeMethod SelfTest_Act3.RunBatch

using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.SceneManagement;

public static class SelfTest_Act3
{
    private const string ScenePath = "Assets/Scenes/Map1_Whitebox_Flow_v2.unity";

    private static int pass;
    private static int fail;
    private static readonly StringBuilder Log = new StringBuilder();

    [MenuItem("Tools/机关 v2/9. 无头自检", false, 9)]
    public static void RunMenu() { Run(); }

    public static void RunBatch() { Run(); }

    private static void Check(bool ok, string what, string detail = "")
    {
        if (ok) { pass++; Log.AppendLine("  ✅ " + what + (detail.Length > 0 ? "  " + detail : "")); }
        else { fail++; Log.AppendLine("  ❌ " + what + (detail.Length > 0 ? "  " + detail : "")); }
    }

    public static void Run()
    {
        pass = 0;
        fail = 0;
        Log.Clear();

        Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        Physics.SyncTransforms();
        Physics2D.SyncTransforms();

        Log.AppendLine("===== 无头自检 =====");

        // ── 1) 四道门 + 2D 墙面 ──
        Log.AppendLine("--- 门 / 2D 封锁 ---");
        string[] gateNames = { "Gate_105_DoubleLock", "Gate_201_Counterweight", "Gate_205_Echo", "Gate_303_Seal" };
        foreach (string gn in gateNames)
        {
            GameObject gate = FindByName(gn);
            Check(gate != null, gn + " 存在");
            if (gate == null) continue;

            MechanismGate mg = gate.GetComponent<MechanismGate>();
            Check(mg != null, gn + " 有 MechanismGate");

            Transform air2D = gate.transform.Find("AirWall2D");
            Check(air2D != null, gn + " 有 AirWall2D");
            if (air2D != null)
            {
                BoxCollider2D bc2 = air2D.GetComponent<BoxCollider2D>();
                Check(bc2 != null && bc2.enabled, gn + " 2D 墙碰撞体启用", bc2 != null ? "size=" + bc2.size : "");
                Check(air2D.gameObject.layer == LayerMask.NameToLayer("Wall"), gn + " 2D 墙在 Wall 层",
                    LayerMask.LayerToName(air2D.gameObject.layer));

                Vector3 wp = air2D.position;
                Check(wp.z > 150f && wp.z < 250f, gn + " 2D 墙在 2D 世界", "z=" + wp.z.ToString("F1"));
            }
        }

        // ── 2) 第二封印：齿轮挂墙 + 拉杆不串线 ──
        Log.AppendLine("--- 第二封印（拉杆 + 齿轮）---");
        GameObject seal2Rig = FindByName("Mech_303_Seal2_Gears");
        Check(seal2Rig != null, "第二封印齿轮 rig 存在");

        GearPairMechanism seal2 = seal2Rig != null ? seal2Rig.GetComponent<GearPairMechanism>() : null;
        Check(seal2 != null, "第二封印 GearPairMechanism 存在");
        if (seal2 != null)
        {
            Check(seal2.driverGear != null && seal2.drivenGear != null, "齿输驱动/从动已接");
            if (seal2.driverGear != null)
            {
                float z = seal2.driverGear.position.z;
                float y = seal2.driverGear.position.y;
                Check(z < -18f && z > -26f, "齿轮挂在左墙附近", "z=" + z.ToString("F1"));
                Check(y > 20f, "齿轮离地挂起", "y=" + y.ToString("F1"));
                Check(seal2.driverGear.name.StartsWith("Copy_"), "齿轮用的是复制模型", seal2.driverGear.name);
            }
            float d3 = seal2.driverGear != null && seal2.drivenGear != null
                ? Vector3.Distance(seal2.driverGear.position, seal2.drivenGear.position) : -1f;
            Check(d3 > 20f, "两齿轮分挂左右两墙（3D 咬不上）", "3D 间距=" + d3.ToString("F1") + " m");
            Check(seal2.driver2D != null && seal2.driven2D != null, "2D 副本已接（咬合靠 2D）");
            if (seal2.driver2D != null && seal2.driven2D != null)
            {
                float d2 = Vector2.Distance(new Vector2(seal2.driver2D.position.x, seal2.driver2D.position.y),
                    new Vector2(seal2.driven2D.position.x, seal2.driven2D.position.y));
                float need = seal2.driverRadius + seal2.drivenRadius;
                Check(Mathf.Abs(d2 - need) < 0.5f, "2D 副本间距 = 半径和（切 2D 即咬合）",
                    "2D 间距=" + d2.ToString("F2") + " 半径和=" + need.ToString("F2"));
            }
        }

        GameObject lever = FindByName("Copy_Central_Lever");
        Check(lever != null, "第二封印拉杆（复制模型）存在");
        if (lever != null)
        {
            MechanismLever[] levers = lever.GetComponentsInChildren<MechanismLever>(true);
            Check(levers.Length == 1, "拉杆上只有 1 个 MechanismLever（没有复制到旧组件）", "count=" + levers.Length);

            // 用 SerializedObject 读持久化监听（UnityEventTools 没有 getter）
            SerializedObject so = new SerializedObject(levers[0]);
            SerializedProperty calls = so.FindProperty("onPulled.m_PersistentCalls.m_Calls");
            int n = calls != null ? calls.arraySize : -1;
            Check(n == 1, "拉杆只有 1 个持久化监听", "count=" + n);

            if (n >= 1)
            {
                SerializedProperty c0 = calls.GetArrayElementAtIndex(0);
                Object target = c0.FindPropertyRelative("m_Target").objectReferenceValue;
                Check(target == seal2, "拉杆事件指向第二封印齿轮（不是 1.05）",
                    target != null ? target.name : "null");
            }
        }

        // 1.05 的齿轮不受影响
        GameObject gear105 = FindByName("Mech_105_GearPair");
        Check(gear105 != null, "1.05 齿轮 rig 仍存在（未被污染）");
        if (gear105 != null)
        {
            GearPairMechanism g105 = gear105.GetComponent<GearPairMechanism>();
            Check(g105 != null && g105.driverGear != null && !g105.driverGear.name.StartsWith("Copy_"),
                "1.05 齿轮仍是白模原件");
        }

        // ── 3) 第三封印：棱镜 + 水晶 ──
        Log.AppendLine("--- 第三封印（棱镜）---");
        GameObject seal3Rig = FindByName("Mech_303_Seal3_Prism");
        Check(seal3Rig != null, "第三封印棱镜 rig 存在");
        if (seal3Rig != null)
        {
            MirrorSliderMechanism mm = seal3Rig.GetComponent<MirrorSliderMechanism>();
            Check(mm != null, "MirrorSliderMechanism 存在");
            if (mm != null)
            {
                Check(mm.slider != null, "棱镜 slider 已接", mm.slider != null ? mm.slider.name : "null");
                Check(mm.receiver != null, "接收水晶已接", mm.receiver != null ? mm.receiver.name : "null");
                if (mm.slider != null)
                {
                    Check(mm.slider.position.z < 100f, "棱镜在 3D 世界（不在 z=200 的 2D 世界）",
                        "z=" + mm.slider.position.z.ToString("F1"));
                }
                if (mm.receiver != null)
                {
                    Check(mm.receiver.position.z < 100f, "水晶在 3D 世界",
                        "z=" + mm.receiver.position.z.ToString("F1"));
                    float dx = Mathf.Abs(mm.receiver.position.x - mm.slider.position.x);
                    Check(dx > 1f && dx < 15f, "棱镜到水晶有滑动距离", "dx=" + dx.ToString("F2"));
                }
            }
        }

        // ── 4) 三封印聚合 ──
        Log.AppendLine("--- 三封印聚合 ---");
        GameObject aggGo = FindByName("Mech_303_SealAndGate");
        Check(aggGo != null, "SealAndGate 存在");
        if (aggGo != null)
        {
            SealAndGate agg = aggGo.GetComponent<SealAndGate>();
            Check(agg != null, "SealAndGate 组件存在");
            if (agg != null)
            {
                Check(agg.seal1_bridge != null, "封印① 树桥已接");
                Check(agg.seal2_gears != null, "封印② 齿轮已接");
                Check(agg.seal3_prism != null, "封印③ 棱镜已接");
                Check(agg.gate != null, "巨门已接", agg.gate != null ? agg.gate.name : "null");
            }
        }

        // ── 4.5) 2.01 砍链：2D 压力板 + 碎片可见性 ──
        Log.AppendLine("--- 2.01 砍链 / 碎片可见 ---");
        MechanismPlate2D[] plates2D = Object.FindObjectsByType<MechanismPlate2D>(FindObjectsSortMode.None);
        Check(plates2D.Length >= 1, "存在 2D 压力板组件", "count=" + plates2D.Length);
        foreach (MechanismPlate2D p2 in plates2D)
        {
            Check(p2.weight != null, "2D 压力板[" + p2.label + "] 接了重物投影",
                p2.weight != null ? p2.weight.name : "null");
        }

        ChainWeightMechanism[] chains = Object.FindObjectsByType<ChainWeightMechanism>(FindObjectsSortMode.None);
        Check(chains.Length >= 1, "存在砍链组件", "count=" + chains.Length);
        foreach (ChainWeightMechanism cw in chains)
        {
            Check(cw.plate2D != null, "砍链组件已接 2D 压力板");
            Check(cw.plate2D != null, "砍链组件已接 2D 压力板（过关条件）");

            WeightDrop2D[] drops = Object.FindObjectsByType<WeightDrop2D>(FindObjectsSortMode.None);
            Check(drops.Length >= 1, "存在 2D 配重下落组件", "count=" + drops.Length);
            foreach (WeightDrop2D d in drops)
            {
                Check(d.source != null, "2D 配重下落监听了砍链", d.source != null ? d.source.name : "null");
                Check(d.stopY > 0f, "2D 配重有落点高度", "stopY=" + d.stopY.ToString("F2"));
            }

            Check(cw.weight2D != null, "砍链组件已接 2D 配重投影",
                cw.weight2D != null ? cw.weight2D.name : "null");
        }

        GameObject frag1 = FindByName("Fragment_01");
        Check(frag1 != null, "碎片一存在");
        if (frag1 != null)
        {
            Renderer[] fr = frag1.GetComponentsInChildren<Renderer>(true);
            int on = 0;
            foreach (Renderer r in fr) if (r.enabled) on++;
            Check(fr.Length > 0 && on == fr.Length, "碎片一渲染器全部启用（否则看不见）",
                on + "/" + fr.Length);
        }

        // ── 5) 存档点 ──
        Log.AppendLine("--- 存档点 ---");
        CheckpointStation[] cps = Object.FindObjectsByType<CheckpointStation>(FindObjectsSortMode.None);
        Check(cps.Length == 4, "存档点数量 4", "count=" + cps.Length);
        foreach (CheckpointStation cp in cps)
        {
            Check(cp.player3D != null, "存档点[" + cp.label + "] player3D 已接");
            Check(cp.radius >= 5f, "存档点[" + cp.label + "] 触发半径≥5", cp.radius.ToString("F1"));
        }

        CheckpointRestore restore = Object.FindFirstObjectByType<CheckpointRestore>(FindObjectsInactive.Include);
        Check(restore != null, "CheckpointRestore 存在");
        if (restore != null)
        {
            Check(restore.player3D != null, "CheckpointRestore.player3D 已接");
            Check(restore.player2D != null, "CheckpointRestore.player2D 已接");
        }

        // ── 6) 手稿 ──
        Log.AppendLine("--- 手稿 ---");
        ManuscriptItem[] ms = Object.FindObjectsByType<ManuscriptItem>(FindObjectsSortMode.None);
        Check(ms.Length == 6, "手稿数量 6", "count=" + ms.Length);
        foreach (ManuscriptItem m in ms)
        {
            Check(m.player != null, "手稿[" + m.displayName + "] player 已接");
        }

        // ── 7) 3.01 激光安全区（序列化验证）──
        Log.AppendLine("--- 3.01 激光 ---");
        GameObject laserGo = FindByName("Mech_301_Laser");
        Check(laserGo != null, "激光 rig 存在");
        if (laserGo != null)
        {
            LaserCoverMechanism lcm = laserGo.GetComponent<LaserCoverMechanism>();
            Check(lcm != null, "LaserCoverMechanism 存在");
            if (lcm != null)
            {
                Check(lcm.safeZones != null && lcm.safeZones.Length == 3,
                    "安全区 3 个（public 字段已序列化）",
                    "count=" + (lcm.safeZones == null ? -1 : lcm.safeZones.Length));
                Check(lcm.eye != null && lcm.player != null, "激光 eye/player 已接");
                Check(lcm.respawnPoint != null, "激光回退点已接");
            }
        }

        // ── 8) 3.02 树桥 ──
        Log.AppendLine("--- 3.02 树桥 ---");
        GameObject treeRig = FindByName("Mech_302_TreeBridge");
        Check(treeRig != null, "树桥 rig 存在");
        if (treeRig != null)
        {
            GrowthBridgeMechanism gb = treeRig.GetComponent<GrowthBridgeMechanism>();
            Check(gb != null, "GrowthBridgeMechanism 存在");
            if (gb != null)
            {
                Check(gb.sapling != null, "树苗已接", gb.sapling != null ? gb.sapling.name : "null");
                Check(gb.bridge3D != null, "树桥实体已接", gb.bridge3D != null ? gb.bridge3D.name : "null");
                Check(gb.extraVisuals != null && gb.extraVisuals.Length > 0,
                    "装饰树台已接", "count=" + (gb.extraVisuals == null ? 0 : gb.extraVisuals.Length));
                if (gb.bridge3D != null)
                {
                    Check(gb.bridge3D.position.z < 100f, "树桥在 3D 世界",
                        "z=" + gb.bridge3D.position.z.ToString("F1"));
                }
            }
        }

        Log.AppendLine("");
        Log.AppendLine("===== 结果: 通过 " + pass + " / 失败 " + fail + " =====");
        if (fail == 0) Log.AppendLine("ALL PASS");
        Debug.Log(Log.ToString());
    }

    private static GameObject FindByName(string name)
    {
        foreach (GameObject go in Object.FindObjectsByType<GameObject>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (go.name == name) return go;
        }
        return null;
    }
}
