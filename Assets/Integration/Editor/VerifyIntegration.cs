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
        VerifySwitches();
        VerifyInteractPrompts();
        VerifySavePoints();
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

        // 3.03 棱镜（新实现：PrismSliderSwitch。MirrorSliderMechanism 是 Act1 的旧实现，
        //      两者不能都算"第三封印棱镜"，否则检查永远对不上）
        PrismSliderSwitch pss3 = FindComp<PrismSliderSwitch>("Mech_303_Seal3_Prism");
        Check(pss3 != null, "3.03 第三封印棱镜存在（PrismSliderSwitch）");
        if (pss3 != null)
        {
            Check(pss3.prism3D != null && pss3.receiver2D != null, "3.03 棱镜 / 2D 接收器已接");
            Check(!pss3.Solved, "3.03 棱镜开局未成立（锁存位是干净的）");
            Check(pss3.gate3D == null && pss3.gate2D == null,
                "3.03 棱镜不自己开门（只当总门条件之一）",
                pss3.gate3D != null ? "gate3D=" + pss3.gate3D.name : "gate3D=null");
        }

        // 3.03 总门聚合：LevelMechanismGate 是唯一权威
        LevelMechanismGate sealLogic = FindComp<LevelMechanismGate>("Gate_303_Seal");
        Check(sealLogic != null, "3.03 总门聚合组件存在（LevelMechanismGate@Gate_303_Seal）");
        if (sealLogic != null)
        {
            Check(sealLogic.gearLever != null, "3.03 齿轮条件已接",
                sealLogic.gearLever != null ? sealLogic.gearLever.name : "null");
            Check(sealLogic.prismSwitchRef != null, "3.03 棱镜条件已接（读 Solved，不读别人的门）",
                sealLogic.prismSwitchRef != null ? sealLogic.prismSwitchRef.name : "null");
            Check(sealLogic.plate2D != null && sealLogic.plate3D_A != null && sealLogic.plate3D_C != null,
                "3.03 压力板条件三块已接");
            Check(sealLogic.masterGate != null, "3.03 巨门已接",
                sealLogic.masterGate != null ? sealLogic.masterGate.name : "null");
        }

        // 旧聚合组件不能还握着开门权（上一版 seal3 / 巨门都是 null：失效但又不报错）
        SealAndGate legacyAgg = FindComp<SealAndGate>("Mech_303_SealAndGate");
        Check(legacyAgg == null || legacyAgg.gate == null,
            "3.03 巨门只有一条开门路径（旧 SealAndGate 已不接门）",
            legacyAgg == null ? "无 SealAndGate" : (legacyAgg.gate == null ? "gate=null" : "gate=" + legacyAgg.gate.name));
    }

    /// <summary>
    /// 存档点自检：
    ///   · 模型不能浮空（模型包围盒底 == 地面高度）
    ///   · 每个存档点都要有发光表现（SavePointGlow + 点光源 + 2D 对应体），存档前红光、存档后绿光
    /// </summary>
    private static void VerifySavePoints()
    {
        Log.AppendLine("--- 存档点 ---");

        Physics.SyncTransforms();
        int groundMask = LayerMask.GetMask("Ground");
        SavePoint[] all = Object.FindObjectsByType<SavePoint>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        Check(all.Length > 0, "场景里有存档点", "count=" + all.Length);

        int onGround = 0;
        int wired = 0;
        int hiddenRenderers = 0;
        List<string> floaters = new List<string>();
        List<string> unwired = new List<string>();

        foreach (SavePoint sp in all)
        {
            // ★ 只统计"可见"渲染体 ★
            // 存档点根节点上曾经有一个禁用的 1m 占位立方体，把它算进包围盒后
            // "模型浮空 0.5m"会被量成 0（实际踩过这个坑，别再倒退）
            float visibleBottom = float.MaxValue;
            foreach (Renderer r in sp.GetComponentsInChildren<Renderer>(true))
            {
                if (r == null) continue;
                if (!r.enabled || !r.gameObject.activeInHierarchy) { hiddenRenderers++; continue; }
                if (r.bounds.size.sqrMagnitude < 1e-6f) continue;
                visibleBottom = Mathf.Min(visibleBottom, r.bounds.min.y);
            }

            if (visibleBottom < float.MaxValue)
            {
                float groundY = visibleBottom;
                RaycastHit hit;
                if (Physics.Raycast(sp.transform.position + Vector3.up * 6f, Vector3.down, out hit,
                        40f, groundMask, QueryTriggerInteraction.Ignore))
                {
                    groundY = hit.point.y;
                }

                float gap = visibleBottom - groundY;
                if (Mathf.Abs(gap) <= 0.05f) onGround++;
                else floaters.Add(sp.name + "(" + gap.ToString("F2") + "m)");
            }

            SavePointGlow glow = sp.GetComponent<SavePointGlow>();
            bool complete = glow != null
                            && glow.crystalRenderer != null
                            && glow.glowLight != null
                            && glow.crystal2D != null
                            && glow.glow2D != null;
            if (complete) wired++;
            else unwired.Add(sp.name);
        }

        Check(floaters.Count == 0, "所有存档点贴着地面（不浮空）",
              "onGround=" + onGround + "/" + all.Length + (floaters.Count > 0 ? "  浮空: " + string.Join(", ", floaters.ToArray()) : ""));

        Check(hiddenRenderers == 0, "存档点上没有被禁用的隐藏渲染体（会干扰浮空测量）",
              "count=" + hiddenRenderers);

        Check(wired == all.Length, "每个存档点都接了发光表现（3D 水晶 + 点光 + 2D 对应体）",
              wired + "/" + all.Length + (unwired.Count > 0 ? "  缺: " + string.Join(", ", unwired.ToArray()) : ""));

        // 2D 对应体都在 2D 平面（z ≈ 200），且只有 SpriteRenderer 不带逻辑
        int in2DPlane = 0;
        foreach (SavePoint sp in all)
        {
            Transform t = FindTransform(sp.name + "_2D", true);
            if (t != null && t.position.z > 150f) in2DPlane++;
        }
        Check(in2DPlane == all.Length, "每个存档点都有 2D 对应体（纯图片，挂在 2D 平面）", in2DPlane + "/" + all.Length);
    }

    /// <summary>
    /// 交互提示（CanBeUse）自检：
    ///   · 所有"按 E 交互"的脚本都必须实现 CanBeUse —— 否则玩家走到跟前没有 E 提示
    ///   · 必须都继承 CanBeUseBehaviour —— 只实现接口不继承基类的话不会注册，提示 HUD 找不到它
    /// 视觉部分（3D 冷 / 2D 暖两套皮肤）在 Play 模式里看，这里只查接线。
    /// </summary>
    private static void VerifyInteractPrompts()
    {
        Log.AppendLine("--- 交互提示（CanBeUse）---");

        Check(typeof(CanBeUse).IsInterface, "CanBeUse 是接口");

        System.Type[] mustBeUsable =
        {
            typeof(MechanismLever), typeof(LevelGearLever), typeof(PrismSliderSwitch),
            typeof(GrowthBridgeMechanism), typeof(GearPairMechanism),
            typeof(ManuscriptItem), typeof(PickupItem), typeof(MirrorSliderMechanism)
        };

        foreach (System.Type t in mustBeUsable)
        {
            Check(typeof(CanBeUse).IsAssignableFrom(t), t.Name + " 实现了 CanBeUse（走近出 E 提示）");
        }

        int usable = 0;
        foreach (MonoBehaviour mb in Object.FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (mb is CanBeUse) usable++;

        int behaviours = Object.FindObjectsByType<CanBeUseBehaviour>(FindObjectsInactive.Include, FindObjectsSortMode.None).Length;

        Check(usable > 0, "场景里有可交互实例", "count=" + usable);
        Check(usable == behaviours,
            "可交互体全部继承 CanBeUseBehaviour（否则注册表里没有它，提示不出现）",
            "interface=" + usable + " behaviour=" + behaviours);
    }

    /// <summary>
    /// 单向齿轮开关的接线自检。
    /// 口径：只能开不能关 / 开启后关闭交互 / 动画不回退——三条都由 MechanismLever(oneWay)
    /// 与 LevelGearLever(Activate 锁存) 保证，这里只查"场景里没人把 oneWay 关掉、没人绕过它开门"。
    /// </summary>
    private static void VerifySwitches()
    {
        Log.AppendLine("--- 齿轮开关（单向）---");

        MechanismLever[] levers = Object.FindObjectsByType<MechanismLever>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        Check(levers.Length > 0, "场景里有拉杆", "count=" + levers.Length);
        foreach (MechanismLever l in levers)
        {
            Check(l.oneWay, l.name + " 是单向开关（oneWay）");
        }

        LevelGearLever gear = Object.FindFirstObjectByType<LevelGearLever>(FindObjectsInactive.Include);
        Check(gear != null, "2D 齿轮拉杆组件存在");
        if (gear != null)
        {
            // Activated / CanInteract 是运行时状态（Awake 里才置位），编辑模式下不能断言，
            // 这里只查"初始不该是开启"，运行时的那一半由 Play 模式自检负责。
            Check(!gear.Activated && !gear.startOn, "齿轮拉杆开局是关的（startOn=false）");
            // 同一帧用同一个物体当两个齿轮 → ±speed 会互相抵消，齿轮看起来完全不动
            Check(gear.gearA == null || gear.gearB == null || gear.gearA != gear.gearB,
                "齿轮 A/B 不是同一个物体（否则转速抵消）",
                gear.gearA != null && gear.gearA == gear.gearB ? "A==B:" + gear.gearA.name : "ok");
        }

        // 齿轮机关不能自己开总门（三个条件里的一个不能越过另外两个）
        foreach (GearPairMechanism gp in Object.FindObjectsByType<GearPairMechanism>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            bool opensMaster = false;
            if (gp.gatesToOpen != null)
                foreach (MechanismGate g in gp.gatesToOpen)
                    if (g != null && g.GetComponent<LevelMechanismGate>() != null) opensMaster = true;
            Check(!opensMaster, gp.name + " 不越权开总门（它只负责三个条件里的齿轮）");
        }

        // 防止"把总闸组件拷到别的门上"：条件全空的 LevelMechanismGate 只会把门顶关
        foreach (LevelMechanismGate lg in Object.FindObjectsByType<LevelMechanismGate>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            bool wired = lg.gearLever != null || lg.prismSwitchRef != null || lg.prismGate != null
                         || lg.plate2D != null || lg.plate3D_A != null || lg.plate3D_C != null;
            Check(wired, lg.name + " 上的 LevelMechanismGate 有用条件（空接只会把门顶关）");
        }
    }

    private static void VerifyGates()
    {
        Log.AppendLine("--- 门（实体门扇，不用空气墙）---");

        // 空气墙：现在只在新白模里当 2D 边界用，不再拿它给门做假阻挡。
        // 所以这里列出来备忘，不算失败项（失败项只留给"门真的过不去/开不了"）。
        List<string> airWalls = new List<string>();
        foreach (GameObject r in SceneManager.GetActiveScene().GetRootGameObjects())
            foreach (Transform t in r.GetComponentsInChildren<Transform>(true))
                if (t.name.Contains("AirWall")) airWalls.Add(t.name + "@" + t.position.ToString("F0"));
        if (airWalls.Count > 0)
            Log.AppendLine("  ⚠ 场景里还有 " + airWalls.Count + " 个 AirWall（2D 边界，不是门阻挡）：" + string.Join(", ", airWalls.ToArray()));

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

        // 碎片二（解锁过去残影）—— 常驻显示，不再等棱镜导通
        Transform f2 = FindTransform("Fragment_02", false);
        Check(f2 != null, "碎片二 [3D] 存在");
        if (f2 != null)
        {
            Renderer[] rs2 = f2.GetComponentsInChildren<Renderer>(true);
            int on2 = 0; foreach (Renderer r in rs2) if (r.enabled) on2++;
            Check(rs2.Length > 0 && on2 == rs2.Length, "碎片二 渲染器全开", on2 + "/" + rs2.Length);
            Check(f2.GetComponent<PickupItem>() != null, "碎片二 有 PickupItem");
            Check(f2.gameObject.activeSelf, "碎片二 [3D] 常驻显示（不依赖棱镜）");
        }

        Transform f2b = FindTransform("Fragment_02", true);
        Check(f2b != null, "碎片二 [2D] 存在");
        if (f2b != null) Check(f2b.gameObject.activeSelf, "碎片二 [2D] 常驻显示（不依赖棱镜）");

        FragmentDoubleJump w2 = FindWatcherFor("Fragment_02", false);
        Check(w2 != null, "碎片二 有解锁观察者");
        if (w2 != null) Check(w2.unlockEcho, "碎片二 解锁过去残影");

        // 光柱：两颗碎片各一根，都常驻显示（碎片一的本来就在）
        int beacon1 = CountByName("Fragment_01_Beacon_3D");
        Check(beacon1 >= 1, "碎片一光柱存在", "count=" + beacon1);

        // 两根光柱都挂在 MechanismRigs_Act1（世界无关的容器）下，按名字找即可，
        // 不能拿 FindTransform(name, in2D) —— 它是按"是否属于 2DWorld 根节点"分世界的。
        Transform b3 = FindTransform("Fragment_Beacon_3D", false);
        Transform b2 = FindTransform("Fragment_Beacon_2D", false);
        Check(b3 != null && b3.gameObject.activeSelf, "碎片二光柱 [3D] 常驻显示",
              b3 == null ? "null" : b3.gameObject.activeSelf.ToString());
        Check(b2 != null && b2.gameObject.activeSelf, "碎片二光柱 [2D] 常驻显示",
              b2 == null ? "null" : (b2.gameObject.activeSelf.ToString() + " z=" + b2.position.z.ToString("F0")));

        // 光柱必须立在碎片中心（曾经偏过 1.5 m / 24 m，正对玩家的"光束没对上"）
        CheckBeamOnFragment(b3, f2, "碎片二光柱 [3D]");
        CheckBeamOnFragment(b2, f2b, "碎片二光柱 [2D]");

        Transform f1t = FindTransform("Fragment_01", false);
        CheckBeamOnFragment(FindTransform("Fragment_01_Beacon_3D", false), f1t, "碎片一光柱 [3D]");
        CheckBeamOnFragment(FindTransform("Fragment_01_Beacon_2D", false), f1t, "碎片一光柱 [2D]");

        // 棱镜只负责开 2.03 出口门：碎片 / 光柱不再挂在 onSolved 上
        MirrorSliderMechanism prism = FindComp<MirrorSliderMechanism>("Mech_203_Prism");
        if (prism != null)
        {
            int listeners = CountListeners(prism.onSolved);
            Check(listeners >= 1, "棱镜导通仍会开 2.03 出口门", "listeners=" + listeners);
            Check(!SolvedEventTouchesFragments(prism), "碎片 / 光柱已与棱镜解耦（onSolved 上没有它们）");
        }

        FragmentDoubleJump w2b = FindWatcherFor("Fragment_02", true);
        Check(w2b != null, "碎片二 [2D] 观察者存在");
        if (w2b != null) Check(w2b.unlockEcho, "碎片二 [2D] 拾取也解锁残影");
        if (w2 != null) Check(w2.unlockEcho, "碎片二 [3D] 拾取解锁残影");
    }

    /// <summary>碎片光柱是否立在碎片中心（X/Y 平面距离，2D/3D 都适用）。</summary>
    private static void CheckBeamOnFragment(Transform beacon, Transform fragment, string what)
    {
        if (beacon == null || fragment == null)
        {
            Check(false, what, "参考对象缺失");
            return;
        }

        Vector2 a = new Vector2(beacon.position.x, beacon.position.y);
        Vector2 b = new Vector2(fragment.position.x, fragment.position.y);
        float d = Vector2.Distance(a, b);
        Check(d < 0.2f, what + " 立在碎片中心", d.ToString("F2") + " m");
    }

    /// <summary>棱镜导通事件里是否还牵着"碎片 / 光柱"（改成常驻后应该一条都没有）。</summary>
    private static bool SolvedEventTouchesFragments(MirrorSliderMechanism prism)
    {
        if (prism == null || prism.onSolved == null) return false;

        int n = prism.onSolved.GetPersistentEventCount();
        for (int i = 0; i < n; i++)
        {
            ActivateOnEvent aoe = prism.onSolved.GetPersistentTarget(i) as ActivateOnEvent;
            if (aoe == null || aoe.target == null) continue;
            if (aoe.target.name.StartsWith("Fragment")) return true;
        }
        return false;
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
