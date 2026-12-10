// V2MechanismSetup.cs
// 把机关接进最新白模场景 Assets/Scenes/Map1_Whitebox_Flow_v2.unity。
// 与旧脚本的区别：
//   1) 目标场景换成 Assets/Scenes 下的 v2（队友重排过，坐标与交接表不同）
//   2) 不再做 Import3D / 分层手术 —— v2 场景自带完整运行时（Player3D/2D、相机、Center）
//   3) 门板高度、棱镜朝向、激光俯角全部从场景锚点现算，不写死
//   4) 机关直接引用场景里的 Player3D / Player2D
//
// 菜单：Tools / 机关 v2 / 1. 生成机关版副本
// 批处理：-executeMethod V2MechanismSetup.RunBatch

using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.SceneManagement;

public static class V2MechanismSetup
{
    private const string SrcPath = "Assets/Scenes/Map1_Whitebox_Flow_v2.unity";
    private const string DstPath = "Assets/Scenes/Map1_Whitebox_Flow_v2_机关版.unity";

    private static readonly StringBuilder Report = new StringBuilder();
    private static List<Transform> all = new List<Transform>();
    private static Transform world2D;
    private static Transform player3D;
    private static Transform player2D;
    private static int problems;

    [MenuItem("Tools/机关 v2/1. 生成机关版副本", false, 1)]
    public static void RunMenu()
    {
        Run();
        EditorUtility.DisplayDialog("机关 v2",
            problems == 0 ? "已生成：" + DstPath : problems + " 处问题，见 Console。", "好");
    }

    public static void RunBatch() { Run(); }

    public static void Run()
    {
        Report.Clear();
        problems = 0;

        if (!System.IO.File.Exists(SrcPath))
        {
            Debug.LogError("[V2] 找不到 " + SrcPath);
            return;
        }

        Scene scene = EditorSceneManager.OpenScene(SrcPath, OpenSceneMode.Single);
        EditorSceneManager.SaveScene(scene, DstPath);      // 之后都改副本

        all.Clear();
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true)) all.Add(t);
        }

        world2D = FindRoot(scene, "2DWorld");
        player3D = FindExact("Player3D", false);
        player2D = FindExact("Player2D", true);

        Report.AppendLine("===== v2 白模机关接入 =====");
        Report.AppendLine("源场景: " + SrcPath);
        Report.AppendLine("输出:   " + DstPath + "（原场景未修改）");
        Report.AppendLine("对象数: " + all.Count + " / 2DWorld=" + (world2D != null ? "有" : "缺失"));
        Report.AppendLine("玩家: 3D=" + NameOf(player3D) + " / 2D=" + NameOf(player2D));

        GameObject rigRoot = new GameObject("MechanismRigs");

        BuildGrowth(rigRoot.transform, "Mech_103_GrowthBridge",
            "Sprout_And_Stump", "Watering_Can", "Past_Glass_Barrier", "Living_Tree_Ramp_Reality");

        BuildGrowth(rigRoot.transform, "Mech_302_GrowthBridge",
            "Watering_Can_And_Sprout", null, null, "Sanctum_Tree_Ramp_Reality");

        BuildGears(rigRoot.transform);
        BuildChain(rigRoot.transform);
        BuildPrism(rigRoot.transform);
        BuildLaser(rigRoot.transform);
        BuildEcho(rigRoot.transform);

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        AssetDatabase.Refresh();

        Report.AppendLine("结论: " + (problems == 0 ? "六个机关已接线" : problems + " 处问题"));
        Debug.Log(Report.ToString());
    }

    // ---------------- 1.03 / 3.02 浇水树桥 ----------------
    private static void BuildGrowth(Transform parent, string rigName, string sprout, string can, string glass, string bridge)
    {
        Report.AppendLine("--- " + rigName + " ---");

        Transform tSprout = FindExact(sprout, true);
        Transform tCan = can != null ? FindExact(can, true) : null;
        Transform tGlass = glass != null ? FindExact(glass, true) : null;
        Transform tBridge = FindExact(bridge, false);

        Report.AppendLine("  树苗(2D)=" + NameOf(tSprout) + " 花洒(2D)=" + NameOf(tCan)
            + " 玻璃(2D)=" + NameOf(tGlass) + " 树桥(3D)=" + NameOf(tBridge));

        if (tSprout == null || tBridge == null)
        {
            problems++;
            return;
        }

        Collider bridgeCol = tBridge.GetComponent<Collider>();
        if (bridgeCol == null) bridgeCol = tBridge.gameObject.AddComponent<BoxCollider>();

        Collider glassCol = null;
        if (tGlass != null)
        {
            glassCol = tGlass.GetComponent<Collider>();
            if (glassCol == null) glassCol = tGlass.gameObject.AddComponent<BoxCollider>();
        }

        GameObject rig = Corner(parent, rigName, tSprout.position);
        GrowthBridgeMechanism gb = rig.GetComponent<GrowthBridgeMechanism>();
        if (gb == null) gb = rig.AddComponent<GrowthBridgeMechanism>();
        gb.player = player3D;
        gb.player2D = player2D;
        gb.sapling = tSprout;
        gb.wateringCan = tCan;
        gb.glassWall = tGlass;
        gb.glassCollider = glassCol;
        gb.bridge3D = tBridge;
        gb.bridgeCollider = bridgeCol;

        Report.AppendLine("  位置: 树苗 " + Pos(tSprout) + " / 树桥 " + Pos(tBridge));
    }

    // ---------------- 1.05 双墙齿轮 ----------------
    private static void BuildGears(Transform parent)
    {
        Report.AppendLine("--- 1.05 双墙齿轮 ---");

        Transform gL = FindExact("Gear_Left", false);
        Transform gR = FindExact("Gear_Right", false);
        Transform gL2 = FindExact("Gear_Left", true);
        Transform gR2 = FindExact("Gear_Right", true);
        Transform lever = FindExact("Central_Lever", false);
        Transform lintel = FindExact("Double_Lock_Gate_Lintel", false);

        if (gL == null || gR == null)
        {
            problems++;
            return;
        }

        GameObject rig = Corner(parent, "Mech_105_GearPair", gL.position);
        GearPairMechanism gp = rig.GetComponent<GearPairMechanism>();
        if (gp == null) gp = rig.AddComponent<GearPairMechanism>();
        gp.driverGear = gL;
        gp.drivenGear = gR;
        gp.driver2D = gL2;
        gp.driven2D = gR2;
        gp.autoFitRadiusFrom2D = true;

        float d3 = Vector3.Distance(gL.position, gR.position);
        float d2 = (gL2 != null && gR2 != null)
            ? Vector2.Distance(new Vector2(gL2.position.x, gL2.position.y), new Vector2(gR2.position.x, gR2.position.y))
            : -1f;
        Report.AppendLine("  3D 间距 " + d3.ToString("F1") + " m（应咬不上）");
        Report.AppendLine("  2D 间距 " + (d2 < 0 ? "无副本" : d2.ToString("F2") + " m → 半径 " + (d2 * 0.5f).ToString("F2")));

        if (lever != null)
        {
            MechanismLever ml = lever.GetComponent<MechanismLever>();
            if (ml == null) ml = lever.gameObject.AddComponent<MechanismLever>();
            ml.pivot = lever;
            ml.player = player3D;
            ml.player2D = player2D;
            if (ml.onPulled == null) ml.onPulled = new UnityEvent();
            UnityEventTools.AddPersistentListener(ml.onPulled, gp.ToggleDriver);
            Report.AppendLine("  拉杆 " + Pos(lever) + "（3D 按 E）");
        }

        // 门：底边贴住拉杆所在的走道高度
        float floorY = lever != null ? lever.position.y : gL.position.y;
        if (lintel != null)
        {
            GameObject gate = Gate(parent, "Gate_105_DoubleLock", lintel, floorY);
            MechanismGate mg = gate.GetComponent<MechanismGate>();
            if (mg != null)
            {
                if (gp.onCompleted == null) gp.onCompleted = new UnityEvent();
                UnityEventTools.AddPersistentListener(gp.onCompleted, mg.Open);
            }
            Report.AppendLine("  门底边 y=" + floorY.ToString("F2") + "（对齐拉杆高度）");
        }
    }

    // ---------------- 2.01 砍链配重 ----------------
    private static void BuildChain(Transform parent)
    {
        Report.AppendLine("--- 2.01 砍链配重 ---");

        Transform chain = FindExact("Workshop_Cuttable_Chain_3D", false);
        Transform weight = FindExact("Counterweight", false);
        Transform plate = FindExact("Weight_Pressure_Plate", false);
        Transform lintel = FindExact("Counterweight_Gate_Lintel", false);

        if (chain == null || weight == null || plate == null)
        {
            Report.AppendLine("  锚点缺失");
            problems++;
            return;
        }

        Rigidbody rb = weight.GetComponent<Rigidbody>();
        if (rb == null) rb = weight.gameObject.AddComponent<Rigidbody>();
        rb.mass = 8f;
        rb.isKinematic = true;
        rb.useGravity = false;

        if (weight.GetComponent<FixedJoint>() == null) weight.gameObject.AddComponent<FixedJoint>();

        MechanismWeight mw = weight.GetComponent<MechanismWeight>();
        if (mw == null) mw = weight.gameObject.AddComponent<MechanismWeight>();
        mw.weight = 2f;
        mw.activeIn = DimensionMode.Both;

        Collider pc = plate.GetComponent<Collider>();
        if (pc == null) pc = plate.gameObject.AddComponent<BoxCollider>();
        pc.isTrigger = true;

        MechanismPlate mp = plate.GetComponent<MechanismPlate>();
        if (mp == null) mp = plate.gameObject.AddComponent<MechanismPlate>();
        mp.activeIn = DimensionMode.Both;
        mp.requiredWeight = 1f;
        mp.plateVisual = plate;

        ChainWeightMechanism cm = chain.GetComponent<ChainWeightMechanism>();
        if (cm == null) cm = chain.gameObject.AddComponent<ChainWeightMechanism>();
        cm.weight = rb;
        cm.plate = mp;
        cm.plateTop = plate;
        cm.chainVisual = chain;
        cm.cuttableIn = DimensionMode.Present3D;

        Report.AppendLine("  链 " + Pos(chain) + " / 配重 " + Pos(weight) + " / 压板 " + Pos(plate));

        if (lintel != null)
        {
            GameObject gate = Gate(parent, "Gate_201_Counterweight", lintel, plate.position.y);
            MechanismGate mg = gate.GetComponent<MechanismGate>();
            if (mg != null)
            {
                if (cm.onSolved == null) cm.onSolved = new UnityEvent();
                UnityEventTools.AddPersistentListener(cm.onSolved, mg.Open);
            }
            Report.AppendLine("  门底边 y=" + plate.position.y.ToString("F2") + "（对齐压板高度）");
        }
    }

    // ---------------- 2.03 聚光棱镜 ----------------
    private static void BuildPrism(Transform parent)
    {
        Report.AppendLine("--- 2.03 聚光棱镜 ---");

        Transform rail = FindExact("Prism_Rail", false);
        Transform wheel = FindExact("Prism_Wheel", false);
        Transform crystal = FindExact("Receiver_Crystal", false);

        if (rail == null || crystal == null)
        {
            problems++;
            return;
        }

        Vector3 pivotPos = wheel != null
            ? new Vector3((rail.position.x + wheel.position.x) * 0.5f, rail.position.y, (rail.position.z + wheel.position.z) * 0.5f)
            : rail.position;

        GameObject rig = Corner(parent, "Mech_203_Prism", pivotPos);

        GameObject pivot = new GameObject("Prism_Pivot");
        pivot.transform.SetParent(rig.transform, false);
        pivot.transform.position = pivotPos;

        Vector3 aim = crystal.position - pivotPos;
        aim.y = 0f;
        Quaternion baseRot = aim.sqrMagnitude > 0.01f ? Quaternion.LookRotation(aim.normalized, Vector3.up) : Quaternion.identity;
        pivot.transform.rotation = baseRot * Quaternion.Euler(-30f, 0f, 0f);

        GameObject body = GameObject.CreatePrimitive(PrimitiveType.Cube);
        body.name = "Prism_Body";
        body.transform.SetParent(pivot.transform, false);
        body.transform.localPosition = Vector3.zero;
        body.transform.localScale = new Vector3(0.9f, 0.9f, 0.9f);

        PrismMechanism pm = rig.GetComponent<PrismMechanism>();
        if (pm == null) pm = rig.AddComponent<PrismMechanism>();
        pm.pivot = pivot.transform;
        pm.beamOrigin = pivot.transform;
        pm.receiver = crystal;
        pm.wheelVisual = wheel;
        pm.player = player3D;
        pm.stepAngle = 15f;
        pm.interactRadius = 6f;

        Report.AppendLine("  枢轴 " + Pos(pivot.transform) + " / 水晶 " + Pos(crystal) + " / 手轮 " + NameOf(wheel));
    }

    // ---------------- 3.01 异面掩体 ----------------
    private static void BuildLaser(Transform parent)
    {
        Report.AppendLine("--- 3.01 异面掩体 ---");

        Transform eye = FindExact("Laser_Eye", false);
        List<Transform> covers = FindAllExact("Laser_Cover_Left_Column", false);

        if (eye == null)
        {
            problems++;
            return;
        }

        GameObject rig = Corner(parent, "Mech_301_Laser", eye.position);

        Vector3 focus = eye.position + eye.forward * 10f;
        if (covers.Count > 0)
        {
            Vector3 sum = Vector3.zero;
            foreach (Transform c in covers) sum += c.position;
            focus = sum / covers.Count;
        }

        Vector3 dir = focus - eye.position;
        if (dir.sqrMagnitude > 0.01f)
        {
            rig.transform.rotation = Quaternion.LookRotation(dir.normalized, Vector3.up);
        }

        LaserCoverMechanism lm = rig.GetComponent<LaserCoverMechanism>();
        if (lm == null) lm = rig.AddComponent<LaserCoverMechanism>();
        lm.eye = rig.transform;
        lm.player = player3D;
        lm.beamLength = 40f;
        lm.sweepDegrees = 22f;
        lm.period = 5f;
        lm.knockback = 3f;

        int added = 0;
        foreach (Transform c in covers)
        {
            if (c.GetComponent<DimensionCover>() == null)
            {
                DimensionCover dc = c.gameObject.AddComponent<DimensionCover>();
                dc.existsIn = DimensionMode.Present3D;
                dc.toggleRenderers = false;
                added++;
            }
        }

        Report.AppendLine("  眼 " + Pos(eye) + " / 掩体 " + added + " 根 / 瞄准点 " + focus.ToString("F1"));
    }

    // ---------------- 2.05 过去残影 ----------------
    private static void BuildEcho(Transform parent)
    {
        Report.AppendLine("--- 2.05 过去残影 ---");

        Transform plateA = FindExact("A_Past_Clone_Plate", true);
        Transform plateB = FindExact("B_Reality_Exit_Plate", false);
        Transform lintel = FindExact("Echo_Double_Lock_Lintel", false);

        if (plateA == null || plateB == null)
        {
            problems++;
            return;
        }

        MechanismPlate a = MakePlate(plateA, DimensionMode.Past2D);
        MechanismPlate b = MakePlate(plateB, DimensionMode.Present3D);

        GameObject rig = Corner(parent, "Mech_205_PastEcho", plateB.position);
        PastEchoMechanism pe = rig.GetComponent<PastEchoMechanism>();
        if (pe == null) pe = rig.AddComponent<PastEchoMechanism>();
        pe.player = player3D;
        pe.player2D = player2D;
        pe.plate2D = a;
        pe.plate3D = b;

        if (lintel != null)
        {
            GameObject gate = Gate(parent, "Gate_205_Echo", lintel, plateB.position.y);
            pe.gate = gate.GetComponent<MechanismGate>();
            Report.AppendLine("  门底边 y=" + plateB.position.y.ToString("F2") + "（对齐 B 板高度）");
        }

        Report.AppendLine("  A(2D) " + Pos(plateA) + " / B(3D) " + Pos(plateB));
    }

    // ---------------- 工具 ----------------

    private static MechanismPlate MakePlate(Transform t, DimensionMode mode)
    {
        Collider c = t.GetComponent<Collider>();
        if (c == null) c = t.gameObject.AddComponent<BoxCollider>();
        c.isTrigger = true;

        MechanismPlate p = t.GetComponent<MechanismPlate>();
        if (p == null) p = t.gameObject.AddComponent<MechanismPlate>();
        p.activeIn = mode;
        p.requiredWeight = 1f;
        p.plateVisual = t;
        return p;
    }

    /// <summary>建门：底边贴在 floorY，向上滑开。</summary>
    private static GameObject Gate(Transform parent, string name, Transform lintel, float floorY)
    {
        const float height = 6f;

        GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.position = new Vector3(lintel.position.x, floorY + height * 0.5f, lintel.position.z);
        go.transform.localScale = new Vector3(8f, height, 0.6f);

        MechanismGate mg = go.AddComponent<MechanismGate>();
        mg.doorPanel = go.transform;
        mg.openOffset = new Vector3(0f, height, 0f);
        return go;
    }

    private static GameObject Corner(Transform parent, string name, Vector3 position)
    {
        GameObject existing = null;
        foreach (Transform t in parent)
        {
            if (t.name == name) { existing = t.gameObject; break; }
        }
        if (existing != null) return existing;

        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.position = position;
        return go;
    }

    private static Transform FindRoot(Scene scene, string name)
    {
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            if (root.name == name) return root.transform;
        }
        return null;
    }

    /// <summary>按名字找；is2D 用"是否属于 2DWorld"判断（这个场景的 2D 是世界根节点下的偏移）。</summary>
    private static Transform FindExact(string name, bool is2D)
    {
        foreach (Transform t in all)
        {
            if (t.name != name) continue;
            bool in2D = world2D != null && t.IsChildOf(world2D);
            if (in2D == is2D) return t;
        }
        return null;
    }

    private static List<Transform> FindAllExact(string name, bool is2D)
    {
        List<Transform> list = new List<Transform>();
        foreach (Transform t in all)
        {
            if (t.name != name) continue;
            bool in2D = world2D != null && t.IsChildOf(world2D);
            if (in2D == is2D) list.Add(t);
        }
        return list;
    }

    private static string NameOf(Transform t) { return t != null ? t.name : "缺失"; }
    private static string Pos(Transform t) { return t != null ? t.position.ToString("F1") : "?"; }
}
