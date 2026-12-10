// GearPairMechanism.cs  (v2 双世界齿轮机关)
// 齿轮机关（通用，可给后续关卡复用）
//
// 逻辑（按需求重写）：
//   ① 两个齿轮一开始都不转
//   ② 3D 里拨开关 → 只有【3D 的两个齿轮】开始转（纯表现，不计通过）
//   ③ 2D 里拨开关 → 【2D 的两个齿轮】开始转，并判定机关通过
//   ④ 通过时把 2D / 3D 两个通往下一关的门一起打开
//   ⑤ 同组两个齿轮转向相反
//   ⑥ 开关有"两个状态"的动作动画
//
// 用法（后续关卡）：挂一个空物体 → 接 4 个齿轮 + 两个开关 + 两个门 → 即可。

using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

public class GearPairMechanism : CanBeUseBehaviour
{
    [Header("齿轮（3D）")]
    public Transform driverGear;
    public Transform drivenGear;

    [Header("齿轮（2D 副本）")]
    public Transform driver2D;
    public Transform driven2D;

    [Header("开关")]
    [Tooltip("3D 世界里的开关（拨动只影响 3D 齿轮，不算通过）")]
    public Transform switch3D;
    [Tooltip("2D 世界里的开关（拨动 = 机关通过）")]
    public Transform switch2D;
    [Tooltip("开关拨动的角度（两个状态之间）")]
    public float switchAngle = 42f;
    [Tooltip("开关动作时长（秒）")]
    public float switchAnimTime = 0.25f;
    [Tooltip("2D 开关：左右方向的交互宽度（米，越大越好按）")]
    public float interactWidth2D = 2.6f;
    [Tooltip("2D 开关：上下方向的交互高度（米）")]
    public float interactHeight2D = 1.8f;
    [Tooltip("2D 开关：纵深容差（2D 同平面，一般用不到太大）")]
    public float interactRadius2D = 1.2f;

    [Header("玩家")]
    public Transform player2D;

    [Header("要打开的门")]
    [Tooltip("通过时一起打开的门（2D / 3D 都放进来）")]
    public MechanismGate[] gatesToOpen;

    [Header("旋转")]
    [Tooltip("2D 副本存在时，自动把半径设成副本间距的一半")]
    public bool autoFitRadiusFrom2D = true;
    public float driverRadius = 1.65f;
    public float drivenRadius = 1.65f;

    [Tooltip("从网格包围盒自动推断盘面法线（最薄的方向）")]
    public bool autoAxisFromBounds = true;
    public Vector3 fallbackWorldAxis = Vector3.forward;

    [Tooltip("齿轮转速（度/秒）")]
    public float driverSpeed = 72f;

    [Tooltip("齿间隙（兼容旧接线，表现用）")]
    public float toothGap = 0.15f;
    [Tooltip("需要转多少圈（兼容旧接线，判通过由 2D 开关决定）")]
    public float requiredTurns = 1f;

    [Header("状态")]
    public bool driverRunning;              // 兼容旧接线（= 3D 开关状态）
    public bool spinning3D;                 // 3D 齿轮是否在转
    public bool spinning2D;                 // 2D 齿轮是否在转

    [Header("事件")]
    public UnityEvent onMeshed;
    public UnityEvent onUnmeshed;
    public UnityEvent onCompleted;

    public bool IsMeshed { get; private set; }
    public bool Completed { get; private set; }
    private bool diagLogged;
    public float DrivenDegrees { get; private set; }
    public float LastDistance { get; private set; }
    public float GapError { get; private set; }

    // 开关动画状态
    private bool switch3DOn;
    private bool switch2DOn;
    private Quaternion switch3DHome;
    private Quaternion switch2DHome;
    private Quaternion switch3DTarget;
    private Quaternion switch2DTarget;

    private void Awake()
    {
        // 有些流程会把机关组件禁用来"暂不生效"，这里强制启用，
        // 否则 Update 不跑，齿轮就不会转、开关也没有动画。
        if (!enabled) enabled = true;
        if (onMeshed == null) onMeshed = new UnityEvent();
        if (onUnmeshed == null) onUnmeshed = new UnityEvent();
        if (onCompleted == null) onCompleted = new UnityEvent();

        if (driverGear == null) Debug.LogError("[Gear] driverGear 没接", this);
        if (drivenGear == null) Debug.LogError("[Gear] drivenGear 没接", this);

        if (autoFitRadiusFrom2D && driver2D != null && driven2D != null)
        {
            float sep = ScreenDistance(driver2D.position, driven2D.position);
            driverRadius = drivenRadius = Mathf.Max(0.2f, sep * 0.5f);
        }

        // 记录开关初始姿态（第 1 状态）
        if (switch3D != null)
        {
            switch3DHome = switch3D.localRotation;
            switch3DTarget = switch3DHome;
        }

        if (switch2D != null)
        {
            switch2DHome = switch2D.localRotation;
            switch2DTarget = switch2DHome;
        }

        // 解除静态批处理（否则运行时旋转无效）
        Unfreeze(driverGear); Unfreeze(drivenGear);
        CacheCenter(driverGear); CacheCenter(drivenGear);
        CacheCenter(driver2D); CacheCenter(driven2D);
        Unfreeze(driver2D); Unfreeze(driven2D);

        // 开局两个齿轮都不转
        spinning3D = false;
        spinning2D = false;
        driverRunning = false;
    }

    private int lastTickFrame = -1;

    /// <summary>外部全局 ticker 兜底调用；同一帧不会重复执行</summary>
    public void Tick()
    {
        if (lastTickFrame == Time.frameCount) return;
        lastTickFrame = Time.frameCount;
        TickCore();
    }

    private void Update()
    {
        Tick();
    }

    private void TickCore()
    {
        // ---------- 2D 交互：靠近 2D 开关按 E ----------
        if (!Completed && switch2D != null && DimensionState.ActiveIn(DimensionMode.Past2D) && !DimensionState.Busy)
        {
            Transform who = (DimensionState.Is2D && player2D != null) ? player2D : null;

            if (who != null)
            {
                // 矩形判定：左右更宽、上下更窄（横向靠得近/远都算，纵向仍按开关高度）
                Vector3 d = who.position - switch2D.position;

                bool inX = Mathf.Abs(d.x) <= interactWidth2D;
                bool inY = Mathf.Abs(d.y) <= interactHeight2D;
                bool inZ = Mathf.Abs(d.z) <= Mathf.Max(interactRadius2D, 1.5f);   // 2D 同一平面，给足纵深余量

                if (inX && inY && inZ && MechanismInput.InteractDown)
                {
                    ToggleSwitch2D();
                }
            }
        }

        // ---------- 开关动画（两个状态之间插值） ----------
        float k = switchAnimTime > 0.01f ? Time.deltaTime / switchAnimTime : 1f;

        // 已经开启的开关：硬锁在终点姿态，任何外部动画/再次交互都推不动它
        if (switch3D != null)
        {
            switch3D.localRotation = switch3DOn
                ? switch3DTarget
                : Quaternion.Slerp(switch3D.localRotation, switch3DTarget, k);
        }

        if (switch2D != null)
        {
            switch2D.localRotation = switch2DOn
                ? switch2DTarget
                : Quaternion.Slerp(switch2D.localRotation, switch2DTarget, k);
        }

        // ---------- 齿轮转动 ----------
        // timeScale=0（暂停/剧情）时也要转，所以用 unscaled 兜底
        float dt = Time.deltaTime > 0.0001f ? Time.deltaTime : Time.unscaledDeltaTime;

        if (spinning3D) SpinPair(driverGear, drivenGear, dt);
        if (spinning2D) SpinPair(driver2D, driven2D, dt);

        // 一次性诊断：确认到底转到哪个物体上
        if ((spinning3D || spinning2D) && !diagLogged)
        {
            diagLogged = true;
            Debug.Log("[Gear] 转动目标 driverGear=" + (driverGear != null ? driverGear.name + "@" + driverGear.position.ToString("F1") : "null")
                + " drivenGear=" + (drivenGear != null ? drivenGear.name : "null")
                + " driver2D=" + (driver2D != null ? driver2D.name : "null")
                + " dt=" + dt.ToString("F4") + " timeScale=" + Time.timeScale.ToString("F2"));
        }

        // ---------- 咬合距离（表现用） ----------
        bool is2D = DimensionState.Is2D;
        Transform a = (is2D && driver2D != null) ? driver2D : driverGear;
        Transform b = (is2D && driven2D != null) ? driven2D : drivenGear;

        if (a != null && b != null)
        {
            LastDistance = is2D ? ScreenDistance(a.position, b.position) : Vector3.Distance(a.position, b.position);
            GapError = Mathf.Abs(LastDistance - (driverRadius + drivenRadius));
        }
    }

    // ============================================================ 齿轮

    /// <summary>一对齿轮：主动正转、从动反转（转向相反）</summary>
    private void SpinPair(Transform driver, Transform driven, float dt)
    {
        if (driver != null)
        {
            Vector3 ax = AxisOf(driver);
            Spin(driver, ax, driverSpeed * dt);

            if (!IsMeshed) { IsMeshed = true; if (onMeshed != null) onMeshed.Invoke(); }
        }

        if (driven != null)
        {
            Vector3 ax = AxisOf(driven);
            float ratio = driverRadius / Mathf.Max(0.01f, drivenRadius);
            float deg = -driverSpeed * ratio * dt;
            Spin(driven, ax, deg);
            DrivenDegrees += Mathf.Abs(deg);
        }
    }

    // 齿轮"视觉中心"在本地空间的偏移（开局算一次，之后不再用 AABB，避免抖动/漂移）
    private static readonly Dictionary<Transform, Vector3> GearLocalCenter = new Dictionary<Transform, Vector3>();

    private static void CacheCenter(Transform gear)
    {
        if (gear == null || GearLocalCenter.ContainsKey(gear)) return;

        Bounds b = new Bounds(gear.position, Vector3.zero);
        bool has = false;

        foreach (Renderer r in gear.GetComponentsInChildren<Renderer>())
        {
            if (!has) { b = r.bounds; has = true; }
            else b.Encapsulate(r.bounds);
        }

        Vector3 worldCenter = has ? b.center : gear.position;
        GearLocalCenter[gear] = gear.InverseTransformPoint(worldCenter);
    }

    /// <summary>
    /// 只绕"齿轮自己的中心"自转：
    /// 圆心 = 缓存的本地中心偏移经当前变换得到的点，每帧都跟着自己走，
    /// 所以既不会公转、也不会漂移。
    /// </summary>
    private static void Spin(Transform gear, Vector3 worldAxis, float degrees)
    {
        if (gear == null || Mathf.Abs(degrees) < 0.0001f) return;

        CacheCenter(gear);

        Vector3 center = gear.TransformPoint(GearLocalCenter[gear]);
        gear.RotateAround(center, worldAxis, degrees);
    }

    /// <summary>解除静态批处理，否则运行时转动看不到</summary>
    private static void Unfreeze(Transform t)
    {
        if (t == null) return;

        GameObjectUtilityFlags(t);
        foreach (Transform child in t) GameObjectUtilityFlags(child);
    }

    private static void GameObjectUtilityFlags(Transform t)
    {
        if (t == null) return;

        // static 标记会让网格参与批处理，Transform 改动不再生效
        t.gameObject.isStatic = false;
    }

    private static bool IsDiscPart(string name)
    {
        return name.StartsWith("Tooth") || name.StartsWith("Outer_Rim") || name.StartsWith("Hub")
            || name.StartsWith("Gear") || name.StartsWith("Rim");
    }

    private Vector3 AxisOf(Transform gear)
    {
        if (!autoAxisFromBounds) return fallbackWorldAxis.normalized;
        if (gear == null) return fallbackWorldAxis.normalized;

        Bounds bounds = new Bounds(gear.position, Vector3.zero);
        bool has = false;

        foreach (Renderer r in gear.GetComponentsInChildren<Renderer>())
        {
            if (!r.enabled) continue;
            if (!has) { bounds = r.bounds; has = true; }
            else bounds.Encapsulate(r.bounds);
        }

        if (!has) return fallbackWorldAxis.normalized;

        Vector3 s = bounds.size;
        if (s.x <= s.y && s.x <= s.z) return Vector3.right;
        if (s.y <= s.x && s.y <= s.z) return Vector3.up;
        return Vector3.forward;
    }

    private static float ScreenDistance(Vector3 a, Vector3 b)
    {
        return new Vector2(a.x - b.x, a.y - b.y).magnitude;
    }

    // ============================================================ 开关

    /// <summary>旧接线兼容：等同于"拨 3D 开关"（只转 3D 齿轮，不算通过）</summary>
    public void ToggleDriver() { ToggleSwitch3D(); }

    public void SetDriverRunning(bool running)
    {
        // 开关一旦开启就不能再关掉，所以 false 不生效
        if (running) TurnOn3D();
    }

    /// <summary>3D 开关：拨一次就开，之后不可关闭</summary>
    public void ToggleSwitch3D() { TurnOn3D(); }

    public void TurnOn3D()
    {
        if (!enabled) enabled = true;

        if (switch3DOn) return;                 // 已开启 → 忽略

        switch3DOn = true;
        spinning3D = true;
        driverRunning = true;

        if (switch3D != null) switch3DTarget = switch3DHome * Quaternion.Euler(0f, 0f, -switchAngle);   // 3D：负向

        MechanismSounds.PlayGearLever();
        Debug.Log("[Gear] 3D 开关 ON（不可再关闭）→ 只有 3D 齿轮转动（不通过）");
    }

    /// <summary>保留接口：开关不可关闭，这里什么都不做</summary>
    public void TurnOff3D() { }

    /// <summary>
    /// 2D 开关：拨一次就开，之后不可关闭。
    /// 外观方向与 3D 相反（2D 世界是镜像的），所以角度取 +switchAngle。
    /// </summary>
    public void ToggleSwitch2D()
    {
        if (!enabled) enabled = true;

        if (switch2DOn) return;                 // 已开启 → 忽略

        switch2DOn = true;
        spinning2D = true;

        if (switch2D != null) switch2DTarget = switch2DHome * Quaternion.Euler(0f, 0f, switchAngle);

        MechanismSounds.PlayGearLever();
        Debug.Log("[Gear] 2D 开关 ON（不可再关闭）→ 2D 齿轮转动 + 机关通过");

        Complete();
    }

    /// <summary>保留接口：开关不可关闭，这里什么都不做</summary>
    public void TurnOff2D() { }

    public void TurnOn2D() { ToggleSwitch2D(); }

    // ============================================================ 通过

    private void Complete()
    {
        if (Completed) return;

        Completed = true;

        // 打开 2D / 3D 两个门
        if (gatesToOpen != null)
        {
            for (int i = 0; i < gatesToOpen.Length; i++)
            {
                if (gatesToOpen[i] == null) continue;
                gatesToOpen[i].Open();
                Debug.Log("[Gear] 开门: " + gatesToOpen[i].name);
            }
        }

        if (onCompleted != null) onCompleted.Invoke();
    }

    /// <summary>调试/重置</summary>
    public void ResetMechanism()
    {
        Completed = false;
        switch2DOn = false;
        switch3DOn = false;
        spinning2D = false;
        spinning3D = false;
        driverRunning = false;

        if (switch3D != null) switch3DTarget = switch3DHome;
        if (switch2D != null) switch2DTarget = switch2DHome;
    }

    // ---------------- 交互提示（CanBeUse）----------------
    // 2D 拉杆：机关通过之后不再提示（ToggleSwitch2D 也一起关掉，口径一致）。
    // 触发器在 2D 世界，所以提示只该在 2D 出现。

    public override bool CanUse { get { return !Completed && switch2D != null; } }

    public override float UseRange { get { return Mathf.Max(interactWidth2D, interactHeight2D) + 1f; } }

    public override Vector3 UseAnchor
    {
        get { return switch2D != null ? switch2D.position + Vector3.up * 0.9f : transform.position; }
    }

    public override DimensionMode UseWorld { get { return DimensionMode.Past2D; } }

    /// <summary>交互点在 2D 拉杆上（本组件挂在 3D 根节点），所以只能比 X/Y，且必须量拉杆本身。</summary>
    public override float DistanceTo(Vector3 worldPoint)
    {
        if (switch2D == null) return float.MaxValue;
        return Vector2.Distance(new Vector2(worldPoint.x, worldPoint.y),
            new Vector2(switch2D.position.x, switch2D.position.y));
    }
}

/// <summary>
/// 全局齿轮驱动器：
/// 有些流程会把机关物体/组件关掉，导致它自己的 Update 不跑（齿轮就不动）。
/// 这里用一个常驻对象每帧把所有 GearPairMechanism.Tick() 推一遍，保证一定转。
/// </summary>
public class GearTicker : MonoBehaviour
{
    private static GearTicker instance;
    private System.Collections.Generic.List<GearPairMechanism> cache = new System.Collections.Generic.List<GearPairMechanism>();
    private System.Collections.Generic.List<WallFallToPose> fallers = new System.Collections.Generic.List<WallFallToPose>();
    private float scanTimer;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Boot()
    {
        if (instance != null) return;

        GameObject go = new GameObject("[GearTicker]");
        Object.DontDestroyOnLoad(go);
        instance = go.AddComponent<GearTicker>();
    }

    private void Update()
    {
        scanTimer += Time.unscaledDeltaTime;

        if (scanTimer > 1f || cache.Count == 0)
        {
            scanTimer = 0f;
            cache.Clear();
            cache.AddRange(Object.FindObjectsByType<GearPairMechanism>(FindObjectsInactive.Include, FindObjectsSortMode.None));

            fallers.Clear();
            fallers.AddRange(Object.FindObjectsByType<WallFallToPose>(FindObjectsInactive.Include, FindObjectsSortMode.None));
        }

        for (int i = 0; i < cache.Count; i++)
        {
            if (cache[i] != null) cache[i].Tick();
        }

        for (int i = 0; i < fallers.Count; i++)
        {
            if (fallers[i] != null) fallers[i].Tick();
        }
    }
}