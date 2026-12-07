// GearSwitchPlayTest.cs
// 齿轮开关「单向」的 Play 模式自检：只能开不能关 / 开启后关闭交互 / 动画不回退。
//
// 为什么必须进 Play 才测：这三条都是运行时行为（CanInteract、把手的插值与定格、齿轮是否在转），
// 编辑模式下读到真值之前还要等 Awake。
//
// ★ 进 Play 会触发域重载 ★ 域重载会把 EditorApplication.update 的订阅和静态字段一起清掉，
//   所以"待跑标记"必须存 SessionState（它跨域重载保留），并且在 [InitializeOnLoadMethod] 里重连。
//   第一版就是把标记放静态字段 → 一进 Play 就丢了，自检静默不跑，只能靠人肉发现。
//
// 驱动方式：直接调 LevelGearLever.Activate() / MechanismLever.PullOnce() ——
// 这两个方法就是 Update 里"玩家按 E 且满足距离"之后唯一的那一行调用，
// 所以这条路径与被按键触发完全一致（Input 只参与判定，不参与开关逻辑）。

using System.Globalization;
using System.Text;
using UnityEditor;
using UnityEngine;

[InitializeOnLoad]
public static class GearSwitchPlayTest
{
    private const string Menu = "Tools/机关 v2/12. 齿轮开关单向自检（会进 Play）";
    private const string PendingKey = "GearSwitchPlayTest.pending";
    private const string StageKey = "GearSwitchPlayTest.stage";

    private static readonly StringBuilder Log = new StringBuilder();
    private static double nextAt;

    static GearSwitchPlayTest()
    {
        // 域重载（含进 Play 的那次）之后重新接上
        if (SessionState.GetBool(PendingKey, false))
            EditorApplication.update += Tick;
    }

    [MenuItem(Menu, false, 12)]
    public static void RunMenu()
    {
        if (EditorApplication.isPlaying)
        {
            Debug.LogWarning("[GearSwitchTest] 已经在 Play 里了：先停 Play 再点（这个菜单自己会进 Play）");
            return;
        }

        Log.Clear();
        SessionState.SetBool(PendingKey, true);
        SessionState.SetInt(StageKey, 0);
        EditorApplication.update -= Tick;
        EditorApplication.update += Tick;

        nextAt = EditorApplication.timeSinceStartup + 3.0;   // 等场景 + Awake
        Debug.Log("[GearSwitchTest] 开始：准备进 Play 跑齿轮开关单向自检");
        EditorApplication.EnterPlaymode();
    }

    private static void Tick()
    {
        if (!SessionState.GetBool(PendingKey, false)) return;
        if (!EditorApplication.isPlaying) return;
        if (EditorApplication.timeSinceStartup < nextAt) return;

        int stage = SessionState.GetInt(StageKey, 0);
        switch (stage)
        {
            case 0:
                Step0_Start();
                SessionState.SetInt(StageKey, 1);
                nextAt = EditorApplication.timeSinceStartup + 1.2;   // 等把手插值收敛
                break;

            case 1:
                Step1_AfterOpen();
                SessionState.SetInt(StageKey, 2);
                nextAt = EditorApplication.timeSinceStartup + 0.6;
                break;

            default:
                Step2_AfterExtraPresses();
                Finish();
                break;
        }
    }

    // ---------------- 三步 ----------------

    private static void Step0_Start()
    {
        Log.Clear();
        pass = 0; fail = 0;
        Log.AppendLine("===== 齿轮开关单向自检（Play 模式）=====");

        LevelGearLever lvl = Find();
        Check(lvl != null, "找到 2D 齿轮拉杆（LevelGearLever）");
        if (lvl == null) return;

        MechanismLever ml = lvl.GetComponent<MechanismLever>();
        Check(ml != null, "拉杆上有 MechanismLever");
        Check(!lvl.Activated, "开局未激活");
        Check(lvl.CanInteract, "开局可交互");
        Check(ml == null || !ml.IsPulled, "开局拉杆未扳下");
        Check(lvl.handle != null && Mathf.Abs(Mathf.DeltaAngle(lvl.handle.localEulerAngles.z, 0f)) < 1f,
              "开局把手在初始角（不会自己漂到扳下姿态）",
              lvl.handle != null ? lvl.handle.localEulerAngles.ToString("F1", CultureInfo.InvariantCulture) : "handle=null");

        // 第 1 次按 E
        lvl.Activate();
        if (ml != null) ml.PullOnce();

        Check(lvl.Activated, "① 第一次按 E 后 Activated = true");
        Check(!lvl.CanInteract, "② 开启后 CanInteract = false（交互已关闭）");
        Check(ml == null || !ml.CanInteract, "② 拉杆 CanInteract = false");
    }

    private static void Step1_AfterOpen()
    {
        LevelGearLever lvl = Find();
        if (lvl == null) return;

        float z = lvl.handle != null ? lvl.handle.localEulerAngles.z : 0f;
        Check(Mathf.Abs(Mathf.DeltaAngle(z, lvl.pulledAngle)) < 1.5f,
              "③ 把手已扳到终点角并停住",
              z.ToString("F1", CultureInfo.InvariantCulture) + "° / 目标 " + lvl.pulledAngle.ToString("F1", CultureInfo.InvariantCulture) + "°");
        Check(lvl.IsSpinning, "齿轮在转（开启后持续自转）");
    }

    private static void Step2_AfterExtraPresses()
    {
        LevelGearLever lvl = Find();
        if (lvl == null) return;

        MechanismLever ml = lvl.GetComponent<MechanismLever>();
        float before = lvl.handle != null ? lvl.handle.localEulerAngles.z : 0f;

        lvl.Activate();                 // 再按一次
        lvl.Activate();                 // 再按一次
        if (ml != null) { ml.PullOnce(); ml.Release(); }   // 连"松手"这条旧路径也调一次

        float after = lvl.handle != null ? lvl.handle.localEulerAngles.z : 0f;
        float delta = Mathf.Abs(Mathf.DeltaAngle(before, after));

        Check(delta < 0.01f, "③ 再按两次 E 动画不回退（角度变化 0°）",
              delta.ToString("F4", CultureInfo.InvariantCulture) + "°");
        Check(lvl.Activated, "① 依然保持开启（关不掉）");
        Check(!lvl.CanInteract, "② 交互依然关闭");
        Check(ml == null || ml.IsPulled, "① 拉杆依然保持扳下");

        // 总门：只满足齿轮一个条件时不该开
        GameObject gateGo = GameObject.Find("Gate_303_Seal");
        if (gateGo != null)
        {
            MechanismGate mg = gateGo.GetComponent<MechanismGate>();
            LevelMechanismGate lg = gateGo.GetComponent<LevelMechanismGate>();
            Check(mg != null && lg != null, "总门组件都在");
            if (mg != null && lg != null)
            {
                Check(lg.GearDone, "齿轮条件已满足");
                Check(!lg.AllDone && !mg.IsOpen, "齿轮单条件不越权开总门",
                      "prism=" + lg.PrismDone + " plate=" + lg.PlateDone);
            }
        }
    }

    // ---------------- 工具 ----------------

    private static int pass, fail;

    private static LevelGearLever Find()
    {
        return Object.FindFirstObjectByType<LevelGearLever>(FindObjectsInactive.Include);
    }

    private static void Check(bool ok, string what, string detail = "")
    {
        if (ok) { pass++; Log.AppendLine("  ✅ " + what + (detail.Length > 0 ? "  " + detail : "")); }
        else { fail++; Log.AppendLine("  ❌ " + what + (detail.Length > 0 ? "  " + detail : "")); }
    }

    private static void Finish()
    {
        SessionState.SetBool(PendingKey, false);
        SessionState.SetInt(StageKey, 0);
        EditorApplication.update -= Tick;

        Log.AppendLine("");
        Log.AppendLine("===== 通过 " + pass + " / 失败 " + fail + " =====");
        if (fail == 0) Log.AppendLine("ALL OK（单向锁存 / 交互关闭 / 动画不回退 三项成立）");
        Debug.Log(Log.ToString());

        if (EditorApplication.isPlaying) EditorApplication.ExitPlaymode();
    }
}
