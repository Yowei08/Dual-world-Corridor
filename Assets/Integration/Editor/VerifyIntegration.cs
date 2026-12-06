// VerifyIntegration.cs
// 机关总检：在我的机关被合入队友场景后，逐一核对"对象是否还在 + 组件引用是否还接 + 关键参数是否合理"
// 批处理：-executeMethod VerifyIntegration.RunBatch

using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.SceneManagement;

public static class VerifyIntegration
{
    private const string ScenePath = "Assets/Scenes/Map1_Whitebox_Flow_v2.unity";

    private static int pass, fail;
    private static readonly StringBuilder Log = new StringBuilder();

    private static void Check(bool ok, string what, string detail = "")
    {
        if (ok) { pass++; Log.AppendLine("  ✅ " + what + (detail.Length > 0 ? "  " + detail : "")); }
        else { fail++; Log.AppendLine("  ❌ " + what + (detail.Length > 0 ? "  " + detail : "")); }
    }

    public static void RunBatch() { Run(); }
    /// <summary>修复：把 Fragment_01/02/03（2D+3D）的全部渲染器打开，然后保存场景。</summary>
    public static void RunFix()
    {
        Scene s = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        int fixedCount = 0;

        foreach (GameObject r in s.GetRootGameObjects())
            foreach (Transform t in r.GetComponentsInChildren<Transform>(true))
            {
                if (!t.name.StartsWith("Fragment_0")) continue;
                if (t.GetComponent<PickupItem>() == null) continue;   // 只处理碎片本体
                bool changed = false;
                foreach (Renderer rr in t.GetComponentsInChildren<Renderer>(true))
                {
                    if (!rr.enabled) { rr.enabled = true; changed = true; }
                }
                if (changed)
                {
                    fixedCount++;
                    Debug.Log("[Fix] 打开渲染器：" + t.name + " @ " + t.position.ToString("F1"));
                }
            }

        EditorSceneManager.MarkSceneDirty(s);
        EditorSceneManager.SaveScene(s);
        Debug.Log("[Fix] 共修复 " + fixedCount + " 个碎片对象的渲染器，场景已保存");
    }

    [MenuItem("Tools/机关 v2/11. 机关总检", false, 11)]
    public static void RunMenu() { Run(); }

    public static void Run()
    {
        pass = 0; fail = 0; Log.Clear();

        Scene s = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        Physics.SyncTransforms();

        Log.AppendLine("===== 机关总检（合入队友场景后）=====");

        VerifyCounts();
        VerifyAct1();
        VerifyAct2();
        VerifyAct3();
        VerifyGates();
        VerifyFragments();

        Log.AppendLine("");
        Log.AppendLine("===== 通过 " + pass + " / 失败 " + fail + " =====");
        if (fail == 0) Log.AppendLine("ALL OK");
        Debug.Log(Log.ToString());
    }

    private static void VerifyCounts()
    {
        Log.AppendLine("--- 重复性检查（防止生成器重复叠加）---");
        string[] rigs =
        {
            "Mech_103_GrowthBridge", "Mech_105_GearPair", "Mech_201_ChainWeight",
            "Mech_203_Prism", "Mech_205_PastEcho", "Mech_301_Laser",
            "Mech_302_TreeBridge", "Mech_303_Seal2_Gears", "Mech_303_Seal3_Prism",
            "Mech_303_SealAndGate",
        };
        foreach (string r in rigs)
        {
            int c = CountByName(r);
            Check(c <= 1, "无重复 " + r, "count=" + c);
        }
    }

    private static void VerifyAct1()
    {
        Log.AppendLine("--- 第一展厅 ---");

        // 1.03 树桥
        GrowthBridgeMechanism gb = FindComp<GrowthBridgeMechanism>("Mech_103_GrowthBridge");
        Check(gb != null, "1.03 GrowthBridge 组件存在");
        if (gb != null)
        {
            Check(gb.sapling != null, "1.03 树苗已接", NameOf(gb.sapling));
            Check(gb.bridge3D != null, "1.03 树桥已接", NameOf(gb.bridge3D));
            Check(gb.bridge3D != null && gb.bridge3D.position.z < 100f, "1.03 树桥在 3D 世界");
        }

        // 1.05 齿轮 + 门
        GearPairMechanism gp = FindComp<GearPairMechanism>("Mech_105_GearPair");
        Check(gp != null, "1.05 齿轮组件存在");
        if (gp != null)
        {
            Check(gp.driverGear != null && gp.drivenGear != null, "1.05 驱动/从动已接");
            Check(gp.driver2D != null && gp.driven2D != null, "1.05 2D 副本已接");
            float d3 = gp.driverGear != null && gp.drivenGear != null
                ? Vector3.Distance(gp.driverGear.position, gp.drivenGear.position) : -1f;
            Check(d3 > 5f, "1.05 3D 两墙有距离（3D 咬不上）", "3D=" + d3.ToString("F1") + " m");
        }
        MechanismGate g105 = FindComp<MechanismGate>("Gate_105_DoubleLock");
        Check(g105 != null, "1.05 门存在");

        // 1.06 碎片一（下面 VerifyFragments 细查）
        Log.AppendLine("--- 1.06 碎片一见后文---");
    }

    private static void VerifyAct2()
    {
        Log.AppendLine("--- 第二展厅 ---");

        // 2.01 砍链（组件挂在白模链条对象上，按类型找）
        ChainWeightMechanism[] cws = Object.FindObjectsByType<ChainWeightMechanism>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        Check(cws.Length >= 1, "2.01 砍链组件存在", "count=" + cws.Length);
        ChainWeightMechanism cw = cws.Length > 0 ? cws[0] : null;
        if (cw != null) Check(true, "2.01 组件所在对象", cw.name);
        if (cw != null)
        {
            Check(cw.weight != null, "2.01 配重已接", cw.weight != null ? cw.weight.name : "null");
            Check(cw.plate2D != null, "2.01 2D 压力板已接（过关条件）");
            Check(cw.cuttableIn == DimensionMode.Present3D, "2.01 只能 3D 砍");
        }
        int drops = CountComponents<WeightDrop2D>();
        Check(drops >= 1, "2.01 2D 配重下落组件存在", "count=" + drops);
        int plates2D = CountComponents<MechanismPlate2D>();
        Check(plates2D >= 1, "2.01 2D 压力板组件存在", "count=" + plates2D);
        Check(FindComp<MechanismGate>("Gate_201_Counterweight") != null, "2.01 门存在");

        // 2.02 盾卫
        ShieldGuard sg = FindComp<ShieldGuard>("Shield_Sentinel_Staging");
        Check(sg != null, "2.02 盾巡卫组件存在");

        // 2.03 棱镜
        MirrorSliderMechanism mm = FindComp<MirrorSliderMechanism>("Mech_203_Prism");
        Check(mm != null, "2.03 棱镜组件存在");
        if (mm != null)
        {
            Check(mm.slider != null, "2.03 棱镜 slider 已接", NameOf(mm.slider));
            Check(mm.receiver != null, "2.03 接收水晶已接", NameOf(mm.receiver));
            Check(mm.requirePastToSolve, "2.03 需切 2D 才导通");
        }

        // 2.05 残影
        PastEchoMechanism pe = FindComp<PastEchoMechanism>("Mech_205_PastEcho");
        Check(pe != null, "2.05 残影组件存在");
        if (pe != null)
        {
            Check(pe.player2D != null, "2.05 2D 玩家已接");
            Check(pe.plate2D != null && pe.plate3D != null, "2.05 A/B 双板已接");
            Check(pe.gate != null, "2.05 出口门已接", pe.gate != null ? pe.gate.name : "null");
            Check(Mathf.Approximately(pe.echoLife, 15f), "2.05 残影 15 s", pe.echoLife.ToString("F1"));
        }
    }

    private static void VerifyAct3()
    {
        Log.AppendLine("--- 第三展厅 ---");

        // 3.01 激光
        LaserCoverMechanism lm = FindComp<LaserCoverMechanism>("Mech_301_Laser");
        Check(lm != null, "3.01 激光组件存在");
        if (lm != null)
        {
            Check(lm.safeZones != null && lm.safeZones.Length == 3, "3.01 安全区 3 个",
                "count=" + (lm.safeZones == null ? 0 : lm.safeZones.Length));
            Check(lm.dangerZone.width > 0.5f, "3.01 贴眼条带已设",
                "rect=" + lm.dangerZone.width.ToString("F1") + "x" + lm.dangerZone.height.ToString("F1"));
            Check(lm.respawnPoint != null, "3.01 回退点已接");
            Check(lm.player != null && lm.eye != null, "3.01 eye/player 已接");
        }

        // 3.02 树桥
        GrowthBridgeMechanism gb3 = FindComp<GrowthBridgeMechanism>("Mech_302_TreeBridge");
        Check(gb3 != null, "3.02 树桥组件存在");
        if (gb3 != null)
        {
            Check(gb3.sapling != null, "3.02 树苗已接", NameOf(gb3.sapling));
            Check(gb3.bridge3D != null, "3.02 树桥已接", NameOf(gb3.bridge3D));
            Check(gb3.extraVisuals != null && gb3.extraVisuals.Length > 0, "3.02 装饰树台已接",
                "count=" + (gb3.extraVisuals == null ? 0 : gb3.extraVisuals.Length));
        }

        // 3.03 双墙齿轮
        GearPairMechanism gp3 = FindComp<GearPairMechanism>("Mech_303_Seal2_Gears");
        Check(gp3 != null, "3.03 第二封印齿轮存在");
        if (gp3 != null)
        {
            Check(gp3.driverGear != null && gp3.drivenGear != null, "3.03 驱动/从动已接");
            Check(gp3.driver2D != null && gp3.driven2D != null, "3.03 2D 齿轮投影已接");
            if (gp3.driver2D != null && gp3.driven2D != null)
            {
                float d2 = Vector2.Distance(
                    new Vector2(gp3.driver2D.position.x, gp3.driver2D.position.y),
                    new Vector2(gp3.driven2D.position.x, gp3.driven2D.position.y));
                float need = gp3.driverRadius + gp3.drivenRadius;
                Check(Mathf.Abs(d2 - need) < 0.5f, "3.03 2D 间距=半径和（能咬合）",
                    d2.ToString("F2") + " vs " + need.ToString("F2"));
                Check(gp3.driver2D.position.z > 150f, "3.03 2D 齿轮在 2D 世界",
                    "z=" + gp3.driver2D.position.z.ToString("F1"));
            }
        }

        // 3.03 棱镜
        // 3.03 棱镜：队友后来换成了自己的 PrismSliderSwitch，两种都算存在
        MirrorSliderMechanism mm3 = FindComp<MirrorSliderMechanism>("Mech_303_Seal3_Prism");
        PrismSliderSwitch ps3 = FindComp<PrismSliderSwitch>("Mech_303_Seal3_Prism");
        Check(mm3 != null || ps3 != null, "3.03 第三封印棱镜存在",
            mm3 != null ? "MirrorSliderMechanism" : (ps3 != null ? "PrismSliderSwitch（队友实现）" : "无"));
        if (mm3 != null)
        {
            Check(mm3.slider != null && mm3.receiver != null, "3.03 棱镜/水晶已接");
            Check(mm3.requirePastToSolve, "3.03 需切 2D 才导通");
        }
        else if (ps3 != null)
        {
            Check(ps3.prism3D != null && ps3.receiver3D != null, "3.03 棱镜/水晶已接（队友版）");
        }
        // 3.03 聚合 + 巨门
        SealAndGate agg = FindComp<SealAndGate>("Mech_303_SealAndGate");
        Check(agg != null, "3.03 三封印聚合存在");
        if (agg != null)
        {
            Check(agg.seal1_bridge != null, "3.03 封印① 树桥已接");
            Check(agg.seal2_gears != null, "3.03 封印② 齿轮已接");
            bool seal3Wired = agg.seal3_prism != null || agg.seal3_switch != null || ps3 != null;
            Check(seal3Wired, "3.03 封印③ 棱镜已接（或运行时自动找 PrismSliderSwitch）");
        }
    }

    private static void VerifyGates()
    {
        Log.AppendLine("--- 门（实体门扇，不用空气墙）---");

        // 只统计我方 rig 下的空气墙（队友自己的 AirWall 属于他们的设计，不动）
        int air = 0;
        Transform myRigForAir = null;
        foreach (GameObject r in SceneManager.GetActiveScene().GetRootGameObjects())
            foreach (Transform t in r.GetComponentsInChildren<Transform>(true))
                if (t.name == "MechanismRigs_Act1") { myRigForAir = t; break; }

        if (myRigForAir != null)
            foreach (Transform t in myRigForAir.GetComponentsInChildren<Transform>(true))
                if (t.name.Contains("AirWall")) air++;

        Check(air == 0, "我方机关里没有空气墙", "count=" + air);

        MechanismGate[] gates = Object.FindObjectsByType<MechanismGate>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        Check(gates.Length >= 5, "五道门都在", "count=" + gates.Length);

        foreach (MechanismGate g in gates)
        {
            bool has3D = g.doorPanel != null && g.doorPanel.GetComponentsInChildren<Collider>(true).Length > 0;
            bool has2D = g.doorPanel2D != null && g.doorPanel2D.GetComponentsInChildren<Collider2D>(true).Length > 0;
            Check(has3D, g.name + " 3D 门扇有实体碰撞");
            Check(has2D, g.name + " 2D 门扇有实体碰撞");
            Check(!g.disableCollidersOnOpen, g.name + " 靠上移开门（不关碰撞）");
            Check(g.openOffset.y > 5f, g.name + " 抬升高度足够", "y=" + g.openOffset.y.ToString("F1"));

            // 2D 侧必须真的挡得住（切 2D 不能穿过去）
            if (g.doorPanel2D != null)
            {
                float floorY = g.transform.position.y;
                bool blocked = true;
                for (int k = 0; k < 3; k++)
                {
                    float y = floorY + (k == 0 ? 0.9f : k == 1 ? 1.6f : 3.0f);
                    RaycastHit2D hit = Physics2D.Raycast(
                        new Vector2(g.doorPanel2D.position.x - 3f, y), Vector2.right, 6f, 1 << 8);
                    if (hit.collider == null) { blocked = false; break; }
                }
                Check(blocked, g.name + " 2D 侧能挡住玩家（Wall 层）");
            }
        }

        // 2.01 砍点必须在平台上（玩家站上去能砍到）
        ChainWeightMechanism cw = Object.FindFirstObjectByType<ChainWeightMechanism>();
        if (cw != null)
        {
            Transform cut = cw.transform.Find("Chain_CutPoint");
            Transform landing = FindTransform("CutGround", false);
            Check(cut != null, "2.01 砍点存在");
            if (cut != null && landing != null)
            {
                Check(cut.position.y > landing.position.y + 0.5f, "2.01 砍点在平台上方（站上去能砍）",
                    "砍点 y=" + cut.position.y.ToString("F1") + " / 平台 y=" + landing.position.y.ToString("F1"));
                Check(cut.position.y - landing.position.y < 3.5f, "2.01 砍点够得着（高差<3.5m）",
                    (cut.position.y - landing.position.y).ToString("F2") + " m");
            }
        }
    }

    private static void VerifyFragments()
    {
        Log.AppendLine("--- 两颗碎片 ---");

        // 碎片一（解锁二段跳）
        Transform f1 = FindTransform("Fragment_01", false);
        Check(f1 != null, "碎片一 [3D] 存在");
        if (f1 != null)
        {
            Check(f1.gameObject.activeInHierarchy, "碎片一 处于激活");
            Renderer[] rs = f1.GetComponentsInChildren<Renderer>(true);
            int on = 0; foreach (Renderer r in rs) if (r.enabled) on++;
            Check(rs.Length > 0 && on == rs.Length, "碎片一 渲染器全开（能看见）", on + "/" + rs.Length);
            Check(f1.GetComponent<PickupItem>() != null, "碎片一 有 PickupItem（按 E 可捡）");
            Check(Mathf.Abs(f1.position.x - 141.5f) < 2f, "碎片一 在齿轮门后(141.5 附近)",
                f1.position.ToString("F1"));

            FragmentDoubleJump watcher = FindWatcherFor("Fragment_01", false);
            Check(watcher != null, "碎片一 有解锁观察者");
            if (watcher != null)
            {
                Check(watcher.pickupTag != null, "碎片一 观察者已绑定 PickupItem");
                Check(!watcher.unlockEcho, "碎片一 解锁二段跳（不是残影）");
            }
        }

        // 碎片二（解锁过去残影）
        Transform f2 = FindTransform("Fragment_02", false);
        Check(f2 != null, "碎片二 [3D] 存在");
        if (f2 != null)
        {
            Renderer[] rs2 = f2.GetComponentsInChildren<Renderer>(true);
            int on2 = 0; foreach (Renderer r in rs2) if (r.enabled) on2++;
            Check(rs2.Length > 0 && on2 == rs2.Length, "碎片二 渲染器全开", on2 + "/" + rs2.Length);
            Check(f2.GetComponent<PickupItem>() != null, "碎片二 有 PickupItem");
            Check(!f2.gameObject.activeSelf, "碎片二 初始隐藏（等棱镜导通才出现）");
        }

        Transform f2b = FindTransform("Fragment_02", true);
        Check(f2b != null, "碎片二 [2D] 存在");
        if (f2b != null) Check(!f2b.gameObject.activeSelf, "碎片二 [2D] 初始隐藏");

        FragmentDoubleJump w2 = FindWatcherFor("Fragment_02", false);
        Check(w2 != null, "碎片二 有解锁观察者");
        if (w2 != null) Check(w2.unlockEcho, "碎片二 解锁过去残影");

        // 光柱：碎片二的两个光柱应初始隐藏，碎片一的应可见
        int beacon1 = CountByName("Fragment_01_Beacon_3D");

        // 碎片二：棱镜导通后 2D/3D 同时出现，哪边捡都解锁
        MirrorSliderMechanism prism = FindComp<MirrorSliderMechanism>("Mech_203_Prism");
        if (prism != null)
        {
            int listeners = CountListeners(prism.onSolved);
            Check(listeners >= 4, "棱镜导通挂了 ≥4 个监听（2D/3D 碎片 + 两根光柱）", "count=" + listeners);
        }
        FragmentDoubleJump w2b = FindWatcherFor("Fragment_02", true);
        Check(w2b != null, "碎片二 [2D] 观察者存在");
        if (w2b != null) Check(w2b.unlockEcho, "碎片二 [2D] 拾取也解锁残影");
        if (w2 != null) Check(w2.unlockEcho, "碎片二 [3D] 拾取解锁残影");
        Check(beacon1 >= 1, "碎片一光柱存在", "count=" + beacon1);
    }

    // ---------------- 工具 ----------------

    private static string NameOf(Transform t) { return t != null ? t.name : "null"; }

    private static int CountByName(string name)
    {
        int c = 0;
        foreach (GameObject r in SceneManager.GetActiveScene().GetRootGameObjects())
            foreach (Transform t in r.GetComponentsInChildren<Transform>(true))
                if (t.name == name) c++;
        return c;
    }

    private static int CountComponents<T>() where T : Component
    {
        return Object.FindObjectsByType<T>(FindObjectsInactive.Include, FindObjectsSortMode.None).Length;
    }

    private static Transform FindTransform(string name, bool in2D)
    {
        Transform world2D = null;
        foreach (GameObject r in SceneManager.GetActiveScene().GetRootGameObjects())
            if (r.name == "2DWorld") world2D = r.transform;

        foreach (GameObject r in SceneManager.GetActiveScene().GetRootGameObjects())
            foreach (Transform t in r.GetComponentsInChildren<Transform>(true))
            {
                if (t.name != name) continue;
                bool is2D = world2D != null && t.IsChildOf(world2D);
                if (is2D == in2D) return t;
            }
        return null;
    }

    private static T FindComp<T>(string objectName) where T : Component
    {
        foreach (GameObject r in SceneManager.GetActiveScene().GetRootGameObjects())
            foreach (Transform t in r.GetComponentsInChildren<Transform>(true))
                if (t.name == objectName) return t.GetComponent<T>();
        return null;
    }

    private static FragmentDoubleJump FindWatcherFor(string fragmentName, bool is2D)
    {
        foreach (GameObject r in SceneManager.GetActiveScene().GetRootGameObjects())
            foreach (FragmentDoubleJump fdj in r.GetComponentsInChildren<FragmentDoubleJump>(true))
            {
                if (fdj.pickupTag == null) continue;
                if (fdj.pickupTag.name != fragmentName) continue;
                bool watcherIs2D = fdj.name.Contains("2D");
                if (watcherIs2D == is2D) return fdj;
            }
        return null;
    }

    private static int CountListeners(UnityEvent evt)
    {
        return evt != null ? evt.GetPersistentEventCount() : 0;
    }
}
