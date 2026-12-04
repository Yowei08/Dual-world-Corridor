
// V2Act1Setup.cs
// 只做第一展厅（策划案 5.1 / 交接表 1.01~1.06）：
//   1.02 红毯过坑  —— 由 Yowei 的维度切换 + 白模 2D 红毯本身完成，无需额外组件
//   1.03 十年树木  —— GrowthBridgeMechanism（本脚本接线）
//   1.04 守卫中庭  —— 敌人占位，属于关卡内容，本脚本不接
//   1.05 双墙齿轮  —— GearPairMechanism + 拉杆 + 出口门（门底边用射线取真实地面）
//   1.06 错位断桥  —— 由切换 + 吸附完成，本脚本不接
//
// 菜单：Tools / 机关 v2 / 2. 只生成第一幕机关版
// 批处理：-executeMethod V2Act1Setup.RunBatch

using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.SceneManagement;

public static class V2Act1Setup
{
    // 地图里已有队友的美术，直接原地生成。为保证幂等（反复运行不叠加），
    // 每次先 CleanupGenerated() 删掉本脚本上次生成的对象与组件，再重新接线。
    private const string SrcPath = "Assets/Scenes/Map1_Whitebox_Flow_v2.unity";
    private const string DstPath = "Assets/Scenes/Map1_Whitebox_Flow_v2.unity";

    private static readonly StringBuilder Report = new StringBuilder();
    private static List<Transform> all = new List<Transform>();
    private static Transform world2D;
    private static Transform player3D, player2D;
    private static int problems;
    private static Scene curScene;

    [MenuItem("Tools/机关 v2/2. 只生成第一幕机关版", false, 2)]
    public static void RunMenu()
    {
        Run();
        EditorUtility.DisplayDialog("第一幕", problems == 0 ? "已生成：" + DstPath : problems + " 处问题", "好");
    }

    public static void RunBatch() { Run(); }

    public static void Run()
    {
        Report.Clear();
        problems = 0;

        Scene scene = EditorSceneManager.OpenScene(SrcPath, OpenSceneMode.Single);
        curScene = scene;

        // 幂等：删掉上一次生成的产物（对象 + 组件），避免叠加两份机关
        CleanupGenerated(scene);
        EditorSceneManager.SaveScene(scene, DstPath);

        all.Clear();
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            if (root.name == "2DWorld") world2D = root.transform;
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true)) all.Add(t);
        }

        player3D = Find3D("Player3D");
        player2D = Find2D("Player2D");

        Report.AppendLine("===== 第一幕机关接入 =====");
        Report.AppendLine("输出: " + DstPath + "（原地清理后重新生成）");
        Report.AppendLine("玩家: 3D=" + NameOf(player3D) + " 2D=" + NameOf(player2D));

        GameObject rigRoot = new GameObject("MechanismRigs_Act1");

        GrowthBridgeMechanism growth = BuildTree(rigRoot.transform, out Vector3 treeSpot);
        GrowthBridgeMechanism growth302 = BuildTree3(rigRoot.transform, out Vector3 treeSpot302);
        GearPairMechanism gear = BuildGears(rigRoot.transform, out MechanismGate gate, out Vector3 leverSpot);

        // 白模缺口补丁（只在副本里加，不改原场景）
        BuildSplitBridgePatch();
        FlattenPastMidCross();
        // BuildTierSteps();   // 策划：删掉这两个中继台阶
        FixPastToRealityMappings();
        MechanismGate gate201 = BuildChain(out MechanismPlate plate201, out ChainWeightMechanism chain201);   // 2.01 砍链配重
        BuildShieldGuard();                                                // 2.02 正面盾巡卫
        BuildPrism2(rigRoot.transform);                                    // 2.03 聚光棱镜 + 碎片二
        BuildEcho2(rigRoot.transform);                                     // 2.05 残影双开 + 出口门
        BuildLaser3(rigRoot.transform);                                    // 3.01 异面立柱躲扫描
        MechanismGate gate303 = BuildSeal23(rigRoot.transform, growth302, out GearPairMechanism seal2, out MirrorSliderMechanism seal3, out SealAndGate seals,
            out Vector3 seal2Pos, out Vector3 seal3Pos);
        MirrorSliderMechanism prism203 = FindPrism();

        BuildGuards();         // 1.04 两个静滞巡卫（只做"能砍死"，无 AI）
        BuildFragment(rigRoot.transform);   // 1.06 碎片一：拾取后解锁二段跳
        EnsurePlayerAttack();  // 白模的 Player3D 上没挂 PlayerAttack，左键根本不攻击
        VerifyReachability();

        BuildCollectiblesAndCheckpoints(rigRoot.transform);   // 手稿收集 + 每场景存档点


        // HUD + 传送
        GameObject hudGo = new GameObject("Act1Hud");
        Act1Hud hud = hudGo.AddComponent<Act1Hud>();
        hud.growth = growth;
        hud.growth302 = growth302;
        hud.gear = gear;
        hud.gate = gate;
        hud.plate201 = plate201;
        hud.gate201 = gate201;
        hud.chain = chain201;
        hud.prism = prism203;
        hud.seals = seals;
        hud.gate303 = gate303;

        Act1Teleport tp = hudGo.AddComponent<Act1Teleport>();
        tp.player3D = player3D;
        tp.player2D = player2D;

        // 按机关分站的传送点（数字键 1~9）
        List<string> spotNames = new List<string>();
        List<Vector3> spotPos = new List<Vector3>();
        AddSpot(spotNames, spotPos, "1.03 树苗", "Sprout_And_Stump");
        AddSpot(spotNames, spotPos, "1.04 静滞巡卫", "Sentinel_A");
        AddSpot(spotNames, spotPos, "1.05 拉杆/齿轮", "Central_Lever");
        AddSpot(spotNames, spotPos, "1.06 碎片一", "Fragment_01");
        // 2.01 的链条挂在 8 m 高处，用链条坐标传送会掉到半空；改成站到承接平台上、离可砍点 1.7 m
        spotNames.Add("2.01 砍链配重");
        spotPos.Add(new Vector3(245.8f, 6.0f, 5.3f));
        AddSpot(spotNames, spotPos, "2.02 盾巡卫", "Shield_Sentinel_Staging");
        AddSpot(spotNames, spotPos, "2.03 棱镜手轮", "Prism_Wheel");
        AddSpot(spotNames, spotPos, "2.03 碎片二", "Fragment_02");
        AddSpot(spotNames, spotPos, "2.05 A板(2D)", "A_Past_Clone_Plate");
        AddSpot(spotNames, spotPos, "2.05 B板(3D)", "B_Reality_Exit_Plate");
        AddSpot(spotNames, spotPos, "3.01 躲激光掩体", "Laser_Cover_Left_Column");
        AddSpot(spotNames, spotPos, "3.02 浇水树苗", "Watering_Can_And_Sprout");
        spotNames.Add("3.03 第二封印拉杆齿轮");
        spotPos.Add(seal2Pos);   // 第二封印站台实际位置（随白模地面高度）
        spotNames.Add("3.03 第三封印棱镜");
        spotPos.Add(seal3Pos);   // 第三封印棱镜实际位置（随白模地面高度）

        tp.spotNames = spotNames.ToArray();
        tp.spots = spotPos.ToArray();
        Report.AppendLine("传送点: " + spotPos.Count + " 个（数字键 1~" + spotPos.Count + "）");
        for (int i = 0; i < spotNames.Count; i++)
        {
            Report.AppendLine("  " + (i + 1) + " " + spotNames[i] + "  " + spotPos[i].ToString("F1"));
        }

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        AssetDatabase.Refresh();

        Report.AppendLine("结论: " + (problems == 0 ? "第一幕两个机关已接线" : problems + " 处问题"));
        Debug.Log(Report.ToString());
    }

    // ---------------- 1.03 十年树木 ----------------
    private static GrowthBridgeMechanism BuildTree(Transform parent, out Vector3 spot)
    {
        Report.AppendLine("--- 1.03 十年树木 ---");

        Transform sprout = Find2D("Sprout_And_Stump");
        Transform can = Find2D("Watering_Can");
        Transform glass = Find2D("Past_Glass_Barrier");
        Transform bridge = Find3D("Living_Tree_Ramp_Reality");

        spot = sprout != null ? sprout.position : Vector3.zero;

        if (sprout == null || bridge == null)
        {
            Report.AppendLine("  锚点缺失: sprout=" + NameOf(sprout) + " bridge=" + NameOf(bridge));
            problems++;
            return null;
        }

        GameObject rig = new GameObject("Mech_103_GrowthBridge");
        rig.transform.SetParent(parent, false);
        rig.transform.position = sprout.position;

        GrowthBridgeMechanism gb = rig.AddComponent<GrowthBridgeMechanism>();
        gb.player = player3D;
        gb.player2D = player2D;
        gb.sapling = sprout;
        gb.wateringCan = can;
        gb.glassWall = glass;
        FixGlassLayer(glass);                      // 玻璃必须在 Wall 层才挡得住 2D 玩家
        gb.glassCollider = glass != null ? glass.GetComponent<Collider>() : null;
        gb.glassCollider2D = glass != null ? glass.GetComponent<Collider2D>() : null;
        gb.bridge3D = bridge;
        gb.bridgeCollider = bridge.GetComponent<Collider>();
        gb.extraBridgeColliders = bridge.GetComponentsInChildren<Collider>(true);

        Report.AppendLine("  树苗(2D) " + Pos(sprout) + " / 花洒(2D) " + Pos(can));
        Report.AppendLine("  玻璃(2D) " + Pos(glass) + "  2D碰撞体=" + (gb.glassCollider2D != null ? gb.glassCollider2D.GetType().Name : "无"));
        Report.AppendLine("  树桥(3D) " + Pos(bridge) + "  碰撞体数量=" + gb.extraBridgeColliders.Length);
        return gb;
    }

    // ---------------- 1.05 双墙齿轮 ----------------
    private static GearPairMechanism BuildGears(Transform parent, out MechanismGate gate, out Vector3 leverSpot)
    {
        Report.AppendLine("--- 1.05 双墙齿轮 ---");
        gate = null;
        leverSpot = Vector3.zero;

        Transform gL = Find3D("Gear_Left");
        Transform gR = Find3D("Gear_Right");
        Transform gL2 = Find2D("Gear_Left");
        Transform gR2 = Find2D("Gear_Right");
        Transform lever = Find3D("Central_Lever");
        Transform lintel = Find3D("Double_Lock_Gate_Lintel");

        if (gL == null || gR == null)
        {
            Report.AppendLine("  锚点缺失: Gear_Left / Gear_Right");
            problems++;
            return null;
        }

        leverSpot = lever != null ? lever.position : gL.position;

        GameObject rig = new GameObject("Mech_105_GearPair");
        rig.transform.SetParent(parent, false);
        rig.transform.position = gL.position;

        GearPairMechanism gp = rig.AddComponent<GearPairMechanism>();
        gp.driverGear = gL;
        gp.drivenGear = gR;
        gp.driver2D = gL2;
        gp.driven2D = gR2;
        gp.autoFitRadiusFrom2D = true;

        float d3 = Vector3.Distance(gL.position, gR.position);
        float d2 = (gL2 != null && gR2 != null)
            ? Vector2.Distance(new Vector2(gL2.position.x, gL2.position.y), new Vector2(gR2.position.x, gR2.position.y))
            : -1f;
        Report.AppendLine("  齿轮 3D 间距 " + d3.ToString("F1") + " m / 2D 间距 "
            + (d2 < 0 ? "无副本" : d2.ToString("F2") + " m → 半径 " + (d2 * 0.5f).ToString("F2")));

        if (lever != null)
        {
            MechanismLever ml = lever.gameObject.AddComponent<MechanismLever>();
            ml.pivot = lever;
            ml.player = player3D;
            ml.player2D = player2D;
            if (ml.onPulled == null) ml.onPulled = new UnityEvent();
            UnityEventTools.AddPersistentListener(ml.onPulled, gp.ToggleDriver);
            Report.AppendLine("  拉杆 " + Pos(lever) + "（3D 按 E，4 m 内）");
        }

        if (lintel != null)
        {
            float floorY = FloorBelow(lintel.position, lintel.position.y - 3f);
            gate = BuildGate(parent, "Gate_105_DoubleLock", lintel, floorY, "M_3D_Lift_Gate_Door_Lift").GetComponent<MechanismGate>();

            if (gp.onCompleted == null) gp.onCompleted = new UnityEvent();
            UnityEventTools.AddPersistentListener(gp.onCompleted, gate.Open);

            Report.AppendLine("  出口门 底边 y=" + floorY.ToString("F2") + "（横跨走廊 + 空气墙，Wall 层）");
        }

        return gp;
    }

    // ---------------- 1.06 断桥：补 2D 连贯桥 ----------------
    // 白模现状：3D 左桥 X[144.5,155.4]、右桥 X[186.3,194.0]，中间空 30.9 m；
    //           2D 的 Split_Straight_Past 只有 X[144.5,155.4]，所以切 2D 也过不去。
    // 设计意图是"2D 连成平路"，这里在 2D 世界补一段连接桥（带 BoxCollider2D）。
    private static void BuildSplitBridgePatch()
    {
        Report.AppendLine("--- 1.06 错位断桥（补 2D 连接桥）---");
        Report.AppendLine("  已取消 2D 连接桥（策划：不要那块二维黑方块）");

    }
    // ---------------- 温室跳台：按 1.6 m 跳跃高度插入中继台阶 ----------------
    private static void BuildTierSteps()
    {
        if (true) return;   // 策划要求：不生成中继台阶
        Report.AppendLine("--- 温室跳台（补中继台阶）---");

        // 白模实测：Tier01 顶 4.00 (X≤203) → Tier02 顶 5.92 (X≥208.5)：高差 1.92 m、水平 5.5 m，跳不过去
        //           Tier02 顶 5.92 (X≤214) → Tier03 顶 6.00 (X≥219.5)：水平 5.5 m，也够不着
        AddStep("Step_Tier01_02", 205.75f, 4.96f, 3f);
        AddStep("Step_Tier02_03", 216.75f, 5.96f, 3f);

        Report.AppendLine("  台阶 A: X=205.75 顶面 4.96（Tier01 +0.96，间距 1.25）");
        Report.AppendLine("  台阶 B: X=216.75 顶面 5.96（Tier02 之后 +0.04，间距 1.25）");
    }

    private static GameObject AddStep(string name, float x, float topY, float width)
    {
        GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = name;
        go.transform.SetParent(null, false);
        go.transform.position = new Vector3(x, topY - 0.4f, 0f);
        go.transform.localScale = new Vector3(width, 0.8f, 4f);
        SetGroundLayer(go);

        // 用白模台阶的材质，避免默认灰材质看起来像"黑方块"
        // 用白模台阶"顶面"的亮色材质（Ivory - walking edge），和地面同色，不再是深灰块
        Renderer srcR = null;
        foreach (string refName in new[] { "Conservatory_Tier_01_Crown", "Conservatory_Tier_02_Crown", "Conservatory_Tier_01" })
        {
            Transform rf = Find3D(refName);
            if (rf == null) continue;
            Renderer rr = rf.GetComponentInChildren<Renderer>(true);
            if (rr != null && rr.sharedMaterial != null) { srcR = rr; break; }
        }
        Renderer ownR = go.GetComponent<Renderer>();
        if (ownR != null && srcR != null && srcR.sharedMaterial != null) ownR.sharedMaterial = srcR.sharedMaterial;
        return go;
    }

    /// <summary>生成的平台必须放到 Ground 层，否则玩家探地检测（CapsuleCast groundLayer）判定不到，等于踩空。</summary>
    private static void SetGroundLayer(GameObject go)
    {
        int layer = LayerMask.NameToLayer("Ground");
        if (layer < 0) layer = 6;
        foreach (Transform t in go.GetComponentsInChildren<Transform>(true))
        {
            t.gameObject.layer = layer;
        }
    }

    // ---------------- 1.06：把 2D 里那块抬高的实心块放平 ----------------
    // 扫描结果：2D 世界 x=156..161 的 Split_mid_cross_2_Past 顶面 6.44、且在 Wall 层，
    // 比桥面高 2.44 m，正好压在新补的连接桥上 —— 2D 也因此走不过去。
    // 处理：把它整体降到"顶面 = 桥面 4.00"，并改到 Ground 层（3D 那块保持原样，仍然是断的）。
    private static void FlattenPastMidCross()
    {
        Report.AppendLine("--- 1.06 放平 2D 中段实心块 ---");

        const float deckY = 4.0f;
        int layer = LayerMask.NameToLayer("Ground");
        if (layer < 0) layer = 6;

        foreach (string name in new[] { "Split_mid_cross_2_Past", "Split_mid_cross_1_Past" })
        {
            Transform t = Find2D(name);
            if (t == null) { Report.AppendLine("  " + name + " 不存在，跳过"); continue; }

            Collider2D c2 = t.GetComponent<Collider2D>();
            float top = c2 != null ? c2.bounds.max.y : t.position.y;
            float delta = top - deckY;

            if (delta > 0.05f)
            {
                t.position -= new Vector3(0f, delta, 0f);
                Report.AppendLine("  " + name + " 顶面 " + top.ToString("F2") + " → " + deckY.ToString("F2")
                    + "（下降 " + delta.ToString("F2") + " m）");
            }
            else
            {
                Report.AppendLine("  " + name + " 顶面 " + top.ToString("F2") + "，无需调整");
            }

            foreach (Transform k in t.GetComponentsInChildren<Transform>(true)) k.gameObject.layer = layer;
        }
    }

    // ---------------- 2D→3D 映射（Import3D） ----------------
    // Yowei 的 2D→3D 切换（PlayerCenter.TryFindRealityLanding）要求：
    //   脚下那块 2D 碰撞体必须挂 Import3D，并且能用它的 object3D 找到 3D 落脚点，否则按 Q 静默拒绝。
    // 白模第一幕的 2D 平台大多没有这个映射，这里按"同名 3D → X 最近 3D"补齐（只补 X ≤ 230 的第一幕区域）。
    private static void FixPastToRealityMappings()
    {
        Report.AppendLine("--- 2D→3D 映射（Import3D）---");

        if (world2D == null) { Report.AppendLine("  没有 2DWorld"); problems++; return; }

        List<Transform> threeD = new List<Transform>();
        foreach (Transform t in all)
        {
            if (world2D != null && t.IsChildOf(world2D)) continue;
            if (t.GetComponent<Collider>() == null) continue;
            if (t.position.x > 230f) continue;
            threeD.Add(t);
        }

        int added = 0, already = 0, failed = 0;

        foreach (Transform t in all)
        {
            if (!t.IsChildOf(world2D)) continue;
            if (t.position.x > 230f) continue;

            Collider2D c2 = t.GetComponent<Collider2D>();
            if (c2 == null) continue;

            GameObject go = t.gameObject;
            Import3D imp = go.GetComponent<Import3D>();
            if (imp != null && imp.object3D != null) { already++; continue; }
            if (imp == null) imp = go.AddComponent<Import3D>();

            // 1) 同名 3D
            Transform target = null;
            foreach (Transform c in threeD)
            {
                if (c.name == t.name) { target = c; break; }
            }

            // 2) X 最近的 3D 平台
            if (target == null)
            {
                float best = 12f;
                foreach (Transform c in threeD)
                {
                    float dx = Mathf.Abs(c.position.x - t.position.x);
                    if (dx < best) { best = dx; target = c; }
                }
            }

            if (target != null)
            {
                imp.object3D = target.gameObject;
                added++;
            }
            else failed++;
        }

        // 我补的连接桥：明确指向右断桥，保证在 2D 上按 Q 能回到 3D 的右桥
        GameObject connector = null;
        foreach (Transform t in world2D) if (t.name == "Split_Connector_Past_2D") connector = t.gameObject;
        if (connector != null)
        {
            Transform right = null;
            foreach (Transform c in threeD) if (c.name == "Split_Right_Reality") { right = c; break; }
            if (right != null)
            {
                Import3D imp = connector.GetComponent<Import3D>();
                if (imp == null) imp = connector.AddComponent<Import3D>();
                imp.object3D = right.gameObject;
                Report.AppendLine("  连接桥 Import3D → " + right.name);
            }
        }

        Report.AppendLine("  Import3D 新增 " + added + " 个 / 已存在 " + already + " 个 / 找不到 3D 目标 " + failed + " 个");
    }

    // ---------------- 校验：碰撞体真实跨度 + 图层 ----------------
    private static void VerifyReachability()
    {
        Report.AppendLine("--- 校验（以碰撞体为准，不是渲染包围盒）---");
        Physics.SyncTransforms();
        Physics2D.SyncTransforms();

        float jumpH = 1.6f;
        string[] order = { "Split_Left_Reality", "Split_Connector_Past_2D", "Split_Right_Reality",
                           "Conservatory_Tier_01", "Step_Tier01_02", "Conservatory_Tier_02", "Step_Tier02_03", "Conservatory_Tier_03" };

        float prevTop = float.NaN, prevMaxX = float.NaN;

        foreach (string n in order)
        {
            Transform t = null;
            foreach (Transform c in all) if (c.name == n) { t = c; break; }
            if (t == null)
            {
                // 新生成的对象不在 all 里，直接按名字找
                GameObject[] roots = curScene.GetRootGameObjects();
                foreach (GameObject r in roots)
                {
                    Transform f = r.transform.Find(n);
                    if (f != null) { t = f; break; }
                }
                if (t == null)
                {
                    GameObject found = GameObject.Find(n);
                    if (found != null) t = found.transform;
                }
            }
            if (t == null) { Report.AppendLine("  " + n + " 找不到"); continue; }

            Bounds b;
            Collider c3 = t.GetComponent<Collider>();
            Collider2D c2 = t.GetComponent<Collider2D>();
            if (c3 != null) b = c3.bounds;
            else if (c2 != null) b = c2.bounds;
            else
            {
                Renderer r0 = t.GetComponent<Renderer>();
                b = r0 != null ? r0.bounds : new Bounds(t.position, Vector3.zero);
            }

            string gapInfo = "";
            if (!float.IsNaN(prevTop))
            {
                float dh = b.max.y - prevTop;
                float gap = b.min.x - prevMaxX;
                string verdict = (dh <= jumpH + 0.01f) ? "高度 OK" : "⚠ 高度超跳";
                gapInfo = string.Format("  Δh={0:F2} 间距={1:F2} [{2}]", dh, gap, verdict);
            }

            Report.AppendLine(string.Format("  {0,-26} 顶 y={1:F2} X[{2:F1},{3:F1}] layer={4}({5}){6}",
                n, b.max.y, b.min.x, b.max.x, t.gameObject.layer,
                LayerMask.LayerToName(t.gameObject.layer), gapInfo));

            prevTop = b.max.y;
            prevMaxX = b.max.x;
        }
    }

    // ---------------- 2.01 砍链配重 ----------------
    // 链条必须实现 GetHit（你们的 PlayerAttack 打 TakeDamage），且碰撞体挂在同一 GameObject 上，
    // 否则左键打过去什么都拿不到 —— 这就是"砍不断"的原因。
    private static MechanismGate BuildChain(out MechanismPlate plateOut, out ChainWeightMechanism chainOut)
    {
        plateOut = null;
        chainOut = null;
        Report.AppendLine("--- 2.01 砍链配重 ---");

        Transform chain = Find3D("Workshop_Cuttable_Chain_3D");
        Transform weight = Find3D("Counterweight");
        Transform plate = Find3D("Weight_Pressure_Plate");
        Transform lintel = Find3D("Counterweight_Gate_Lintel");

        if (chain == null || weight == null || plate == null)
        {
            Report.AppendLine("  锚点缺失: chain=" + NameOf(chain) + " weight=" + NameOf(weight) + " plate=" + NameOf(plate));
            problems++;
            return null;
        }

        // 链条碰撞体：没有就按渲染包围盒补一个（攻击用的是 OverlapSphere）
        Collider chainCol = chain.GetComponent<Collider>();
        if (chainCol == null)
        {
            Bounds b = new Bounds(chain.position, Vector3.zero);
            bool has = false;
            foreach (Renderer r in chain.GetComponentsInChildren<Renderer>(true))
            {
                if (!has) { b = r.bounds; has = true; }
                else b.Encapsulate(r.bounds);
            }
            BoxCollider bc = chain.gameObject.AddComponent<BoxCollider>();
            if (has) { bc.center = chain.InverseTransformPoint(b.center); bc.size = b.size; }
            chainCol = bc;
            Report.AppendLine("  给链条补了 BoxCollider，尺寸 " + (has ? b.size.ToString("F2") : "默认"));
        }

        // 配重刚体 + 关节 + 实体碰撞体（没有碰撞体会直接穿过所有平台）
        Rigidbody rb = weight.GetComponent<Rigidbody>();
        if (rb == null) rb = weight.gameObject.AddComponent<Rigidbody>();
        rb.mass = 8f;
        rb.isKinematic = true;
        rb.useGravity = false;

        BoxCollider wc = weight.GetComponent<BoxCollider>();
        if (wc == null) wc = weight.gameObject.AddComponent<BoxCollider>();
        wc.isTrigger = false;

        Bounds wb = new Bounds(weight.position, Vector3.zero);
        bool hasBounds = false;
        foreach (Renderer r in weight.GetComponentsInChildren<Renderer>(true))
        {
            if (!hasBounds) { wb = r.bounds; hasBounds = true; }
            else wb.Encapsulate(r.bounds);
        }
        if (hasBounds)
        {
            wc.center = weight.InverseTransformPoint(wb.center);
            wc.size = wb.size;
        }
        else wc.size = new Vector3(1.6f, 1.6f, 1.6f);

        if (weight.GetComponent<FixedJoint>() == null) weight.gameObject.AddComponent<FixedJoint>();
        Report.AppendLine("  配重碰撞体: " + wc.size.ToString("F2") + "（实体，非 trigger）");

        MechanismWeight mw = weight.GetComponent<MechanismWeight>();
        if (mw == null) mw = weight.gameObject.AddComponent<MechanismWeight>();
        mw.weight = 2f;
        mw.activeIn = DimensionMode.Both;

        // 井底承接平台 + 触发压板
        // 策划案里配重正下方是"无底槽"，靠 2D 侧视对齐砸板；白模 3D 里配重下方确实什么都没有，
        // 所以这里在配重正下方补一块承接平台，并在其上方放触发板，让 3D 也能完成这一环。
        float catchY = plate.position.y;                    // 沿用原压板高度 6.0
        Vector3 shaft = new Vector3(weight.position.x, catchY, weight.position.z);

        GameObject floorGo = GameObject.CreatePrimitive(PrimitiveType.Cube);
        floorGo.name = "Plate_201_CatchFloor";
        floorGo.transform.SetParent(null, false);
        floorGo.transform.position = new Vector3(shaft.x, catchY - 0.3f, shaft.z);
        floorGo.transform.localScale = new Vector3(4f, 0.6f, 4f);
        SetGroundLayer(floorGo);

        GameObject triggerGo = new GameObject("Plate_201_UnderWeight");
        triggerGo.transform.SetParent(null, false);
        triggerGo.transform.position = new Vector3(shaft.x, catchY + 0.55f, shaft.z);
        BoxCollider tc = triggerGo.AddComponent<BoxCollider>();
        tc.isTrigger = true;
        tc.size = new Vector3(4f, 1.1f, 4f);

        MechanismPlate mp = triggerGo.AddComponent<MechanismPlate>();
        mp.activeIn = DimensionMode.Both;
        mp.requiredWeight = 1f;
        mp.plateVisual = floorGo.transform;

        Report.AppendLine("  井底承接平台: " + floorGo.transform.position.ToString("F2") + " 顶面 " + (catchY).ToString("F2"));
        Report.AppendLine("  触发压板: " + triggerGo.transform.position.ToString("F2"));

        // 链条逻辑（实现 GetHit）
        ChainWeightMechanism cm = chain.GetComponent<ChainWeightMechanism>();
        if (cm == null) cm = chain.gameObject.AddComponent<ChainWeightMechanism>();
        cm.weight = rb;
        cm.plate = mp;
        cm.plateTop = floorGo.transform;
        cm.chainVisual = chain;
        cm.cuttableIn = DimensionMode.Present3D;

        // 防止高速下落穿过薄板
        rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;

        // 砍断后需要一起消失的链环（白模里 A2_3D_Cuttable_Chain_01 才是可见链环）
        List<Transform> extras = new List<Transform>();
        foreach (Transform t in all)
        {
            if (t == chain) continue;
            if (t.name.IndexOf("Chain", System.StringComparison.OrdinalIgnoreCase) < 0) continue;
            if (Vector3.Distance(t.position, chain.position) > 6f) continue;
            extras.Add(t);
        }
        cm.extraVisuals = extras.ToArray();
        Report.AppendLine("  砍断后一并隐藏的链环: " + extras.Count + " 个"
            + (extras.Count > 0 ? "（" + string.Join(", ", extras.ConvertAll(t => t.name).ToArray()) + "）" : ""));

        Report.AppendLine("  链条 " + Pos(chain) + "（左键砍，3D 才断）");

        // 可砍点：策划要求"在 3D 沿陡坡走上平台，再砍断锁链"。
        // 白模的 CutGround (245.7, 11.8, 11.3) 就是那个平台，砍点在链子本体高度。
        Transform cutGround = Find3D("CutGround");
        float landingY = cutGround != null ? cutGround.position.y : chain.position.y - 2.5f;
        Vector3 cutPos = new Vector3(chain.position.x, chain.position.y - 0.4f, chain.position.z);

        GameObject proxy = new GameObject("Chain_CutPoint");
        proxy.transform.SetParent(chain, false);
        proxy.transform.position = cutPos;
        SphereCollider sc = proxy.AddComponent<SphereCollider>();
        sc.radius = 1.3f;   // 站在平台上挥砍就能打到
        ChainCutProxy cp = proxy.AddComponent<ChainCutProxy>();
        cp.target = cm;

        // 从平台垂下来的一截链子（视觉引导：告诉玩家"砍这里"）
        GameObject pull = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        pull.name = "Chain_PullEnd";
        pull.transform.SetParent(null, false);
        float pullTop = cutPos.y;
        float pullBottom = landingY + 0.6f;
        pull.transform.position = new Vector3(cutPos.x, (pullTop + pullBottom) * 0.5f, cutPos.z);
        pull.transform.localScale = new Vector3(0.16f, Mathf.Max(0.4f, (pullTop - pullBottom) * 0.5f), 0.16f);
        foreach (Collider c in pull.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);

        Report.AppendLine("  平台(CutGround) y=" + landingY.ToString("F2") + "，可砍点 " + cutPos.ToString("F2")
            + "（半径 1.3，站在平台上挥砍）+ 垂链到 " + pullBottom.ToString("F2"));
        // 下垂链子也要在砍断时消失
        List<Transform> allVisuals = new List<Transform>(cm.extraVisuals ?? new Transform[0]);
        allVisuals.Add(pull.transform);
        cm.extraVisuals = allVisuals.ToArray();

        Report.AppendLine("  配重 " + Pos(weight) + " / 原压板 " + Pos(plate));

        MechanismGate gate201 = null;
        if (lintel != null)
        {
            float floorY = FloorBelow(lintel.position, lintel.position.y - 3f);
            gate201 = BuildGate(null, "Gate_201_Counterweight", lintel, floorY, "A2_3D_Counterweight_Gate_Door_Lift_01").GetComponent<MechanismGate>();

            // 策划要求：门往 +X 挪到石框里，并把门扇宽度补到门洞宽度（不然能从两侧绕过去）
            Transform stoneFrame = Find3D("A2_3D_Counterweight_Gate_Stone_Frame_01");
            float doorX = stoneFrame != null ? stoneFrame.position.x : lintel.position.x;
            float openingW = 10.5f;
            if (stoneFrame != null)
            {
                Renderer[] sfr = stoneFrame.GetComponentsInChildren<Renderer>(true);
                if (sfr.Length > 0)
                {
                    Bounds sfb = sfr[0].bounds;
                    for (int si = 1; si < sfr.Length; si++) sfb.Encapsulate(sfr[si].bounds);
                    openingW = Mathf.Max(6f, sfb.size.z - 0.6f);
                }
            }

            if (gate201.doorPanel != null)
            {
                Vector3 dp = gate201.doorPanel.position;
                gate201.doorPanel.position = new Vector3(doorX, dp.y, dp.z);

                // 门扇在 Z 方向拉满门洞（只改 Z 缩放，形态不变）
                Renderer dr = gate201.doorPanel.GetComponentInChildren<Renderer>(true);
                if (dr != null && dr.bounds.size.z > 0.5f)
                {
                    float k = openingW / dr.bounds.size.z;
                    Vector3 ls = gate201.doorPanel.localScale;
                    gate201.doorPanel.localScale = new Vector3(ls.x, ls.y, ls.z * k);
                }
            }
            if (gate201.doorPanel2D != null)
            {
                Vector3 dp2 = gate201.doorPanel2D.position;
                gate201.doorPanel2D.position = new Vector3(doorX, dp2.y, dp2.z);
            }

            Report.AppendLine("  2.01 门扇挪到石框 X=" + doorX.ToString("F1") + "，门扇宽度拉到 " + openingW.ToString("F1") + " m");

            if (cm.onSolved == null) cm.onSolved = new UnityEvent();
            UnityEventTools.AddPersistentListener(cm.onSolved, gate201.Open);

            // 3D 承接板只做物理承托，不再直接开门：过关必须由 2D 压力板确认
            mp.onPressed = mp.onPressed ?? new UnityEvent();   // 保留事件，不接门

            // ── 2D 世界那套：重物投影落到 2D 压力板才过关（策划口径）──
            Transform plate2DAnchor = Find2D("Weight_Pressure_Plate");
            Transform weight2DAnchor = Find2D("Counterweight");

            if (plate2DAnchor != null && weight2DAnchor != null)
            {
                MechanismPlate2D mp2 = plate2DAnchor.GetComponent<MechanismPlate2D>();
                if (mp2 == null) mp2 = plate2DAnchor.gameObject.AddComponent<MechanismPlate2D>();
                mp2.label = "2.01 二维压力板";
                mp2.surfaceY = plate2DAnchor.position.y;
                mp2.halfWidth = 2f;
                mp2.tolerance = 0.35f;
                mp2.weight = weight2DAnchor;

                Renderer[] p2rs = plate2DAnchor.GetComponentsInChildren<Renderer>(true);
                if (p2rs.Length > 0) mp2.plateVisual = p2rs[0];

                cm.plate2D = mp2;

                // 2D 配重自己驱动下落（不依赖 3D 同步，避免层级/绑定导致不动）
                WeightDrop2D drop2D = weight2DAnchor.GetComponent<WeightDrop2D>();
                if (drop2D == null) drop2D = weight2DAnchor.gameObject.AddComponent<WeightDrop2D>();
                drop2D.source = cm;

                Renderer[] w2rs = weight2DAnchor.GetComponentsInChildren<Renderer>(true);
                float halfH2D = 1f;
                bool first2D = true;
                Bounds b2d = new Bounds(weight2DAnchor.position, Vector3.zero);
                foreach (Renderer wr in w2rs)
                {
                    if (!wr.enabled) continue;   // 只用可见网格，占位网格太大
                    if (first2D) { b2d = wr.bounds; first2D = false; }
                    else b2d.Encapsulate(wr.bounds);
                }
                if (!first2D) halfH2D = Mathf.Max(0.3f, b2d.extents.y);
                drop2D.stopY = mp2.surfaceY + halfH2D;
                drop2D.speed = 7f;

                if (mp2.onPressed == null) mp2.onPressed = new UnityEvent();
                UnityEventTools.AddPersistentListener(mp2.onPressed, gate201.Open);

                Report.AppendLine("  2D 压力板 " + Pos(plate2DAnchor) + " / 2D 配重 " + Pos(weight2DAnchor));
                Report.AppendLine("  过关条件：3D 砍链 → 2D 配重自己落到 2D 压力板 → 切 2D 确认后开门");
            }
            else Report.AppendLine("  ⚠ 缺 2D 压力板/配重（Weight_Pressure_Plate / Counterweight）");
            Report.AppendLine("  门底边 y=" + floorY.ToString("F2") + "（横跨走廊 + 空气墙，Wall 层）");
        }

        plateOut = mp;
        chainOut = cm;
        return gate201;
    }

    /// <summary>
    /// 白模的 Player3D 上没挂 PlayerAttack（实测 ×0），所以左键完全不会产生攻击判定。
    /// 这里只是把他们的组件挂上去（不改脚本），并让 point 指向玩家自己。
    /// </summary>
    private static void EnsurePlayerAttack()
    {
        Report.AppendLine("--- 玩家攻击组件 ---");

        if (player3D == null) { Report.AppendLine("  找不到 Player3D"); problems++; return; }

        PlayerAttack pa = player3D.GetComponent<PlayerAttack>();
        if (pa == null)
        {
            pa = player3D.gameObject.AddComponent<PlayerAttack>();
            Report.AppendLine("  已给 Player3D 挂上 PlayerAttack（左键攻击）");
        }
        else Report.AppendLine("  PlayerAttack 已存在");

        if (pa.point == null) pa.point = player3D;

        // PlayerAttack 自己找 PlayerController3D，这里把引用直接给上更稳
        if (player3D.GetComponent<PlayerController3D>() == null)
            Report.AppendLine("  ⚠ Player3D 上没有 PlayerController3D");
    }

    /// <summary>
    /// 建门：门是"横跨走廊"的挡板（薄在前进方向 X、宽在 Z），并且带一道覆盖整条走廊的空气墙。
    /// 全部放 Wall 层 —— 玩家的撞墙检测只认 Wall；放 Ground 会被当成可以站的平台。
    // ------------------------------------------------------------------
    // 门：只用"实体门扇"。各展厅白模自带门扇（M_3D_Lift_Gate_Door_Lift 等），
    // 机关完成后把门扇整体向上抬开，碰撞体跟着走；2D 世界那一扇也跟着抬。
    // 不再放任何隐形空气墙。
    // ------------------------------------------------------------------
    private static GameObject BuildGate(Transform parent, string name, Transform lintel, float floorY,
        string doorMeshName = null, float widthOverride = 0f)
    {
        // 门洞尺寸按门框（Jamb）实测，没有门框才用默认
        float width = MeasureGateWidth(lintel, widthOverride > 0f ? widthOverride : 8f);
        float height = MeasureGateHeight(lintel, 6f);

        GameObject root = new GameObject(name);
        root.transform.SetParent(parent, false);
        root.transform.position = new Vector3(lintel.position.x, floorY, lintel.position.z);

        GameObject panel = null;

        // ① 优先用白模自带的门扇（位置保持原样，只补碰撞体）
        if (!string.IsNullOrEmpty(doorMeshName))
        {
            Transform whiteDoor = Find3D(doorMeshName);
            if (whiteDoor != null)
            {
                panel = whiteDoor.gameObject;
                // 白模门扇可能被之前的构建挪过：每次强制回到本门的门框位置
                whiteDoor.position = new Vector3(lintel.position.x, whiteDoor.position.y, 0f);
                EnsureDoorCollider(panel);
                Report.AppendLine("  门扇用白模原件: " + doorMeshName + " @ " + whiteDoor.position.ToString("F1")
                    + "（门洞 " + width.ToString("F1") + "×" + height.ToString("F1") + "）");
            }
        }

        // ② 没有原门扇（例如天象厅巨门）才复制一个
        if (panel == null)
        {
            Transform doorModel = Find3D("A2_3D_Echo_Double_Lock_Door_Lift_05");
            if (doorModel != null)
            {
                panel = Object.Instantiate(doorModel.gameObject, root.transform);
                panel.name = "Panel";
                panel.transform.rotation = Quaternion.identity;
                PanelFit(panel, height, width,
                    root.transform.position + Vector3.up * (height * 0.5f));
                EnsureDoorCollider(panel);
                Report.AppendLine("  门扇（复制模型）: " + width.ToString("F1") + "×" + height.ToString("F1"));
            }
            else
            {
                panel = GameObject.CreatePrimitive(PrimitiveType.Cube);
                panel.name = "Panel";
                panel.transform.SetParent(root.transform, false);
                panel.transform.position = root.transform.position + Vector3.up * (height * 0.5f);
                panel.transform.localScale = new Vector3(0.4f, height, width);
            }
        }

        // 白模把门扇渲染器关掉了（所以场景里看不到门）：这里统一打开
        if (panel != null)
        {
            int shown = 0;
            foreach (Renderer r in panel.GetComponentsInChildren<Renderer>(true))
            {
                if (!r.enabled) shown++;
                r.enabled = true;
            }
            if (shown > 0) Report.AppendLine("    门扇渲染器打开: " + shown + " 个");
        }

        int wall = LayerMask.NameToLayer("Wall");
        if (wall < 0) wall = 8;
        if (panel != null) panel.layer = wall;

        MechanismGate mg = root.AddComponent<MechanismGate>();
        mg.doorPanel = panel != null ? panel.transform : root.transform;
        mg.openOffset = new Vector3(0f, height + 1.5f, 0f);
        mg.disableCollidersOnOpen = false;

        // ③ 2D 世界那一扇：同名把 _3D_ 换成 _2D_；没有就复制一扇（可见门扇，不是空气墙）
        string door2DName = string.IsNullOrEmpty(doorMeshName) ? null : doorMeshName.Replace("_3D_", "_2D_");
        Transform whiteDoor2D = string.IsNullOrEmpty(door2DName) ? null : Find2D(door2DName);

        if (whiteDoor2D != null)
        {
            EnsureDoorCollider2D(whiteDoor2D.gameObject);
                whiteDoor2D.position = new Vector3(lintel.position.x, whiteDoor2D.position.y, whiteDoor2D.position.z);
            mg.doorPanel2D = whiteDoor2D;
                whiteDoor2D.gameObject.layer = wall;   // 2D 玩家只和 Wall 层碰撞
                foreach (Collider2D c2 in whiteDoor2D.GetComponentsInChildren<Collider2D>(true)) c2.enabled = true;
                foreach (Renderer r2 in whiteDoor2D.GetComponentsInChildren<Renderer>(true)) r2.enabled = true;
            Report.AppendLine("    2D 门扇: " + door2DName);
        }
        else
        {
            Transform model2D = Find2D("A2_2D_Counterweight_Gate_Door_Lift_01");
            if (model2D != null)
            {
                GameObject p2 = Object.Instantiate(model2D.gameObject, root.transform);
                p2.name = "Panel2D";
                foreach (Collider c in p2.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
                foreach (MonoBehaviour mb in p2.GetComponentsInChildren<MonoBehaviour>(true)) Object.DestroyImmediate(mb);
                p2.transform.rotation = Quaternion.identity;
                PanelFit(p2, height, 0.9f,
                    new Vector3(root.transform.position.x, root.transform.position.y + height * 0.5f, 200.8f));
                EnsureDoorCollider2D(p2);
                mg.doorPanel2D = p2.transform;
                p2.layer = wall;
                foreach (Collider2D c2 in p2.GetComponentsInChildren<Collider2D>(true)) c2.enabled = true;
                foreach (Renderer r2 in p2.GetComponentsInChildren<Renderer>(true)) r2.enabled = true;
                Report.AppendLine("    2D 门扇（自动补）: Panel2D");
            }
        }

        return root;
    }

    /// <summary>按门框两根 Jamb 的间距量出通行宽度。</summary>
    private static float MeasureGateWidth(Transform lintel, float fallback)
    {
        float minZ = float.MaxValue, maxZ = float.MinValue;
        int n = 0;
        foreach (Transform t in all)
        {
            if (t == null || t.name.IndexOf("Jamb", System.StringComparison.OrdinalIgnoreCase) < 0) continue;
            if (Mathf.Abs(t.position.x - lintel.position.x) > 1.5f) continue;
            minZ = Mathf.Min(minZ, t.position.z);
            maxZ = Mathf.Max(maxZ, t.position.z);
            n++;
        }
        if (n >= 2 && maxZ - minZ > 2f) return maxZ - minZ - 0.8f;
        return fallback;
    }

    /// <summary>按门框 Jamb 的高度量出门扇高度。</summary>
    private static float MeasureGateHeight(Transform lintel, float fallback)
    {
        float best = 0f;
        foreach (Transform t in all)
        {
            if (t == null || t.name.IndexOf("Jamb", System.StringComparison.OrdinalIgnoreCase) < 0) continue;
            if (Mathf.Abs(t.position.x - lintel.position.x) > 1.5f) continue;
            foreach (Renderer r in t.GetComponentsInChildren<Renderer>(true))
                best = Mathf.Max(best, r.bounds.size.y);
        }
        return best > 2f ? best : fallback;
    }

    /// <summary>给 2D 门扇补 BoxCollider2D（挡住 2D 侧的玩家），已有就不动。</summary>
    private static void EnsureDoorCollider2D(GameObject panel)
    {
        if (panel.GetComponentsInChildren<Collider2D>(true).Length > 0) return;

        Renderer[] rs = panel.GetComponentsInChildren<Renderer>(true);
        if (rs.Length == 0) return;

        Bounds b = rs[0].bounds;
        for (int i = 1; i < rs.Length; i++) b.Encapsulate(rs[i].bounds);

        BoxCollider2D bc = panel.AddComponent<BoxCollider2D>();
        bc.offset = panel.transform.InverseTransformPoint(b.center);
        bc.size = new Vector2(b.size.x, b.size.y);
    }
    private static void EnsureDoorCollider(GameObject panel)
    {
        if (panel.GetComponentsInChildren<Collider>(true).Length > 0) return;

        Renderer[] rs = panel.GetComponentsInChildren<Renderer>(true);
        if (rs.Length == 0) return;

        Bounds b = rs[0].bounds;
        for (int i = 1; i < rs.Length; i++) b.Encapsulate(rs[i].bounds);

        BoxCollider bc = panel.AddComponent<BoxCollider>();
        Vector3 ls = panel.transform.lossyScale;
        bc.center = panel.transform.InverseTransformPoint(b.center);
        bc.size = new Vector3(
            b.size.x / Mathf.Max(0.01f, ls.x),
            b.size.y / Mathf.Max(0.01f, ls.y),
            b.size.z / Mathf.Max(0.01f, ls.z));
    }

    /// <summary>把复制来的门模型缩放/对齐到目标门洞（高 h、宽 w），保持它以自身中心为基准。</summary>
    private static void PanelFit(GameObject panel, float h, float w, Vector3 targetCenter)
    {
        Renderer[] rs = panel.GetComponentsInChildren<Renderer>(true);
        if (rs.Length == 0) return;

        Bounds b = rs[0].bounds;
        for (int i = 1; i < rs.Length; i++) b.Encapsulate(rs[i].bounds);

        float sy = b.size.y > 0.01f ? h / b.size.y : 1f;
        float sz = b.size.z > 0.01f ? w / b.size.z : 1f;
        float s = Mathf.Min(sy, sz);

        panel.transform.localScale = panel.transform.localScale * s;
        Physics.SyncTransforms();

        rs = panel.GetComponentsInChildren<Renderer>(true);
        Bounds b2 = rs[0].bounds;
        for (int i = 1; i < rs.Length; i++) b2.Encapsulate(rs[i].bounds);

        panel.transform.position += targetCenter - b2.center;
    }

    /// <summary>2D 玻璃墙要放到 Wall 层，否则玩家的撞墙检测（只认 Wall）会直接穿过去。</summary>
    private static void FixGlassLayer(Transform glass)
    {
        if (glass == null) return;
        int wall = LayerMask.NameToLayer("Wall");
        if (wall < 0) wall = 8;

        foreach (Transform t in glass.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = wall;

        Collider2D c2 = glass.GetComponent<Collider2D>();
        if (c2 != null) c2.isTrigger = false;
        Collider c3 = glass.GetComponent<Collider>();
        if (c3 != null) c3.isTrigger = false;
    }

    // ---------------- 1.04 静滞巡卫（可击杀，无 AI） ----------------
    private static readonly string[] GuardNames = { "Sentinel_A", "Sentinel_B" };

    private static void BuildGuards()
    {
        Report.AppendLine("--- 1.04 静滞巡卫 ---");

        foreach (string n in GuardNames)
        {
            Transform t = Find3D(n);
            if (t == null) { Report.AppendLine("  " + n + " 不存在"); problems++; continue; }

            // 攻击命中用的碰撞体：做成 trigger，只让 OverlapSphere 打到，不挡玩家走路
            CapsuleCollider cc = t.GetComponent<CapsuleCollider>();
            if (cc == null) cc = t.gameObject.AddComponent<CapsuleCollider>();
            cc.isTrigger = true;
            cc.center = new Vector3(0f, 1f, 0f);
            cc.height = 2.2f;
            cc.radius = 0.65f;

            StaticGuard sg = t.GetComponent<StaticGuard>();
            if (sg == null) sg = t.gameObject.AddComponent<StaticGuard>();
            sg.hitPoints = 2;                       // 策划案：普通巡卫 2 刀

            // 外观：优先找同名子物体 Sentinel_Body
            Transform body = t.Find("Sentinel_Body");
            if (body != null) sg.body = body;
            else
            {
                // 没有任何外观就补一个胶囊，至少看得见、打得着
                bool hasRenderer = t.GetComponentInChildren<Renderer>(true) != null;
                if (!hasRenderer)
                {
                    GameObject vis = GameObject.CreatePrimitive(PrimitiveType.Capsule);
                    vis.name = "Sentinel_Body";
                    vis.transform.SetParent(t, false);
                    vis.transform.localPosition = new Vector3(0f, 1.1f, 0f);
                    vis.transform.localScale = new Vector3(0.9f, 1.1f, 0.9f);
                    Collider vc = vis.GetComponent<Collider>();
                    if (vc != null) Object.DestroyImmediate(vc);   // 外观不要碰撞，命中用上面那个 trigger
                    sg.body = vis.transform;
                    Report.AppendLine("  " + n + " 没有外观，补了一个胶囊体");
                }
            }

            Report.AppendLine("  " + n + " " + Pos(t) + " → StaticGuard（2 刀）");
        }
    }

    // ---------------- 1.06 碎片一（拾取解锁二段跳） ----------------
    private static void BuildFragment(Transform rigRoot)
    {
        Report.AppendLine("--- 1.06 碎片一【共鸣之眼】---");

        // 1) 玩家身上挂同学写的 PlayerPickup（按 E、半径 2 m 拾取）
        foreach (Transform p in new[] { player3D, player2D })
        {
            if (p == null) continue;
            if (p.GetComponent<PlayerPickup>() == null)
            {
                p.gameObject.AddComponent<PlayerPickup>();
                Report.AppendLine("  给 " + p.name + " 挂上 PlayerPickup");
            }
        }

        int wired = 0;
        foreach (bool is2D in new[] { false, true })
        {
            Transform frag = is2D ? Find2D("Fragment_01") : Find3D("Fragment_01");
            if (frag == null) continue;

            // 策划要求：碎片一挪到断桥之前、齿轮机关之后（拿到二段跳后再跳上石台）
            float fragFloor = FloorBelow(new Vector3(141.5f, 8f, 0f), 8f);
            frag.position = is2D
                ? new Vector3(141.5f, fragFloor + 1.2f, 200.58f)
                : new Vector3(141.5f, fragFloor + 1.2f, 0f);

            // 白模里碎片有 4 个渲染器只启用了 2 个（占位），这里全部打开，否则玩家看不到
            frag.gameObject.SetActive(true);
            foreach (Renderer rr in frag.GetComponentsInChildren<Renderer>(true)) rr.enabled = true;

            // 碎片一也立一根光柱：既方便找，拾取后自动隐藏
            GameObject frag1Beacon = new GameObject("Fragment_01_Beacon" + (is2D ? "_2D" : "_3D"));
            frag1Beacon.transform.SetParent(rigRoot, false);
            frag1Beacon.transform.position = frag.position;
            SolvedBeacon fb = frag1Beacon.AddComponent<SolvedBeacon>();
            fb.asFragmentBeacon = true;

            // 拾取判定用的碰撞体（trigger，不影响走路）
            if (is2D)
            {
                CircleCollider2D cc = frag.GetComponent<CircleCollider2D>();
                if (cc == null) cc = frag.gameObject.AddComponent<CircleCollider2D>();
                cc.isTrigger = true;
                cc.radius = 1.2f;
            }
            else
            {
                SphereCollider sc = frag.GetComponent<SphereCollider>();
                if (sc == null) sc = frag.gameObject.AddComponent<SphereCollider>();
                sc.isTrigger = true;
                sc.radius = 1.2f;
            }

            // PickupItem 必须挂在碎片本体：PlayerPickup 是用 hit.GetComponentInParent 找的
            PickupItem item = frag.GetComponent<PickupItem>();
            if (item == null) item = frag.gameObject.AddComponent<PickupItem>();

            // 用序列化字段把名字改成策划案里的（只改场景数据，不动他们的脚本）
            SerializedObject so = new SerializedObject(item);
            SerializedProperty nameProp = so.FindProperty("itemName");
            if (nameProp != null)
            {
                nameProp.stringValue = "共鸣之眼";
                so.ApplyModifiedPropertiesWithoutUndo();
                Report.AppendLine("  碎片名字已设为「共鸣之眼」");
            }

            // 解锁逻辑放独立观察者（碎片被 Destroy 后它还在），监听 item 变成 null
            GameObject watcher = new GameObject("Fragment" + (is2D ? "_2D" : "_3D") + "_Watcher");
            watcher.transform.SetParent(rigRoot, false);
            FragmentDoubleJump fdj = watcher.AddComponent<FragmentDoubleJump>();
            fdj.pickupTag = item;
            fdj.player3D = player3D;
            fdj.player2D = player2D;
            fdj.displayName = "共鸣之眼";
            fdj.hideOnPickup = false;      // 碎片由 PickupItem 自己 Destroy
            fb.watchPickup = fdj.pickupTag;   // 捡走即销毁光柱

            // 拾取后关掉光柱
            if (fdj.onPickedUp == null) fdj.onPickedUp = new UnityEvent();
            GameObject hider = new GameObject("HideFrag1Beacon" + (is2D ? "_2D" : "_3D"));
            hider.transform.SetParent(rigRoot, false);
            ActivateOnEvent hideAct = hider.AddComponent<ActivateOnEvent>();
            hideAct.target = frag1Beacon;
            hideAct.setActive = false;
            UnityEventTools.AddPersistentListener(fdj.onPickedUp, hideAct.Activate);

            Report.AppendLine("  " + (is2D ? "[2D] " : "[3D] ") + frag.name + " " + Pos(frag)
                + " → PickupItem（本体）+ 观察者解锁二段跳");
            wired++;
        }

        if (wired == 0) { Report.AppendLine("  找不到 Fragment_01"); problems++; }
    }

    // ---------------- 2.02 正面盾巡卫 ----------------
    private static void BuildShieldGuard()
    {
        Report.AppendLine("--- 2.02 正面盾巡卫 ---");

        Transform guard = Find3D("Shield_Sentinel_Staging");
        if (guard == null) { Report.AppendLine("  找不到 Shield_Sentinel_Staging"); problems++; return; }

        CapsuleCollider cc = guard.GetComponent<CapsuleCollider>();
        if (cc == null) cc = guard.gameObject.AddComponent<CapsuleCollider>();
        cc.isTrigger = true;
        cc.center = new Vector3(0f, 1.3f, 0f);
        cc.height = 2.8f;
        cc.radius = 1.0f;

        // 攻击判定也必须能打到身体：身体子物体上再挂一个宽一点的 trigger
        Transform gbody = guard.Find("Sentinel_Body");
        if (gbody != null && gbody.GetComponent<SphereCollider>() == null)
        {
            SphereCollider bs = gbody.gameObject.AddComponent<SphereCollider>();
            bs.isTrigger = true;
            bs.radius = 1.1f;
        }

        ShieldGuard sg = guard.GetComponent<ShieldGuard>();
        if (sg == null) sg = guard.gameObject.AddComponent<ShieldGuard>();
        sg.hitPoints = 2;
        sg.shieldHalfAngle = 60f;

        Transform body = guard.Find("Sentinel_Body");
        if (body != null) sg.body = body;

        // 面向 -X：玩家从低 X 方向过来正面撞盾，绕到 +X 背后才能砍
        guard.rotation = Quaternion.LookRotation(Vector3.left, Vector3.up);

        Report.AppendLine("  " + guard.name + " " + Pos(guard) + " 朝 -X（正面 120° 扇区弹刀）");
        Report.AppendLine("  2D 投影: " + NameOf(Find2D("Shield_Sentinel_2D_Projection")));

        // 可达性：守卫脚下有没有地面
        float guardFloor = RaycastFloor(guard.position);
        Report.AppendLine("  守卫 y=" + guard.position.y.ToString("F2") + "，脚下地面 y=" + guardFloor.ToString("F2")
            + (Mathf.Abs(guardFloor - guard.position.y) > 1.2f ? "  ⚠ 高差过大，玩家可能上不去" : "  ✅ 高度接近"));

        // 脚下太高就补一块站台，保证玩家能走到它面前
        if (guardFloor < guard.position.y - 1.2f)
        {
            GameObject platform = GameObject.CreatePrimitive(PrimitiveType.Cube);
            platform.name = "ShieldGuard_Platform";
            platform.transform.SetParent(null, false);
            platform.transform.position = new Vector3(
                guard.position.x, guard.position.y - 0.3f, guard.position.z + 2.5f);
            platform.transform.localScale = new Vector3(6f, 0.6f, 6f);
            SetGroundLayer(platform);
            Report.AppendLine("  已补站台: " + platform.transform.position.ToString("F2"));
        }
    }

    // ---------------- 2.03 聚光棱镜 + 碎片二 ----------------
    // 按策划案重做：3D 摇手轮 → 聚光镜沿竖轨逐档下降 → 与右墙水晶同高
    // → 切 2D 阳光束直射水晶导通 → 碎片二出现 → 拾取解锁【过去残影】
    private static MirrorSliderMechanism BuildPrism2(Transform parent)
    {
        Report.AppendLine("--- 2.03 聚光棱镜 ---");

        Transform wheel = Find3D("Prism_Wheel");
        Transform crystal = Find3D("Receiver_Crystal");
        Transform frag = Find3D("Fragment_02");
        Transform slider = Find3D("A2_3D_Prism_Slider_03");
        Transform rail = Find3D("Prism_Rail");

        if (wheel == null || crystal == null || slider == null)
        {
            Report.AppendLine("  锚点缺失: Prism_Wheel / Receiver_Crystal / A2_3D_Prism_Slider_03");
            problems++;
            return null;
        }

        GameObject rig = new GameObject("Mech_203_Prism");
        rig.transform.SetParent(parent, false);
        rig.transform.position = slider.position;

        MirrorSliderMechanism mm = rig.AddComponent<MirrorSliderMechanism>();
        mm.slider = slider;
        mm.rail = rail;
        mm.receiver = crystal;
        mm.player = player3D;
        mm.stepX = 0.5f;
        mm.alignTolerance = 2.5f;
        mm.holdTime = 0.25f;
        mm.requirePastToSolve = true;        // 必须在 2D 里才算导通
        mm.interactRadius = 10f;
        mm.beamLength = 24f;

        // 锚点位置一律以白模导航为准，不做任何调整
        Report.AppendLine("  聚光镜(滑块) " + Pos(slider) + " / 水晶 " + Pos(crystal) + "（位置取自白模导航，未做调整）");
        Report.AppendLine("  每次 E 沿 X 前进 0.5 m，命中范围 ±2 m；激光沿 Z 发射；导通必须切 2D");

        // 水晶状态球：对准=金色，导通后=绿色，肉眼可确认
        GameObject crystalGlow = new GameObject("Crystal_SolvedBeacon");
        crystalGlow.transform.SetParent(parent, false);
        crystalGlow.transform.position = crystal.position;
        SolvedBeacon cb = crystalGlow.AddComponent<SolvedBeacon>();
        cb.asFragmentBeacon = false;
        cb.prism = mm;

        // 碎片二：按白模导航，在 3D 与 2D 两个占位符上生成（位置不动）
        // 链条：棱镜导通 → 只出现 2D 碎片 → 2D 拾取 → 出现 3D 碎片 → 3D 拾取 → 解锁【过去残影】
        ActivateOnEvent reveal2D = null, reveal3D = null, beacon2D = null, beacon3D = null;
        FragmentDoubleJump fdj2D = null, fdj3D = null;

        foreach (bool fragIs2D in new[] { false, true })
        {
            Transform f = fragIs2D ? Find2D("Fragment_02") : Find3D("Fragment_02");
            if (f == null) { Report.AppendLine("  ⚠ 缺 Fragment_02 " + (fragIs2D ? "[2D]" : "[3D]") + " 占位"); continue; }

            f.gameObject.SetActive(false);

            if (fragIs2D)
            {
                CircleCollider2D cc = f.GetComponent<CircleCollider2D>();
                if (cc == null) cc = f.gameObject.AddComponent<CircleCollider2D>();
                cc.isTrigger = true;
                cc.radius = 1.2f;
            }
            else
            {
                SphereCollider sc = f.GetComponent<SphereCollider>();
                if (sc == null) sc = f.gameObject.AddComponent<SphereCollider>();
                sc.isTrigger = true;
                sc.radius = 1.2f;
            }

            PickupItem item = f.GetComponent<PickupItem>();
            if (item == null) item = f.gameObject.AddComponent<PickupItem>();
            SerializedObject so = new SerializedObject(item);
            SerializedProperty nameProp = so.FindProperty("itemName");
            if (nameProp != null) { nameProp.stringValue = "刻度之心"; so.ApplyModifiedPropertiesWithoutUndo(); }

            // 两颗碎片都贴到自己世界的地面上，并避开挡墙
            //   3D：锚点 (379.1, 9.0) 正好埋在 EndDivider (380, 9.0, 尺寸 2×5.4×8) 里，
            //       所以往 -X 方向挪 2.6 m 到挡墙前方，玩家从棱镜那边走过来就能看到
            //   2D：用 Physics2D 射线量地面（2D 世界是 Collider2D，3D 射线测不到）
            {
                Vector3 fpos = f.position;
                if (fragIs2D)
                {
                    RaycastHit2D h2 = Physics2D.Raycast(new Vector2(fpos.x, fpos.y + 8f), Vector2.down, 30f);
                    if (h2.collider != null)
                        f.position = new Vector3(fpos.x, h2.point.y + 1.2f, fpos.z);
                }
                else
                {
                    float nx = fpos.x - 2.6f;
                    float groundY = FloorBelow(new Vector3(nx, fpos.y + 8f, fpos.z), fpos.y + 8f);
                    f.position = new Vector3(nx, groundY + 1.2f, fpos.z);
                }
            }

            GameObject watcher = new GameObject("Fragment_02_Watcher" + (fragIs2D ? "_2D" : "_3D"));
            watcher.transform.SetParent(parent, false);
            FragmentDoubleJump fdj = watcher.AddComponent<FragmentDoubleJump>();
            fdj.pickupTag = item;
            fdj.player3D = player3D;
            fdj.player2D = player2D;
            fdj.displayName = "刻度之心";
            fdj.unlockEcho = !fragIs2D;          // 只有 3D 那颗才解锁残影
            fdj.hideOnPickup = false;

            GameObject activator = new GameObject("Prism_RevealFragment" + (fragIs2D ? "_2D" : "_3D"));
            activator.transform.SetParent(rig.transform, false);
            ActivateOnEvent aoe = activator.AddComponent<ActivateOnEvent>();
            aoe.target = f.gameObject;
            aoe.setActive = true;

            // 碎片位置立光柱（与碎片一起出现）
            GameObject beaconGo = new GameObject("Fragment_Beacon" + (fragIs2D ? "_2D" : "_3D"));
            beaconGo.transform.SetParent(parent, false);
            beaconGo.transform.position = f.position;
            beaconGo.SetActive(false);
            SolvedBeacon beacon = beaconGo.AddComponent<SolvedBeacon>();
            beacon.asFragmentBeacon = true;
            beacon.prism = mm;
            beacon.watchPickup = fdj.pickupTag;   // 捡走即销毁光柱
            ActivateOnEvent beaconRev = MakeRevealer(beaconGo, rig.transform);

            if (fragIs2D) { fdj2D = fdj; reveal2D = aoe; beacon2D = beaconRev; }
            else { fdj3D = fdj; reveal3D = aoe; beacon3D = beaconRev; }

            Report.AppendLine("  碎片二 " + (fragIs2D ? "[2D] " : "[3D] ") + Pos(f) + "（初始隐藏）");
        }

        // 棱镜导通 → 2D / 3D 两颗碎片同时出现（策划口径：哪边捡都算）
        if (mm.onSolved == null) mm.onSolved = new UnityEvent();
        if (reveal2D != null) UnityEventTools.AddPersistentListener(mm.onSolved, reveal2D.Activate);
        if (reveal3D != null) UnityEventTools.AddPersistentListener(mm.onSolved, reveal3D.Activate);
        if (beacon2D != null) UnityEventTools.AddPersistentListener(mm.onSolved, beacon2D.Activate);
        if (beacon3D != null) UnityEventTools.AddPersistentListener(mm.onSolved, beacon3D.Activate);

        // 两边都能解锁残影
        if (fdj2D != null) fdj2D.unlockEcho = true;
        if (fdj3D != null) fdj3D.unlockEcho = true;

        // 任意一边捡到 → 另一边的碎片与本侧光柱一起消失
        if (fdj2D != null)
        {
            if (fdj2D.onPickedUp == null) fdj2D.onPickedUp = new UnityEvent();
            AddHider(rig.transform, fdj2D.onPickedUp, reveal3D, "Hide3DFrom2D");
            AddHider(rig.transform, fdj2D.onPickedUp, beacon2D, "Hide2DBeacon");
            AddHider(rig.transform, fdj2D.onPickedUp, beacon3D, "Hide3DBeaconA");
        }

        if (fdj3D != null)
        {
            if (fdj3D.onPickedUp == null) fdj3D.onPickedUp = new UnityEvent();
            AddHider(rig.transform, fdj3D.onPickedUp, reveal2D, "Hide2DFrom3D");
            AddHider(rig.transform, fdj3D.onPickedUp, beacon3D, "Hide3DBeacon");
            AddHider(rig.transform, fdj3D.onPickedUp, beacon2D, "Hide2DBeaconB");
        }

        Report.AppendLine("  链条: 棱镜导通→2D/3D 碎片同时出现→任一边拾取→另一边消失→解锁【过去残影】");

        // 2.03 出口门：白模在这里有一个 8.2 m 宽的真门洞（X 379~381，两侧 Col_AutoFit 夹出来的），
        // 把门扇放进这个门缝里，棱镜导通后升起。
        Transform exitLintel = null;
        foreach (Transform t in all)
        {
            if (t != null && t.name == "Col_AutoFit" && Mathf.Abs(t.position.x - 380f) < 1.5f) { exitLintel = t; break; }
        }

        if (exitLintel != null)
        {
            float exitFloor = FloorBelow(new Vector3(380f, exitLintel.position.y + 3f, 0f), exitLintel.position.y + 3f);
            // 传 null → 复制一份门模型（复用 2.05 那扇会把它挪走）
            GameObject exitGate = BuildGate(rig.transform, "Gate_203_Prism", exitLintel, exitFloor, null, 8.1f);
            MechanismGate eg = exitGate.GetComponent<MechanismGate>();

            // 门扇精确压到 X=380 的门缝中心
            if (eg.doorPanel != null)
            {
                Vector3 dp = eg.doorPanel.position;
                eg.doorPanel.position = new Vector3(380f, dp.y, dp.z);
            }
            if (eg.doorPanel2D != null)
            {
                Vector3 dp2 = eg.doorPanel2D.position;
                eg.doorPanel2D.position = new Vector3(380f, dp2.y, dp2.z);
            }

            if (mm.onSolved == null) mm.onSolved = new UnityEvent();
            UnityEventTools.AddPersistentListener(mm.onSolved, eg.Open);

            // 2D 侧没有对应门扇时 BuildGate 会自动补 Panel2D
            Report.AppendLine("  2.03 出口门 Gate_203_Prism @ X=380（门洞 8.2 m），棱镜导通即升");
        }
        else Report.AppendLine("  ⚠ 没找到 2.03 出口门洞（X≈380 的 Col_AutoFit）");

        // 2D 盾卫雕像占位：已取消（灰色方块既不好看又会叠层，切 2D 看到守卫本体即可）


        return mm;
    }

    // ---------------- 2.05 残影双开 + 出口门 ----------------
    // A 板在 2D（X=436），B 板在 3D（X=449）；两个同时被踩住 → 出口门（X=465）开。
    // 门在谜题解开前由门板+空气墙封住。
    private static void BuildEcho2(Transform parent)
    {
        Report.AppendLine("--- 2.05 残影双开 ---");

        Transform aAnchor = Find2D("A_Past_Clone_Plate");
        Transform bAnchor = Find3D("B_Reality_Exit_Plate");
        Transform lintel = Find3D("Echo_Double_Lock_Lintel");

        if (aAnchor == null || bAnchor == null)
        {
            Report.AppendLine("  锚点缺失: A_Past_Clone_Plate / B_Reality_Exit_Plate");
            problems++;
            return;
        }

        // A 板（2D 世界）：用 3D trigger 让残影（也是 3D 胶囊）能压住；玩家用位置兜底判定
        BoxCollider ac = aAnchor.gameObject.GetComponent<BoxCollider>();
        if (ac == null) ac = aAnchor.gameObject.AddComponent<BoxCollider>();
        ac.isTrigger = true;
        ac.center = new Vector3(0f, 1f, 0f);
        ac.size = new Vector3(4f, 2f, 4f);

        MechanismPlate pa = aAnchor.GetComponent<MechanismPlate>();
        if (pa == null) pa = aAnchor.gameObject.AddComponent<MechanismPlate>();
        pa.activeIn = DimensionMode.Past2D;
        pa.requiredWeight = 1f;
        pa.plateVisual = aAnchor;

        // A 板可见物件（占位符本身没有渲染器，2D 里看不见）
        GameObject aVis = GameObject.CreatePrimitive(PrimitiveType.Cube);
        aVis.name = "Plate_A_Visual_2D";
        aVis.transform.SetParent(aAnchor, false);
        aVis.transform.localPosition = new Vector3(0f, 0.1f, 0f);
        aVis.transform.localScale = new Vector3(3.2f, 0.22f, 3.2f);
        Renderer ar = aVis.GetComponent<Renderer>();
        if (ar != null) ar.material.color = new Color(0.98f, 0.82f, 0.35f);
        Collider aVisCol = aVis.GetComponent<Collider>();
        if (aVisCol != null) Object.DestroyImmediate(aVisCol);

        // B 板（3D 世界）：显式 4×2×4 判定盒，确保包得住站在上面的玩家
        BoxCollider bc = bAnchor.gameObject.GetComponent<BoxCollider>();
        if (bc == null) bc = bAnchor.gameObject.AddComponent<BoxCollider>();
        bc.isTrigger = true;
        bc.center = new Vector3(0f, 1f, 0f);
        bc.size = new Vector3(4f, 2f, 4f);

        MechanismPlate pb = bAnchor.GetComponent<MechanismPlate>();
        if (pb == null) pb = bAnchor.gameObject.AddComponent<MechanismPlate>();
        pb.activeIn = DimensionMode.Present3D;
        pb.requiredWeight = 1f;
        pb.plateVisual = bAnchor;

        Report.AppendLine("  A 板(2D) " + Pos(aAnchor) + "（已补可见物件）/ B 板(3D) " + Pos(bAnchor) + "（判定盒 4×2×4）");

        // 残影组件
        GameObject rig = new GameObject("Mech_205_PastEcho");
        rig.transform.SetParent(parent, false);
        rig.transform.position = bAnchor.position;

        PastEchoMechanism pe = rig.AddComponent<PastEchoMechanism>();
        pe.player = player3D;
        pe.player2D = player2D;
        pe.plate2D = pa;
        pe.plate3D = pb;
        pe.echoLife = 15f;
        pe.requiresUnlock = true;
        pe.debugState = true;

        // 出口门：门板 + 空气墙，谜题解开才升起
        if (lintel != null)
        {
            float floorY = FloorBelow(lintel.position, lintel.position.y - 3f);
            MechanismGate mg = BuildGate(null, "Gate_205_Echo", lintel, floorY, "A2_3D_Echo_Double_Lock_Door_Lift_05").GetComponent<MechanismGate>();
        // 策划：2.05 的门要"加长"，不然还能从门边绕过去 → 门扇按门框宽度拉满
        if (mg != null && mg.doorPanel != null)
        {
            float echoSpan = 10.4f;
            float minZ = float.MaxValue, maxZ = float.MinValue;
            int jn = 0;
            foreach (Transform t in all)
            {
                if (t == null || t.name.IndexOf("Echo_Double_Lock_Jamb", System.StringComparison.OrdinalIgnoreCase) < 0) continue;
                if (Mathf.Abs(t.position.x - lintel.position.x) > 1.5f) continue;
                minZ = Mathf.Min(minZ, t.position.z);
                maxZ = Mathf.Max(maxZ, t.position.z);
                jn++;
            }
            if (jn >= 2 && maxZ - minZ > 2f) echoSpan = maxZ - minZ + 1.1f;   // 含柱宽

            Renderer er = mg.doorPanel.GetComponentInChildren<Renderer>(true);
            if (er != null && er.bounds.size.z > 0.5f)
            {
                float k = echoSpan / er.bounds.size.z;
                Vector3 ls = mg.doorPanel.localScale;
                mg.doorPanel.localScale = new Vector3(ls.x, ls.y, ls.z * k);
            }
            Report.AppendLine("  2.05 门扇加宽到 " + echoSpan.ToString("F1") + " m（门框间距 " + (jn >= 2 ? (maxZ - minZ).ToString("F1") : "?") + "）");
        }
            pe.gate = mg;
            Report.AppendLine("  出口门 底边 y=" + floorY.ToString("F2") + "（横跨走廊 + 空气墙，残影双开才升）");
        }
        else Report.AppendLine("  ⚠ 缺 Echo_Double_Lock_Lintel，出口门没建");
    }

    // ---------------- 3.01 异面立柱躲扫描 ----------------
    // 策划案 5.3-1：走廊右半边无遮挡，高处慢速激光眼锁定 2.5s；左墙 3 根大理石柱，
    // 进入柱子 Z 区间按 Q 切 2D，柱子投影挡住激光，扫过后再切回 3D 前进。
    // ---------------- 3.01 异面立柱躲扫描 ----------------
    // 策划案 5.3-1 + 定稿口径：
    //   激光眼在地面打出左右扫动的红色光斑，站进红色 = 被扫中 → 回退本关起点；
    //   每根柱子【背离机械眼的一侧】有一个 3×3 方形安全区（绿色地面块），站进去绝对安全。
    //   判定是区域判定，不做实时遮挡计算（避免边界抖动）。
    private static void BuildLaser3(Transform parent)
    {
        Report.AppendLine("--- 3.01 异面立柱躲扫描 ---");

        Transform eyeAnchor = Find3D("Laser_Eye");
        List<Transform> covers = FindAll3D("Laser_Cover_Left_Column");

        if (eyeAnchor == null || covers.Count == 0)
        {
            Report.AppendLine("  锚点缺失: Laser_Eye / Laser_Cover_Left_Column");
            problems++;
            return;
        }

        GameObject rig = new GameObject("Mech_301_Laser");
        rig.transform.SetParent(parent, false);
        rig.transform.position = eyeAnchor.position;

        // 扫描基准朝向：朝掩体质心（带俯角）
        Vector3 focus = Vector3.zero;
        foreach (Transform c in covers) focus += c.position;
        focus /= covers.Count;

        Vector3 toFocus = focus - eyeAnchor.position;
        if (toFocus.sqrMagnitude > 0.01f)
        {
            rig.transform.rotation = Quaternion.LookRotation(toFocus.normalized, Vector3.up);
        }

        GameObject sweepEye = new GameObject("Laser_Eye_Sweep");
        sweepEye.transform.SetParent(rig.transform, false);

        LaserCoverMechanism laser = rig.AddComponent<LaserCoverMechanism>();
        laser.eye = sweepEye.transform;
        laser.player = player3D;
        laser.player2D = player2D;
        laser.beamIn = DimensionMode.Present3D;
        laser.beamLength = 26f;
        laser.sweepDegrees = 20f;
        laser.period = 5f;
        laser.bandHalfAngle = 8f;
        laser.knockback = 3f;
        laser.hitCooldown = 1.2f;
        laser.invulnerableTime = 1.5f;

        // 回退点：门槛（扇面夹角外，回退后不会被立刻再抓）
        laser.respawnToCheckpointOnHit = true;
        Transform threshold = Find3D("Sanctum_Threshold_Lintel");
        if (threshold != null)
        {
            float tFloor = FloorBelow(threshold.position, threshold.position.y - 3f);
            GameObject cp = new GameObject("Act3_Checkpoint");
            cp.transform.SetParent(parent, false);
            cp.transform.position = new Vector3(threshold.position.x, tFloor + 1.2f, 0f);
            laser.respawnPoint = cp.transform;
            Report.AppendLine("  回退点: " + cp.transform.position.ToString("F1") + "（门槛处，光斑夹角外）");
        }
        else Report.AppendLine("  ⚠ 缺 Sanctum_Threshold_Lintel");

        // ── 柱子：碰撞箱对齐视觉并钳制到 1.8 m（修过世界/局部缩放换算）──
        Vector2 eye2 = new Vector2(eyeAnchor.position.x, eyeAnchor.position.z);
        int wallLayer = LayerMask.NameToLayer("Wall");
        if (wallLayer < 0) wallLayer = 8;

        List<Rect> safeZones = new List<Rect>();
        float zoneSize = 3f;

        foreach (Transform c in covers)
        {
            Physics.SyncTransforms();

            Bounds vb = new Bounds(c.position, Vector3.zero);
            bool hasVisual = false;
            foreach (Renderer rr in c.GetComponentsInChildren<Renderer>(true))
            {
                if (!hasVisual) { vb = rr.bounds; hasVisual = true; }
                else vb.Encapsulate(rr.bounds);
            }

            BoxCollider col = c.GetComponent<BoxCollider>();
            if (col == null) col = c.gameObject.AddComponent<BoxCollider>();
            col.isTrigger = false;

            if (hasVisual)
            {
                Vector3 ls0 = c.lossyScale;
                col.center = c.InverseTransformPoint(vb.center);
                col.size = new Vector3(vb.size.x / Mathf.Max(0.01f, ls0.x),
                                       vb.size.y / Mathf.Max(0.01f, ls0.y),
                                       vb.size.z / Mathf.Max(0.01f, ls0.z));
            }

            Vector3 ls2 = c.lossyScale;
            col.size = new Vector3(Mathf.Min(col.size.x * ls2.x, 1.8f) / Mathf.Max(0.01f, ls2.x),
                                   col.size.y,
                                   Mathf.Min(col.size.z * ls2.z, 1.8f) / Mathf.Max(0.01f, ls2.z));
            Physics.SyncTransforms();

            if (c.GetComponent<DimensionCover>() == null)
            {
                DimensionCover dc = c.gameObject.AddComponent<DimensionCover>();
                dc.existsIn = DimensionMode.Present3D;
                dc.toggleRenderers = false;
            }

            // ── 安全区：柱子"背离机械眼"的一侧 ──
            Vector2 col2 = new Vector2(c.position.x, c.position.z);
            Vector2 away = (col2 - eye2);
            if (away.sqrMagnitude < 0.01f) away = new Vector2(0f, -1f);
            away.Normalize();

            float worldHalfDepth = Mathf.Max(col.size.z * ls2.z, col.size.x * ls2.x) * 0.5f;
            Vector2 zoneCenter = col2 + away * (worldHalfDepth + zoneSize * 0.5f + 0.2f);

            float zoneY = c.position.y;
            RaycastHit gh;
            if (Physics.Raycast(new Vector3(zoneCenter.x, c.position.y + 12f, zoneCenter.y), Vector3.down,
                                out gh, 60f, LayerMask.GetMask("Ground"), QueryTriggerInteraction.Ignore))
            {
                zoneY = gh.point.y;
            }

            safeZones.Add(new Rect(zoneCenter.x - zoneSize * 0.5f, zoneCenter.y - zoneSize * 0.5f, zoneSize, zoneSize));

            // 绿色地面块（可见，告诉玩家可以站这儿）
            GameObject zoneVisual = GameObject.CreatePrimitive(PrimitiveType.Cube);
            zoneVisual.name = "SafeZone_3.01";
            zoneVisual.transform.SetParent(parent, false);
            zoneVisual.transform.position = new Vector3(zoneCenter.x, zoneY + 0.05f, zoneCenter.y);
            zoneVisual.transform.localScale = new Vector3(zoneSize, 0.08f, zoneSize);
            Collider zc = zoneVisual.GetComponent<Collider>();
            if (zc != null) Object.DestroyImmediate(zc);
            Renderer zr = zoneVisual.GetComponent<Renderer>();
            if (zr != null) zr.material.color = new Color(0.25f, 1f, 0.45f);

            Report.AppendLine("  安全区: 中心(" + zoneCenter.x.ToString("F1") + ", " + zoneCenter.y.ToString("F1")
                + ") 3×3 m，位于柱子背离机械眼一侧");
        }

        // 机械眼一侧的条带：贴着机械眼那边走也算被扫到（防止跳关）
        laser.dangerZone = new Rect(543f, 5f, 19f, 11f);   // 机械眼一侧条带（X 543~562, Z 5~16）：贴眼绕行必被抓

        laser.SetSafeZones(safeZones.ToArray());

        // ── 2D 投影封锁：切 2D 也过不去，逼玩家在 3D 走安全区 ──
        Vector3 baseDir = focus - eyeAnchor.position;
        baseDir.y = 0f;
        if (baseDir.sqrMagnitude > 0.001f)
        {
            baseDir.Normalize();

            float minX = eyeAnchor.position.x, maxX = eyeAnchor.position.x;
            for (int i = 0; i <= 20; i++)
            {
                float a = Mathf.Lerp(-20f, 20f, (float)i / 20f);
                Vector3 d = Quaternion.AngleAxis(a, Vector3.up) * baseDir;
                Vector3 p = eyeAnchor.position + d * 24f;
                minX = Mathf.Min(minX, p.x);
                maxX = Mathf.Max(maxX, p.x);
            }


            // 右边界收到树苗左侧：留出 X=560 的浇水树苗可站（否则 2D 走不到树苗）
            Transform sprout2D = Find2D("Watering_Can_And_Sprout");
            if (sprout2D != null) maxX = Mathf.Min(maxX, sprout2D.position.x - 2f);
            float midX = (minX + maxX) * 0.5f;
            float width = maxX - minX;

            Transform entry2D = Find2D("Sanctum_Entry");
            float floor2D = entry2D != null ? entry2D.position.y : 14.4f;

            GameObject wall2D = new GameObject("Laser_Fan_Block_2D");
            wall2D.transform.SetParent(world2D, false);
            wall2D.transform.position = new Vector3(midX, floor2D + 3f, 200f);
            BoxCollider2D wbc = wall2D.AddComponent<BoxCollider2D>();
            wbc.size = new Vector2(width, 6f);
            wall2D.layer = wallLayer;

            Report.AppendLine("  2D 投影封锁: X [" + minX.ToString("F1") + ", " + maxX.ToString("F1") + "] 高 6 m");
        }

        Report.AppendLine("  眼 " + Pos(eyeAnchor) + "，光斑 ±8°/±20° 扫描，周期 5 s，射程 26 m");
    }

    // ---------------- 3.02 浇水生成树桥 ----------------
    // 复用第一幕 1.03 的 GrowthBridgeMechanism：
    //   2D 走到树苗 (560) 按 E 浇水 → 切回 3D，三柱之后那座桥才从无到有长出来。
    // 桥的白模实体是 Sanctum_Tree_Ramp_Reality（MeshCollider 就是可走面），
    // 7 块装饰树台 Tree_Deck_01..07 跟着一起隐藏/出现。
    private static GrowthBridgeMechanism BuildTree3(Transform parent, out Vector3 spot)
    {
        spot = Vector3.zero;
        Report.AppendLine("--- 3.02 浇水生成树桥 ---");

        Transform sprout = Find2D("Watering_Can_And_Sprout");
        Transform bridge = Find3D("Sanctum_Tree_Ramp_Reality");

        if (sprout == null || bridge == null)
        {
            Report.AppendLine("  锚点缺失: sprout=" + NameOf(sprout) + " bridge=" + NameOf(bridge));
            problems++;
            return null;
        }

        spot = sprout.position;

        GameObject rig = new GameObject("Mech_302_TreeBridge");
        rig.transform.SetParent(parent, false);
        rig.transform.position = sprout.position;

        GrowthBridgeMechanism gb = rig.AddComponent<GrowthBridgeMechanism>();
        gb.player = player3D;
        gb.player2D = player2D;
        gb.sapling = sprout;
        gb.wateringCan = FindDeep(sprout, "Can");
        gb.bridge3D = bridge;
        gb.bridgeCollider = bridge.GetComponent<Collider>();
        gb.extraBridgeColliders = bridge.GetComponentsInChildren<Collider>(true);
        gb.growDuration = 1.4f;
        gb.interactRadius = 4.5f;

        // 三柱之后那座桥的装饰树台，跟桥一起藏/长
        List<Transform> deco = new List<Transform>();
        for (int i = 1; i <= 7; i++)
        {
            Transform d = Find3D("Tree_Deck_0" + i);
            if (d != null) deco.Add(d);
            Transform dc = Find3D("Tree_Deck_Crown_0" + i);
            if (dc != null) deco.Add(dc);
        }
        gb.extraVisuals = deco.ToArray();

        Report.AppendLine("  树苗(2D) " + Pos(sprout) + "（2D 按 E 浇水）");
        Report.AppendLine("  树桥(3D) " + Pos(bridge) + "  可走面前，桥不存在");
        Report.AppendLine("  装饰树台 " + deco.Count + " 块，一起隐藏");
        return gb;
    }

    // ---------------- 3.03 三封印：第二封印（拉杆+齿轮）+ 第三封印（棱镜）----------------
    // 白模锚点：Sealing_Lever_And_Prism(630,19,-5) 拉杆 / Armillary_Left+Right 双墙齿轮
    //           Seal_2_Prism_And_Gears(638,19,-6.4) 棱镜位 / Astral_Vista_Scope(646,19,24) 接收镜
    //           Seal_Gate_Lintel(659,27.3,0) 天象厅巨门
    // 三封印全完成（树桥+齿轮+棱镜）→ 巨门开
    // ---------------- 3.03 三封印：第二封印（拉杆+齿轮）+ 第三封印（棱镜）----------------
    // 三个封印都有白模占位符，实体就建在占位符处，玩家在大厅里看得见、摸得着：
    //   ① Seal_1_Tree_Route_Check (626)  —— 第一封印（树桥），白模自带，只做状态检测
    //   ② Seal_2_Prism_And_Gears  (638)  —— 第二封印：拉杆 + 一对可咬合的齿轮（地面高度）
    //   ③ Seal_3_Past_Clone_Plate (653)  —— 第三封印：棱镜 + 接收水晶
    //   三个都完成 → Seal_Gate_Lintel (659) 的天象厅巨门打开
    //
    // 模型全部复制白模现成件（Gear_Left / Central_Lever / A2_3D_Prism_Slider_03 / Receiver_Crystal），
    // 不再用方块拼，也不用 47 m 外高空那对浑天仪环。
    private static MechanismGate BuildSeal23(Transform parent, GrowthBridgeMechanism seal1,
        out GearPairMechanism seal2, out MirrorSliderMechanism seal3, out SealAndGate seals,
        out Vector3 seal2Pos, out Vector3 seal3Pos)
    {
        seal2 = null;
        seal3 = null;
        seal2Pos = new Vector3(638f, 20f, -6.4f);
        seal3Pos = new Vector3(650f, 20f, -6.4f);
        seals = null;
        Report.AppendLine("--- 3.03 三封印（按白模占位符建实体）---");

        // 大厅地面高度：用门槛梁打射线取
        Transform lintel = Find3D("Seal_Gate_Lintel");
        float floorY = lintel != null ? FloorBelow(lintel.position, lintel.position.y - 3f) : 19f;

        // ── 第二封印：Seal_2 占位符处放 拉杆 + 一对齿轮 ──
        Transform seal2Spot = Find3D("Seal_2_Prism_And_Gears");
        Vector3 base2 = seal2Spot != null ? seal2Spot.position : new Vector3(638f, floorY, -6.4f);
        seal2Pos = new Vector3(base2.x, floorY, base2.z);
        seal3Pos = new Vector3(650f, floorY, -6.4f);

        // 两块齿轮分别挂在左右两面墙上（和 1.05 双墙齿轮同一套做法）：
        //   3D 两墙相距 W 米，永远咬不上；切 2D 后由 2D 副本间距判定才咬合。
        Transform gLeftWall = Find3D("Armillary_Left");    // 左墙 (640, 24, -23)
        Transform gRightWall = Find3D("Armillary_Right");  // 右墙 (644, 24, +24)
        Transform gLeftWall2D = Find2D("Armillary_Left");  // 2D 副本 (640, 24, 202.1)
        Transform gRightWall2D = Find2D("Armillary_Right");// 2D 副本 (644, 24, 202.1)

        float leftWallZ = gLeftWall != null ? gLeftWall.position.z + 2f : base2.z - 12f;
        float rightWallZ = gRightWall != null ? gRightWall.position.z - 2f : base2.z + 12f;
        float gearY = floorY + 3.5f;

        GameObject gearA = CopyModel("Gear_Left", parent, new Vector3(base2.x + 0.5f, gearY, leftWallZ), 0.55f);   // 避开 develop 新加的墙柱 Col_AutoFit(630.6~636.4)
        GameObject gearB = CopyModel("Gear_Right", parent, new Vector3(base2.x + 3f, gearY, rightWallZ), 0.55f);

        // 2D 世界的齿轮投影（玩家切 2D 时要看到它们，并且由它们判定咬合）
        float floor2DGear = floorY;
        RaycastHit h2d;
        if (Physics.Raycast(new Vector3(base2.x, floorY + 25f, 202f), Vector3.down, out h2d, 120f, ~0, QueryTriggerInteraction.Ignore))
        {
            floor2DGear = h2d.point.y;
        }

        GameObject gearA2D = CopyModel("Gear_Left", world2D, new Vector3(base2.x + 0.5f, floor2DGear + 3.5f, 202f), 0.55f);
        GameObject gearB2D = CopyModel("Gear_Right", world2D, new Vector3(base2.x + 3.0f, floor2DGear + 3.5f, 202f), 0.55f);
        if (gearA2D != null) gearA2D.name = "Gear2D_Left";
        if (gearB2D != null) gearB2D.name = "Gear2D_Right";
        GameObject leverGo = CopyModel("Central_Lever", parent, new Vector3(base2.x, floorY + 0.05f, base2.z + 2.0f), 1f);
        if (gearA != null && gearB != null)
        {
            GameObject rig = new GameObject("Mech_303_Seal2_Gears");
            rig.transform.SetParent(parent, false);
            rig.transform.position = base2;

            GearPairMechanism gp = rig.AddComponent<GearPairMechanism>();
            gp.driverGear = gearA.transform;
            gp.drivenGear = gearB.transform;
            gp.driver2D = gearA2D != null ? gearA2D.transform : gLeftWall2D;   // 用新做的 2D 可见副本
            gp.driven2D = gearB2D != null ? gearB2D.transform : gRightWall2D;
            gp.autoFitRadiusFrom2D = false;
            gp.driverRadius = 1.25f;   // 2D 副本间距 2.5 m → 各 1.25 m 相切
            gp.drivenRadius = 1.25f;
            gp.toothGap = 0.15f;
            gp.requiredTurns = 1f;

            if (leverGo != null)
            {
                MechanismLever ml = leverGo.AddComponent<MechanismLever>();
                ml.pivot = leverGo.transform;
                ml.player = player3D;
                ml.player2D = player2D;
                ml.interactRadius = 5f;
                if (ml.onPulled == null) ml.onPulled = new UnityEvent();
                UnityEventTools.AddPersistentListener(ml.onPulled, gp.ToggleDriver);
            }

            seal2 = gp;
            Report.AppendLine("  第二封印 @ Seal_2：齿轮A(左墙) " + Pos(gearA.transform) + " / 齿轮B(右墙) " + Pos(gearB.transform));
            Report.AppendLine("  3D 两墙相距 " + Vector3.Distance(gearA.transform.position, gearB.transform.position).ToString("F1")
                + " m（咬不上）；2D 副本相距 "
                + (gLeftWall2D != null && gRightWall2D != null
                    ? Vector2.Distance(new Vector2(gLeftWall2D.position.x, gLeftWall2D.position.y),
                                       new Vector2(gRightWall2D.position.x, gRightWall2D.position.y)).ToString("F2")
                    : "无")
                + " m → 切 2D 才咬合");
            Report.AppendLine("  拉杆 " + Pos(leverGo != null ? leverGo.transform : null) + "（3D 按 E，5 m 内）");
        }
        else Report.AppendLine("  ⚠ 第二封印模型缺失（Gear_Left / Gear_Right）");

        // ── 第三封印：Seal_3 占位符处放 棱镜 + 接收水晶 ──
        // Seal_3_Past_Clone_Plate 只有 2D 占位符（Z=200），3D 实体用大厅同 X 的地面位置
        Transform seal3Spot = null;   // 3D 无此占位符
        Vector3 base3 = new Vector3(650f, floorY, -6.4f);   // 大厅内、与第二封印同侧、靠近巨门

        GameObject prismGo = CopyModel("A2_3D_Prism_Slider_03", parent,
            new Vector3(base3.x, floorY + 1.2f, base3.z), 1f);
        GameObject crystalGo = CopyModel("Receiver_Crystal", parent,
            new Vector3(base3.x + 6f, floorY, base3.z + 8f), 1f);

        if (prismGo != null && crystalGo != null)
        {
            GameObject rig = new GameObject("Mech_303_Seal3_Prism");
            rig.transform.SetParent(parent, false);
            rig.transform.position = prismGo.transform.position;

            MirrorSliderMechanism mm = rig.AddComponent<MirrorSliderMechanism>();
            mm.slider = prismGo.transform;
            mm.rail = null;
            mm.receiver = crystalGo.transform;
            mm.player = player3D;
            mm.stepX = 0.5f;
            mm.alignTolerance = 2.5f;
            mm.holdTime = 0.25f;
            mm.requirePastToSolve = true;      // 与 2.03 同款：对准后要切 2D 才算导通
            mm.interactRadius = 8f;
            mm.beamLength = 20f;

            GameObject glow = new GameObject("Seal3_Crystal_Beacon");
            glow.transform.SetParent(crystalGo.transform, false);
            glow.transform.position = crystalGo.transform.position;
            SolvedBeacon sb = glow.AddComponent<SolvedBeacon>();
            sb.asFragmentBeacon = false;
            sb.prism = mm;

            seal3 = mm;
            Report.AppendLine("  第三封印 @ Seal_3 (653)：棱镜 " + Pos(prismGo.transform)
                + "（E 沿 X 步进，需滑到 X≈" + (base3.x + 6f).ToString("F1") + "）");
            Report.AppendLine("  接收水晶 " + Pos(crystalGo.transform) + "（对准后切 2D 导通）");
        }
        else Report.AppendLine("  ⚠ 第三封印模型缺失（A2_3D_Prism_Slider_03 / Receiver_Crystal）");

        // ── 天象厅巨门 + 三封印聚合 ──
        MechanismGate gate = null;
        if (lintel != null)
        {
            gate = BuildGate(null, "Gate_303_Seal", lintel, floorY).GetComponent<MechanismGate>();
            Report.AppendLine("  天象厅巨门 底边 y=" + floorY.ToString("F2") + "（三封印全完成才开）");
        }
        else Report.AppendLine("  ⚠ 缺 Seal_Gate_Lintel，巨门没建");

        GameObject sealGo = new GameObject("Mech_303_SealAndGate");
        sealGo.transform.SetParent(parent, false);
        SealAndGate agg = sealGo.AddComponent<SealAndGate>();
        agg.seal1_bridge = seal1;
        agg.seal2_gears = seal2;
        agg.seal3_prism = seal3;
        agg.gate = gate;
        seals = agg;

        return gate;
    }

    /// <summary>复制白模里的现成模型到指定世界位置（去掉碰撞体，避免挡路）。</summary>
    private static GameObject CopyModel(string sourceName, Transform parent, Vector3 worldPos, float scale)
    {
        Transform src = Find3D(sourceName);
        if (src == null)
        {
            src = Find2D(sourceName);
        }
        if (src == null) return null;

        GameObject go = Object.Instantiate(src.gameObject, parent);
        go.name = "Copy_" + sourceName;
        go.transform.position = worldPos;
        go.transform.rotation = src.rotation;
        go.transform.localScale = src.localScale * scale;

        foreach (Collider c in go.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
        foreach (Collider2D c2 in go.GetComponentsInChildren<Collider2D>(true)) Object.DestroyImmediate(c2);

        // 关键：复制来的模型不能带原机关的脚本（否则拉杆/齿轮事件会串到别的机关）
        foreach (MonoBehaviour mb in go.GetComponentsInChildren<MonoBehaviour>(true)) Object.DestroyImmediate(mb);

        return go;
    }

    // ---------------- 手稿收集 + 每个大场景一个存档点 ----------------
    // 手稿：直接挂在白模现成的 *Manuscript* 占位物上（不改模型），走近按 E 收集
    // 存档点：第一/二/三/四场景入口各一个，走近按 E 存档，F9 回溯
    private static void BuildCollectiblesAndCheckpoints(Transform parent)
    {
        Report.AppendLine("--- 手稿收集 ---");

        ManuscriptRegistry.ResetCounters();

        string[] manuscriptNames =
        {
            "Manuscript_Vista",
            "Left_Manuscript_Lookout",
            "Manuscript_02_Pedestal",
            "Manuscript_Winch_Wing",
            "Cliff_Manuscript",
            "Echo_Manuscript",
        };

        int added = 0;
        foreach (string n in manuscriptNames)
        {
            bool used2D = false;
            Transform t = Find3D(n);
            if (t == null) { t = Find2D(n); used2D = t != null; }
            if (t == null) { Report.AppendLine("  ⚠ 缺手稿占位: " + n); continue; }

            if (t.GetComponent<ManuscriptItem>() == null)
            {
                ManuscriptItem mi = t.gameObject.AddComponent<ManuscriptItem>();
                mi.displayName = n;
                mi.player = player3D;
                mi.radius = 3.5f;
                mi.spotHint = "(" + t.position.ToString("F1") + ")";
                added++;
            }

            Report.AppendLine("  手稿 " + n + (used2D ? " [2D] " : " [3D] ") + Pos(t));
        }
        Report.AppendLine("  共 " + added + " 份手稿（走近按 E 收集）");

        // ── 存档点：改用队友的 SavePoint 系统，本脚本不再创建 ──
        Report.AppendLine("--- 存档点：使用队友 SavePoint 系统（本脚本不创建）---");
        return;   // 存档点交给队友的 SavePoint，这里直接返回

        GameObject restoreGo = new GameObject("CheckpointRestore");
        CheckpointRestore cr = restoreGo.AddComponent<CheckpointRestore>();
        cr.player3D = player3D;
        cr.player2D = player2D;

        string[] cpLabels = { "第一展厅入口", "第二展厅入口", "第三展厅入口", "第四场景入口" };
        string[] cpAnchors = { "Sprout_And_Stump", "A2_3D_Counterweight_Gate_Door_Lift_01", "Sanctum_Threshold_Lintel", "Seal_Gate_Lintel" };
        float[] cpOffsets = { -6f, -8f, -6f, -2f };   // 第 4 个放在巨门内侧（门外第四场景还没地板）

        for (int i = 0; i < cpAnchors.Length; i++)
        {
            Transform a = Find3D(cpAnchors[i]);
            if (a == null) { Report.AppendLine("  ⚠ 缺存档点锚点: " + cpAnchors[i]); continue; }

            // 从门梁下方开始打射线，避免命中门梁/拱顶本身
            float startY = a.position.y + 5f;   // 从锚点上方打，避免地面抬高后从地板下方发射
            RaycastHit fh;
            float floorY = Physics.Raycast(new Vector3(a.position.x + cpOffsets[i], startY, 0f), Vector3.down,
                out fh, 200f, ~0, QueryTriggerInteraction.Ignore) ? fh.point.y : a.position.y - 8f;   // 全层：大厅地面不在 Ground 层
            Vector3 pos = new Vector3(a.position.x + cpOffsets[i], floorY, 0f);

            // 视觉：地面一个特殊的圆圈（不需要立柱，避免丑）
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            go.name = "Checkpoint_" + (i + 1);
            go.transform.SetParent(parent, false);
            go.transform.position = pos + Vector3.up * 0.03f;
            go.transform.localScale = new Vector3(3.4f, 0.02f, 3.4f);   // 半径 1.7 m 的薄圆盘
            Collider cc = go.GetComponent<Collider>();
            if (cc != null) Object.DestroyImmediate(cc);
            Renderer r = go.GetComponent<Renderer>();
            if (r != null)
            {
                r.material.color = new Color(0.35f, 0.75f, 1f, 0.75f);
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }

            // 内圈（小一号，深色，做出"圆环"观感）
            GameObject inner = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            inner.name = "Checkpoint_Inner_" + (i + 1);
            inner.transform.SetParent(go.transform, false);
            inner.transform.localPosition = new Vector3(0f, 0.6f, 0f);
            inner.transform.localScale = new Vector3(0.62f, 1.2f, 0.62f);
            Collider ic = inner.GetComponent<Collider>();
            if (ic != null) Object.DestroyImmediate(ic);
            Renderer ir = inner.GetComponent<Renderer>();
            if (ir != null)
            {
                ir.material.color = new Color(0.08f, 0.2f, 0.28f, 0.9f);
                ir.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }

            CheckpointStation cp = go.AddComponent<CheckpointStation>();
            cp.label = cpLabels[i];
            cp.player3D = player3D;
            cp.player2D = player2D;
            cp.radius = 6f;   // 走进去自动存档

            Report.AppendLine("  存档点 " + cpLabels[i] + " @ " + pos.ToString("F1"));
        }
    }

    // ---------------- 幂等清理 ----------------
    // 删掉上一次生成的"对象"和"我挂在白模对象上的组件"，让生成可以反复运行而不叠加。
    // 只删自己造的东西：队友的美术/脚本一律不碰。
    // 只放"我生成的对象"名字前缀；白模的 Laser_Eye / Fragment_01 等绝不能被误删
    private static readonly string[] GeneratedPrefixes =
    {
        "MechanismRigs_Act1", "Mech_", "Gate_", "Copy_", "Gear2D_", "Seal3_", "SafeZone_",
        "Plate_201_", "Plate_A_Visual", "Chain_CutPoint", "Chain_PullEnd",
        "Prism_Reveal", "Crystal_", "Hide2DBeacon", "Hide3DBeacon", "HideFrag1Beacon",
        "Revealer_", "Act1Hud", "Act1Teleport", "RuntimeDiag", "Laser_Fan_Block_2D",
        "Step_Tier", "SplitBridgePatch", "Split_Connector_Past_2D", "Past_Step", "Wall2D_", "Panel_Side",
        "Shield_Sentinel_Statue_2D",
    };

    // 生成时创建的光柱/观察者（名字与碎片占位同前缀，按全名删）
    private static readonly string[] GeneratedExactNames =
    {
        "Fragment_01_Beacon_3D", "Fragment_01_Beacon_2D",
        "Fragment_Beacon_2D", "Fragment_Beacon_3D",
        "Fragment_3D_Watcher", "Fragment_2D_Watcher",
        "Fragment_02_Watcher_2D", "Fragment_02_Watcher_3D",
    };

    private static void CleanupGenerated(Scene scene)
    {
        int objs = 0, comps = 0;

        // 1) 删除本脚本生成的对象
        List<GameObject> toDelete = new List<GameObject>();
        foreach (GameObject root in scene.GetRootGameObjects())
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
            {
                foreach (string pre in GeneratedPrefixes)
                {
                    if (t.name.StartsWith(pre)) { toDelete.Add(t.gameObject); break; }
                }
            }
        foreach (GameObject go in toDelete)
        {
            if (go == null) continue;
            objs++;
            Object.DestroyImmediate(go);
        }

        // 2) 删除挂在白模对象上的我的组件（避免重复添加/事件叠加）
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            foreach (MonoBehaviour mb in root.GetComponentsInChildren<MonoBehaviour>(true))
            {
                if (mb == null) continue;
                if (!IsMyComponent(mb)) continue;
                comps++;
                Object.DestroyImmediate(mb, true);
            }
        }

        Report.AppendLine("清理: 删除生成对象 " + objs + " 个 / 我方组件 " + comps + " 个");
    }

    private static bool IsMyComponent(MonoBehaviour mb)
    {
        return mb is MechanismGate || mb is MechanismLever || mb is MechanismPlate || mb is MechanismPlate2D
            || mb is MechanismWeight || mb is DimensionCover || mb is SolvedBeacon || mb is ActivateOnEvent
            || mb is GrowthBridgeMechanism || mb is GearPairMechanism || mb is MirrorSliderMechanism
            || mb is PastEchoMechanism || mb is ChainWeightMechanism || mb is ChainCutProxy
            || mb is WeightDrop2D || mb is ShieldGuard || mb is StaticGuard || mb is LaserCoverMechanism
            || mb is FragmentDoubleJump || mb is ManuscriptItem || mb is SealAndGate
            || mb is Act1Hud || mb is Act1Teleport
            || mb is CheckpointStation || mb is CheckpointRestore;
    }

    // ---------------- 工具 ----------------

    private static ActivateOnEvent MakeRevealer(GameObject target, Transform parent)
    {
        GameObject go = new GameObject("Revealer_" + target.name);
        go.transform.SetParent(parent, false);
        ActivateOnEvent aoe = go.AddComponent<ActivateOnEvent>();
        aoe.target = target;
        aoe.setActive = true;
        return aoe;
    }

    /// <summary>把一个"拾取后隐藏某个对象"的监听挂到事件上（目标为空则跳过）。</summary>
    private static void AddHider(Transform parent, UnityEvent evt, ActivateOnEvent revealer, string name)
    {
        if (evt == null || revealer == null || revealer.target == null) return;

        GameObject hider = new GameObject(name);
        hider.transform.SetParent(parent, false);
        ActivateOnEvent aoe = hider.AddComponent<ActivateOnEvent>();
        aoe.target = revealer.target;
        aoe.setActive = false;
        UnityEventTools.AddPersistentListener(evt, aoe.Activate);
    }

    /// <summary>在子树里找名字包含关键字的第一个变换。</summary>
    private static Transform FindDeep(Transform root, string contains)
    {
        if (root == null) return null;
        foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
        {
            if (t != root && t.name.Contains(contains)) return t;
        }
        return null;
    }

    private static List<Transform> FindAll3D(string name)
    {
        List<Transform> list = new List<Transform>();
        foreach (Transform t in all)
        {
            if (t.name != name) continue;
            if (world2D != null && t.IsChildOf(world2D)) continue;
            list.Add(t);
        }
        return list;
    }

    private static void AddSpot(List<string> names, List<Vector3> positions, string label, string anchor)
    {
        Transform t = Find3D(anchor);
        if (t == null) t = Find2D(anchor);
        if (t == null) return;
        names.Add(label);
        positions.Add(t.position);
    }

    /// <summary>刚建的棱镜组件不在 all 列表里，按名字找回来给 HUD 用。</summary>
    private static MirrorSliderMechanism FindPrism()
    {
        GameObject go = GameObject.Find("Mech_203_Prism");
        return go != null ? go.GetComponent<MirrorSliderMechanism>() : null;
    }

    /// <summary>从指定高度向下找地面（用于门梁：从梁下方开始打，避免命中梁本身）。</summary>
    private static float FloorBelow(Vector3 p, float startY)
    {
        Physics.SyncTransforms();
        RaycastHit h;
        if (Physics.Raycast(new Vector3(p.x, startY, p.z), Vector3.down, out h, 200f, ~0, QueryTriggerInteraction.Ignore))
        {
            return h.point.y;
        }
        return RaycastFloor(p);
    }
    private static float RaycastFloor(Vector3 from)
    {
        Physics.SyncTransforms();
        RaycastHit hit;
        if (Physics.Raycast(from + Vector3.up * 2f, Vector3.down, out hit, 80f, ~0, QueryTriggerInteraction.Ignore))
        {
            return hit.point.y;
        }
        return from.y - 6f;
    }

    private static Transform Find3D(string name)
    {
        foreach (Transform t in all)
        {
            if (t.name != name) continue;
            if (world2D != null && t.IsChildOf(world2D)) continue;
            return t;
        }
        return null;
    }

    private static Transform Find2D(string name)
    {
        if (world2D == null) return null;
        foreach (Transform t in all)
        {
            if (t.name == name && t.IsChildOf(world2D)) return t;
        }
        return null;
    }



    private static string NameOf(Transform t) { return t != null ? t.name : "缺失"; }
    private static string Pos(Transform t) { return t != null ? t.position.ToString("F1") : "?"; }
    private static float MaxWallDistance(Vector3 from, Vector3 dir, float max)
    {
        RaycastHit h;
        if (Physics.Raycast(from, dir, out h, max, ~0, QueryTriggerInteraction.Ignore))
            return h.distance;
        return max;
    }
}
