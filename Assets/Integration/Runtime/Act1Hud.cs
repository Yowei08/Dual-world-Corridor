// Act1Hud.cs
// 第一幕状态面板：把"有没有浇水、玻璃还挡不挡、齿轮咬没咬、门开没开"直接显示在屏幕上。
// 只用于第一幕验收，不参与机关逻辑。

using UnityEngine;
using UnityEngine.UI;

public class Act1Hud : MonoBehaviour
{
    public GrowthBridgeMechanism growth;
    public GearPairMechanism gear;
    public MechanismGate gate;
    public MechanismPlate plate201;
    public MechanismGate gate201;
    public ChainWeightMechanism chain;
    public MirrorSliderMechanism prism;
    public PastEchoMechanism echo;
    public GrowthBridgeMechanism growth302;
    public SealAndGate seals;
    public MechanismGate gate303;

    private Text label;
    private Transform p3, p2;
    private Transform cutPoint;
    private GameObject hudRoot;   // 调试面板根节点，F1 切换显隐
    private GameObject fragment2;
    private float nextHudRefresh, nextFragmentLookup;

    private void Start()
    {
        BuildUI();

        // 默认隐藏调试面板，按 F1 才显示，避免游戏画面被这堆信息挡着
        if (hudRoot != null)
        {
            hudRoot.SetActive(false);
        }
    }

    /// <summary>玩家开局可能是隐藏的，GameObject.Find 找不到，这里每帧按需重查（含未激活对象）。</summary>
    private void ResolvePlayers()
    {
        if (p3 == null)
        {
            var arr = Object.FindObjectsByType<PlayerController3D>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            if (arr.Length > 0) p3 = arr[0].transform;
        }
        if (p2 == null)
        {
            var arr = Object.FindObjectsByType<PlayerController2D>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            if (arr.Length > 0) p2 = arr[0].transform;
        }
    }

    private void Update()
    {
        // F1 显示/隐藏验收调试面板
        if (Input.GetKeyDown(KeyCode.F1) && hudRoot != null)
        {
            hudRoot.SetActive(!hudRoot.activeSelf);
        }

        if (label == null) return;

        // 调试键：G 强制开 2.01 的门，H 关门（用于区分"门坏了"还是"谜题没解"）
        if (Input.GetKeyDown(KeyCode.G) && gate201 != null)
        {
            gate201.Open();
            Debug.Log("[Debug] 强制打开 2.01 中门");
        }
        if (Input.GetKeyDown(KeyCode.H) && gate201 != null)
        {
            gate201.Close();
            Debug.Log("[Debug] 强制关闭 2.01 中门");
        }

        if (Time.unscaledTime < nextHudRefresh || !label.isActiveAndEnabled) return;
        nextHudRefresh = Time.unscaledTime + 0.25f;
        ResolvePlayers();
        label.text = Build();
    }

    private string Build()
    {
        System.Text.StringBuilder sb = new System.Text.StringBuilder();
        sb.AppendLine("=== 第一幕状态 ===");
        sb.AppendLine("当前世界: " + (DimensionState.Is2D ? "2D（过去）" : "3D（现在）"));
        if (p3 != null) sb.AppendLine("玩家3D 位置: " + p3.position.ToString("F2"));
        if (p2 != null) sb.AppendLine("玩家2D 位置: " + p2.position.ToString("F2"));
        sb.AppendLine("操作: Q 切维度 / E 浇水·拾取·拉杆 / 左键砍 / 1~9 传送 / G 强制开门");

        sb.AppendLine("--- 1.03 十年树木 ---");
        if (growth == null) sb.AppendLine("  未接 GrowthBridgeMechanism");
        else
        {
            sb.AppendLine("  浇水: " + (growth.IsWatered ? "✅ 已完成" : "❌ 未浇水（去 2D 树苗旁按 E）"));
            bool glassBlocking = growth.glassCollider2D != null
                ? growth.glassCollider2D.enabled
                : (growth.glassCollider != null && growth.glassCollider.enabled);
            sb.AppendLine("  2D 玻璃: " + (glassBlocking ? "挡路（未碎）" : "✅ 已碎"));
            sb.AppendLine("  3D 树桥: " + (growth.IsGrown ? "✅ 可通行" : (growth.IsWatered ? "生长中…" : "❌ 未出现")));
        }

        sb.AppendLine("--- 1.05 双墙齿轮 ---");
        if (gear == null) sb.AppendLine("  未接 GearPairMechanism");
        else
        {
            sb.AppendLine("  主动轮: " + (gear.driverRunning ? "转动中" : "静止（去拉杆按 E）"));
            sb.AppendLine("  咬合: " + (gear.IsMeshed ? "✅ 咬合" : "✗ 未咬合") + "   已转 " + gear.DrivenDegrees.ToString("F0") + "°");
        }
        if (gate != null) sb.AppendLine("  出口门: " + (gate.IsOpen ? "✅ 已开" : "关闭"));

        var guards = Object.FindObjectsByType<StaticGuard>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
        int alive = 0;
        foreach (var g in guards) if (!g.IsDead) alive++;
        sb.AppendLine("--- 1.04 静滞巡卫 ---   剩余 " + alive + " / " + guards.Length + "（左键 2 刀一只）");
        foreach (var g in guards)
        {
            sb.AppendLine("  " + g.name + ": " + (g.IsDead ? "已击倒" : ("剩余 " + (g.hitPoints - g.Hits) + " 刀")));
        }

        var frags = Object.FindObjectsByType<FragmentDoubleJump>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        bool picked = false, dj = false;
        foreach (var f in frags) { if (f.IsPickedUp) picked = true; if (f.DoubleJumpUnlocked) dj = true; }
        sb.AppendLine("--- 1.06 碎片一【共鸣之眼】---   " + (picked ? "✅ 已拾取" : "未拾取（走过去按 E）")
            + "   二段跳: " + (dj ? "✅ 已解锁" : "未解锁"));

        sb.AppendLine("--- 2.01 砍链配重 ---");
        if (chain != null)
        {
            sb.AppendLine("  砍断: " + (chain.IsCut ? "✅" : "未砍") + "   落地: " + (chain.HasLanded ? "✅" : "未落")
                + "   解题: " + (chain.IsSolved ? "✅" : "未"));
            if (chain.weight != null)
            {
                Collider wc = chain.weight.GetComponentInChildren<Collider>();
                float bottom = wc != null ? wc.bounds.min.y : chain.weight.position.y;
                sb.AppendLine("  配重底边 y=" + bottom.ToString("F2") + "（压板触发区 y≈6.0~7.1）");
            }
            if (p3 != null)
            {
                if (cutPoint == null)
                {
                    GameObject go = GameObject.Find("Chain_CutPoint");
                    if (go != null) cutPoint = go.transform;
                }
                if (cutPoint != null)
                {
                    float d = Vector3.Distance(p3.position, cutPoint.position);
                    sb.AppendLine("  距可砍点 " + d.ToString("F2") + " m（需 < 2.2）"
                        + (d < 2.2f ? " ✅" : " ← 走近一点"));
                }
            }
        }
        sb.AppendLine("  压板: " + (plate201 == null ? "—" : (plate201.IsPressed ? "✅ 已压下" : "未压下")));
        sb.AppendLine("  中门: " + (gate201 == null ? "—" : (gate201.IsOpen ? "✅ 已开" : "关闭")));

        var shiels = Object.FindObjectsByType<ShieldGuard>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
        int shieldAlive = 0;
        foreach (var g in shiels) if (!g.IsDead) shieldAlive++;
        sb.AppendLine("--- 2.02 盾巡卫 ---   剩余 " + shieldAlive + " / " + shiels.Length
            + "（正面弹刀，2D 是雕像，背后 2 刀）");

        sb.AppendLine("--- 2.03 聚光棱镜 ---");
        if (prism != null)
        {
            sb.AppendLine("  棱镜x=" + (prism.slider != null ? prism.slider.position.x.ToString("F1") : "?")
                + " / 水晶x=" + (prism.receiver != null ? prism.receiver.position.x.ToString("F1") : "?")
                + "   对准: " + (prism.IsAligned ? "✅" : "✗") + "   导通: " + (prism.IsSolved ? "✅" : "✗")
                + (prism.requirePastToSolve && prism.IsAligned && !prism.IsSolved ? "  ← 切 2D 导通" : ""));
        }
        else sb.AppendLine("  —");

        // 碎片二可能被隐藏（未放置 / 棱镜未导通），GameObject.Find 对 inactive 返回 null，
        // 之前因此每次开局都误报"已拾取"。这里按 inactive 也一起找。
        if (fragment2 == null && Time.unscaledTime >= nextFragmentLookup)
        {
            nextFragmentLookup = Time.unscaledTime + 2f;
            foreach (var g in Object.FindObjectsByType<GameObject>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (g.name == "Fragment_02") { fragment2 = g; break; }
        }

        string frag2State;
        if (fragment2 == null) frag2State = "已拾取（对象已销毁）";
        else if (!fragment2.activeInHierarchy) frag2State = "未放置 / 隐藏";
        else frag2State = "已出现（走过去按 E）";

        sb.AppendLine("--- 2.03 碎片二【刻度之心】---   "
            + frag2State
            + "   残影: " + (AbilityState.Echo ? "✅ 已解锁" : "未解锁"));

        sb.AppendLine("--- 手稿 / 存档点 ---   手稿: " + ManuscriptRegistry.Collected + " / " + ManuscriptRegistry.Total
            + "   存档: " + CheckpointSystem.Label + "（自动保存，掉落自动回退）");

        sb.AppendLine("--- 3.03 三封印 → 天象厅巨门 ---");
        if (seals != null)
        {
            sb.AppendLine("  ①树桥: " + (seals.Seal1Done ? "✅" : "✗")
                + "   ②拉杆齿轮: " + (seals.Seal2Done ? "✅" : "✗")
                + "   ③棱镜: " + (seals.Seal3Done ? "✅" : "✗"));
            sb.AppendLine("  巨门: " + (gate303 != null && gate303.IsOpen ? "✅ 已开（可以去第四场景）" : "关闭"));
        }
        else sb.AppendLine("  —");

        sb.AppendLine("--- 3.02 浇水树桥 ---   "
            + (growth302 == null ? "—"
               : (growth302.IsGrown ? "✅ 树桥已长成（可以过）"
                  : (growth302.IsWatered ? "已浇水，切回 3D 看桥长出来" : "未浇水（2D 走到树苗按 E）"))));

        sb.AppendLine("--- 2.05 残影双开 ---");
        if (echo != null)
        {
            sb.AppendLine("  A板(2D): " + (echo.AHeld ? "✅ 被踩住" : "✗ 未踩") + "   B板(3D): " + (echo.BHeld ? "✅ 被踩住" : "✗ 未踩"));
            sb.AppendLine("  残影: " + (echo.HasEcho ? ("在场，剩 " + echo.RemainingLife.ToString("F0") + "s，替踩A=" + (echo.IsHoldingPlateA ? "✅" : "✗")) : "无（2D 站上 A 板按右键）")
                + "   出口门: " + (echo.gate != null && echo.gate.IsOpen ? "✅ 已开" : "关闭"));
        }
        else sb.AppendLine("  —");

        AppendSwitchHint(sb);
        return sb.ToString();
    }

    /// <summary>把"此刻按 Q 能不能切"直接算出来显示，避免"按了没反应"这种静默失败。</summary>
    private void AppendSwitchHint(System.Text.StringBuilder sb)
    {
        sb.AppendLine("--- 切换可行性 ---");

        LayerMask ground = LayerMask.GetMask("Ground");
        LayerMask wall = LayerMask.GetMask("Wall");

        if (!DimensionState.Is2D)
        {
            if (p3 == null) { sb.AppendLine("  找不到 3D 玩家"); return; }

            Vector2 pos = new Vector2(p3.position.x, p3.position.y);
            RaycastHit2D hit = Physics2D.Raycast(pos, Vector2.down, 200f, ground);
            bool wallBlocked = Physics2D.OverlapBox(pos, new Vector2(0.2f, 0.2f), 0f, wall) != null;

            sb.AppendLine("  3D→2D: 脚下2D地面 = " + (hit.collider != null ? hit.collider.name : "❌ 没有")
                + (wallBlocked ? "  ⚠ 有2D墙重叠" : ""));
            sb.AppendLine(hit.collider != null && !wallBlocked
                ? "  → 按 Q 可以切 2D"
                : "  → 此处不能切 2D（去下一个平台）");
        }
        else
        {
            if (p2 == null) { sb.AppendLine("  找不到 2D 玩家"); return; }

            Vector2 feet = new Vector2(p2.position.x, p2.position.y - 0.5f);
            RaycastHit2D hit = Physics2D.Raycast(feet + Vector2.up * 0.6f, Vector2.down, 3f, ground);
            if (hit.collider == null) { sb.AppendLine("  2D→3D: 脚下没有 2D 地面"); return; }

            Import3D link = hit.collider.GetComponent<Import3D>();
            sb.AppendLine("  2D→3D: 脚下 = " + hit.collider.name + "  Import3D = "
                + (link == null ? "❌ 无（会被静默拒绝）" : (link.object3D != null ? "✅ → " + link.object3D.name : "⚠ 空")));
        }
    }

    private void BuildUI()
    {
        GameObject canvasGo = new GameObject("Act1HudUI");
        canvasGo.transform.SetParent(transform, false);
        Canvas canvas = canvasGo.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 400;

        GameObject bg = new GameObject("BG");
        bg.transform.SetParent(canvasGo.transform, false);
        hudRoot = bg;
        Image img = bg.AddComponent<Image>();
        img.color = new Color(0f, 0f, 0f, 0.6f);
        img.raycastTarget = false;

        RectTransform bgRt = bg.GetComponent<RectTransform>();
        bgRt.anchorMin = new Vector2(0f, 1f);
        bgRt.anchorMax = new Vector2(0f, 1f);
        bgRt.pivot = new Vector2(0f, 1f);
        bgRt.sizeDelta = new Vector2(820f, 470f);
        bgRt.anchoredPosition = new Vector2(12f, -12f);

        GameObject textGo = new GameObject("Text");
        textGo.transform.SetParent(bg.transform, false);
        label = textGo.AddComponent<Text>();
        label.font = Font.CreateDynamicFontFromOSFont(new[] { "Microsoft YaHei", "SimHei", "Arial" }, 15);
        label.fontSize = 15;
        label.alignment = TextAnchor.UpperLeft;
        label.color = Color.white;
        label.raycastTarget = false;

        RectTransform rt = textGo.GetComponent<RectTransform>();
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = new Vector2(10f, 8f);
        rt.offsetMax = new Vector2(-10f, -8f);
    }
}
