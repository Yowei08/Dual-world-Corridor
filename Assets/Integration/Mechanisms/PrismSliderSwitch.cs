// PrismSliderSwitch.cs —— 棱镜往复开关（新逻辑）
// 用法：挂在机关根节点（Mech_203_Prism）上，留空的引用会自动按名字找。
//
// 规则：
//   · 玩家站在手轮旁按 E → 蓝色棱镜在两个端点之间来回运动；再按 E 停止
//   · 玩家切到 2D → 棱镜停止（需要回来重新按 E 启动）
//   · 3D 棱镜的位置每帧同步给 2D 棱镜（同 X/Y，Z 保持 2D 平面）
//   · 3D 激光：前方射线，被 3D 接收器之外的物体挡住则不算命中
//   · 2D 激光：无遮挡，棱镜与 2D 接收器 X 对齐即视为命中
//   · 命中持续 holdTime 秒 → 打开机关门（3D 与 2D 门一起）

using UnityEngine;
using UnityEngine.Events;

public class PrismSliderSwitch : CanBeUseBehaviour
{
    [Header("棱镜")]
    public Transform prism3D;          // 3D 蓝色棱镜（沿 X 往复）
    public Transform prism2D;          // 2D 对应体（跟随 3D 的 X/Y）

    [Header("端点（留空则用轨道计算）")]
    public Transform rail;             // 底座/轨道，用它的 X 范围当端点
    public float fallbackHalfRange = 8f;

    [Header("接收器")]
    public Transform receiver3D;
    public Transform receiver2D;

    [Header("手轮 / 交互")]
    public Transform handwheel;
    public float interactRadius = 6f;
    public float moveSpeed = 2.5f;     // 米/秒
    public float alignTolerance = 1.2f; // 对准判定的 X 误差
    public float holdTime = 3f;        // 命中持续多少秒开门

    [Header("门")]
    [Tooltip("机关自己直接开的门（可空：总门由 LevelMechanismGate 聚合时留空）")]
    public MechanismGate gate3D;
    public MechanismGate gate2D;

    [Header("事件")]
    [Tooltip("棱镜对准满 holdTime、机关成立的那一刻发一次（锁存，不会重复）")]
    public UnityEvent onSolved;

    [Header("表现")]
    public LineRenderer beam3D;
    public LineRenderer beam2D;
    public float beamLength = 100f;
    public Color idleColor = new Color(0.55f, 0.6f, 0.65f, 0.7f);
    public Color hitColor = new Color(0.98f, 0.83f, 0.35f);

    // ---- 运行时状态 ----
    private bool running;
    private bool solved;
    private int dir = 1;
    private float minX, maxX;
    private float prismHalfWidth = 1f;
    private float holdClock;

    private Transform player3D;

    private void Awake()
    {
        if (onSolved == null) onSolved = new UnityEvent();
        AutoFind();

        if (rail != null)
        {
            var col = rail.GetComponent<Collider>();
            if (col != null)
            {
                minX = col.bounds.min.x;
                maxX = col.bounds.max.x;
            }
            else
            {
                // 没有碰撞体就用渲染器包围盒（选中的轨道常常只有网格）
                Renderer rr = rail.GetComponent<Renderer>();
                if (rr == null) rr = rail.GetComponentInChildren<Renderer>();
                if (rr != null)
                {
                    minX = rr.bounds.min.x;
                    maxX = rr.bounds.max.x;
                }
            }
        }

        if (maxX <= minX && prism3D != null && receiver3D != null)
        {
            float a = prism3D.position.x;
            float b = receiver3D.position.x;
            minX = Mathf.Min(a, b) - fallbackHalfRange;
            maxX = Mathf.Max(a, b) + fallbackHalfRange;
        }

        if (beam3D == null) beam3D = GetComponentInChildren<LineRenderer>();

        // 棱镜半宽（用于把移动范围限制在轨道内）
        if (prism3D != null)
        {
            Renderer pr = prism3D.GetComponentInChildren<Renderer>();
            if (pr != null) prismHalfWidth = Mathf.Max(0.2f, pr.bounds.extents.x);
        }
    }

    private void AutoFind()
    {
        if (prism3D == null) prism3D = FindT("A2_3D_Prism_Slider_03", false);
        if (prism2D == null) prism2D = FindT("A2_2D_Prism_Slider_03", true);
        if (receiver3D == null) receiver3D = FindT("A2_3D_Receiver_Crystal_Floating_Core_03", false);
        if (receiver2D == null) receiver2D = FindT("A2_2D_Receiver_Crystal_Floating_Core_03", true);
        if (rail == null) rail = FindT("A2_3D_Prism_Rail_Base_03", false);
        if (rail == null) rail = FindContains("Prism_Rail", false);
        if (rail == null) rail = FindContains("Rail", false);
        if (handwheel == null) handwheel = FindT("turn", false);
        if (handwheel == null) handwheel = FindT("A2_3D_Prism_Wheel_Rotor_03", false);
        if (handwheel == null) handwheel = FindT("Prism_Wheel", false);

        if (gate3D == null)
        {
            var go = GameObject.Find("Gate_203_Prism");
            if (go != null) gate3D = go.GetComponent<MechanismGate>();
        }
    }

    private static Transform FindContains(string part, bool twoD)
    {
        foreach (var go in Object.FindObjectsByType<GameObject>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (go == null) continue;
            if (!go.name.Contains(part)) continue;
            bool is2D = go.transform.position.z > 100f;
            if (is2D == twoD) return go.transform;
        }
        return null;
    }

    private static Transform FindT(string name, bool twoD)
    {
        foreach (var go in Object.FindObjectsByType<GameObject>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (go == null || go.name != name) continue;
            bool is2D = go.transform.position.z > 100f;
            if (is2D == twoD) return go.transform;
        }
        return null;
    }

    private bool inited;

    /// <summary>运行时兜底：引用或范围没算出来就在第一帧补齐（不依赖 Awake 时机）</summary>
    private void EnsureInit()
    {
        if (inited) return;

        if (prism3D == null || rail == null || receiver3D == null || handwheel == null) AutoFind();

        if (maxX <= minX)
        {
            if (rail != null)
            {
                var col = rail.GetComponent<Collider>();
                if (col != null) { minX = col.bounds.min.x; maxX = col.bounds.max.x; }
                else
                {
                    Renderer rr = rail.GetComponent<Renderer>();
                    if (rr == null) rr = rail.GetComponentInChildren<Renderer>();
                    if (rr != null) { minX = rr.bounds.min.x; maxX = rr.bounds.max.x; }
                }
            }

            if (maxX <= minX && prism3D != null && receiver3D != null)
            {
                float a = prism3D.position.x;
                float b = receiver3D.position.x;
                minX = Mathf.Min(a, b) - fallbackHalfRange;
                maxX = Mathf.Max(a, b) + fallbackHalfRange;
            }
        }

        if (prism3D != null && prismHalfWidth <= 0f)
        {
            Renderer pr = prism3D.GetComponentInChildren<Renderer>();
            if (pr != null) prismHalfWidth = Mathf.Max(0.2f, pr.bounds.extents.x);
        }

        inited = maxX > minX;

        if (inited)
            Debug.Log("[Prism] 初始化完成 轨道X=" + minX.ToString("F2") + ".." + maxX.ToString("F2")
                      + " 棱镜=" + (prism3D != null ? "OK" : "null") + " 接收器=" + (receiver3D != null ? "OK" : "null"));
    }

    /// <summary>按轨道实际长度刷新活动范围（每帧调用，保证跟得上轨道变化）</summary>
    private void RefreshRange()
    {
        if (rail == null) return;

        Bounds b;
        var col = rail.GetComponent<Collider>();
        if (col != null) b = col.bounds;
        else
        {
            Renderer rr = rail.GetComponent<Renderer>();
            if (rr == null) rr = rail.GetComponentInChildren<Renderer>();
            if (rr == null) return;
            b = rr.bounds;
        }

        float lo = b.min.x;
        float hi = b.max.x;
        if (hi - lo < 0.05f) return;

        minX = lo;
        maxX = hi;

        if (prism3D != null)
        {
            Renderer pr = prism3D.GetComponentInChildren<Renderer>();
            if (pr != null) prismHalfWidth = Mathf.Max(0.2f, pr.bounds.extents.x);
        }
    }

    private void Update()
    {
        EnsureInit();

        if (player3D == null)
        {
            var pc = Object.FindObjectsByType<PlayerController3D>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            if (pc.Length > 0) player3D = pc[0].transform;
        }

        // 维度变化 → 立即停止（回来必须重新按 E）
        if (DimensionState.Is2D != lastDim2D)
        {
            lastDim2D = DimensionState.Is2D;

            if (running)
            {
                running = false;
                Debug.Log("[Prism] 进入/离开 2D → 棱镜停止，需要重新按 E 启动");
            }
        }

        // 交互：站在手轮旁按 E 启停（门开过之后依然可以继续调整棱镜）
        if (handwheel != null && player3D != null && !DimensionState.Is2D && !DimensionState.Busy)
        {
            bool near = Vector3.Distance(player3D.position, handwheel.position) <= interactRadius;
            if (near && MechanismInput.InteractDown)
            {
                running = !running;
                Debug.Log(running ? "[Prism] 手轮启动，棱镜开始往复" : "[Prism] 手轮停止");
            }
        }

        // 3D 棱镜往复（严格限制在轨道范围内，含棱镜自身半宽）
        if (running && prism3D != null)
        {
            Vector3 p = prism3D.position;
            p.x += dir * moveSpeed * Time.deltaTime;

            // 每帧按轨道实际长度重算活动范围（轨道可能没碰撞体/被替换过）
            RefreshRange();

            // 棱镜要走满整根轨道：留出自身半宽，避免尾端悬空
            float lo = minX + prismHalfWidth;
            float hi = maxX - prismHalfWidth;
            if (hi < lo) { lo = minX; hi = maxX; }

            if (p.x >= hi) { p.x = hi; dir = -1; }
            if (p.x <= lo) { p.x = lo; dir = 1; }

            prism3D.position = p;
        }

        // 2D 棱镜跟随 3D 的 X/Y（Z 保持 2D 平面）
        if (prism3D != null && prism2D != null)
        {
            Vector3 a = prism3D.position;
            Vector3 b = prism2D.position;
            prism2D.position = new Vector3(a.x, a.y, b.z);
        }

        // 命中判定
        bool hit = IsHitting();

        // ★ 口径修正 ★ 只有 2D 算"对准"。
        // 3D 那条射线只是激光表现（IsHitting 里 3D 会打射线），
        // 把它当成"对准"会让指示灯在 3D 里乱亮，也会让机关在 3D 里被解开。
        bool aligned2D = hit && DimensionState.Is2D;
        IsAligned = aligned2D;

        if (aligned2D && !solved)
        {
            // ★ 灵敏度修正 ★
            // 2D 里棱镜一定是停着的：切维度会强制停表，2D 下也不响应手轮。
            // 所以"在 2D 命中接收器"就等价于"对准了并且停住了"，直接成立、立刻锁存。
            //
            // 旧版这里要求连续命中 holdTime(3 s) 才成立 —— 而棱镜在 3D 以 2.5 m/s 滑行，
            // 扫过 ±1.2 m 的晶体窗口只有约 0.96 s，玩家永远等不到那 3 秒，
            // 于是机关基本不会成立、指示灯永远不亮。这就是"指示器不灵敏"的真正原因。
            if (!running)
            {
                Solve();                                  // 停在对准位置 → 立刻成立
            }
            else if ((holdClock += Time.deltaTime) >= holdTime)
            {
                Solve();                                  // 保守：以后若有"2D 里也会滑"的 rig，仍按 holdTime 等
            }
        }
        else if (!aligned2D)
        {
            holdClock = 0f;
        }

        UpdateBeam(hit);
    }

    private bool lastDim2D = false;

    /// <summary>3D 射线可能被挡住；2D 视为无遮挡（只比 X）</summary>
    /// <summary>
    /// 棱镜当前是否对准接收器（实时，不锁存）。
    /// 解开后棱镜依旧可以继续往复，所以这个值会重新变 false——指示灯用它。
    /// </summary>
    public bool IsAligned { get; private set; }

    private bool IsHitting()
    {
        if (prism3D == null) return false;

        bool is2D = DimensionState.Is2D;

        if (is2D)
        {
            if (prism2D == null || receiver2D == null) return false;
            return Mathf.Abs(prism2D.position.x - receiver2D.position.x) <= alignTolerance;
        }

        // 设计如此：3D 不判命中，棱镜必须在 2D 世界激活。
        if (receiver3D == null) return false;

        Vector3 origin = prism3D.position;
        Vector3 target = receiver3D.position;
        Vector3 dirv = (target - origin);
        float dist = dirv.magnitude;
        if (dist < 0.01f) return true;

        RaycastHit hitInfo;
        if (Physics.Raycast(origin, dirv.normalized, out hitInfo, dist + 1.0f))
        {
            // 先撞到的就是接收器 → 命中；先撞到别的东西 → 被挡住
            return hitInfo.collider.transform.IsChildOf(receiver3D) || hitInfo.collider.transform == receiver3D;
        }

        return false;
    }

    private void UpdateBeam(bool hit)
    {
        Color c = hit ? hitColor : idleColor;

        // 3D 激光：方向垂直于轨道、朝接收器那一侧
        if (beam3D == null) beam3D = MakeBeam("Prism_Beam_3D");
        if (beam3D != null && prism3D != null)
        {
            Vector3 origin = prism3D.position;
            Vector3 dirv = BeamDirection();

            float len = beamLength;

            // 碰到碰撞体就截断（后面的部分不要）
            RaycastHit blocker;
            if (Physics.Raycast(origin, dirv, out blocker, beamLength))
            {
                len = Mathf.Min(len, blocker.distance);

                // 如果撞到的就是接收器，则画到接收器为止
                if (receiver3D != null && (blocker.collider.transform == receiver3D || blocker.collider.transform.IsChildOf(receiver3D)))
                    len = blocker.distance;
            }

            beam3D.SetPosition(0, origin);
            beam3D.SetPosition(1, origin + dirv * len);
            beam3D.startColor = c;
            beam3D.endColor = c;
            beam3D.widthMultiplier = hit ? 0.42f : 0.3f;
        }

        // 2D 不用激光：棱镜自身发光
        UpdatePrismGlow(hit, c);
    }

    /// <summary>激光方向：垂直于轨道，朝接收器所在的一侧</summary>
    private Vector3 BeamDirection()
    {
        float sign = 1f;

        if (prism3D != null && receiver3D != null)
            sign = (receiver3D.position.z >= prism3D.position.z) ? 1f : -1f;

        return new Vector3(0f, 0f, sign);
    }

    private Light glow2D;

    private void UpdatePrismGlow(bool hit, Color c)
    {
        if (prism2D == null) return;

        if (glow2D == null)
        {
            var existing = prism2D.GetComponentInChildren<Light>(true);
            if (existing != null) glow2D = existing;
            else
            {
                GameObject g = new GameObject("Prism2D_Glow");
                g.transform.SetParent(prism2D, false);
                glow2D = g.AddComponent<Light>();
                glow2D.type = LightType.Point;
                glow2D.range = 6f;
                glow2D.shadows = LightShadows.None;
            }
        }

        if (glow2D == null) return;

        glow2D.color = hit ? hitColor : idleColor;
        glow2D.intensity = hit ? 6f : 2.2f;
    }

    private LineRenderer MakeBeam(string name)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(transform, false);
        LineRenderer lr = go.AddComponent<LineRenderer>();
        lr.useWorldSpace = true;
        lr.positionCount = 2;
        lr.widthMultiplier = 0.12f;
        lr.numCapVertices = 2;
        lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

        Shader sh = Shader.Find("Sprites/Default");
        if (sh == null) sh = Shader.Find("Unlit/Color");
        if (sh != null) lr.material = new Material(sh);

        lr.startColor = idleColor;
        lr.endColor = idleColor;
        return lr;
    }

    private void Solve()
    {
        if (solved) return;
        solved = true;

        Debug.Log("[Prism] 激光命中接收器 " + holdTime + " 秒 → 机关成立（锁存）");

        // 门是可选的：Act3 的棱镜只是总门三个条件之一，由 LevelMechanismGate 聚合开门，
        // 这里不能再自己去开别人的门（上一版就是误开了 Act1 的 Gate_203_Prism）。
        if (gate3D != null) gate3D.Open();
        if (gate2D != null) gate2D.Open();

        if (onSolved != null) onSolved.Invoke();
    }

    /// <summary>调试/验证：手动切换开关</summary>
    public void ToggleRun()
    {
        running = !running;
        Debug.Log(running ? "[Prism] 启动（ToggleRun）" : "[Prism] 停止（ToggleRun）");
    }

    /// <summary>调试/验证：模拟维度切换导致的停止</summary>
    public void ForceDimensionStop()
    {
        if (!running) return;
        running = false;
        Debug.Log("[Prism] 维度切换 → 停止（ForceDimensionStop）");
    }

    public bool IsRunning { get { return running; } }

    /// <summary>棱镜机关是否已成立（锁存）。总门的第三个条件读这个，而不是读某扇门开没开。</summary>
    public bool Solved { get { return solved; } }

    /// <summary>调试：直接开门</summary>
    public void ForceSolve() { Solve(); }

    // ---------------- 交互提示（CanBeUse）----------------
    // 棱镜可以反复调（门开过之后也能继续对准），所以 CanUse 一直是 true。

    public override bool CanUse { get { return handwheel != null; } }

    public override float UseRange { get { return interactRadius; } }

    public override Vector3 UseAnchor
    {
        get { return handwheel != null ? handwheel.position + Vector3.up * 0.35f : transform.position; }
    }

    /// <summary>交互点在 3D 手轮上（本组件挂在根节点），量手轮本身。</summary>
    public override float DistanceTo(Vector3 worldPoint)
    {
        return handwheel == null ? float.MaxValue : Vector3.Distance(worldPoint, handwheel.position);
    }
}
