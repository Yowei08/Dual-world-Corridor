// LevelGearLever.cs —— 本关独立的拉杆控制齿轮（不走 GearPairMechanism / MechanismLever 的门逻辑）
// 用法：挂在拉杆物体上，填两个 2D 齿轮 + 把手枢轴。
//
// ★ 单向齿轮开关（与 Requirement 一致）★
//   ① 只能开不能关：Activated 一旦为 true 就没有任何写回 false 的路径
//   ② 开启后关掉交互：CanInteract 变 false，Update 里的 E 判定被短路
//   ③ 动画不回退：把手在本帧吸附到扳下姿态后 handleLocked = true，此后一帧都不再计算插值，
//      所以不存在"回到初始角"的可能；齿轮则持续自转
//
// 对外只暴露 Activated / IsSpinning / CanInteract 三个只读量，供总门与指示灯判定。

using System.Collections.Generic;
using UnityEngine;

[DefaultExecutionOrder(300)]
public class LevelGearLever : CanBeUseBehaviour
{
    [Header("齿轮（2D 世界里的圆盘）")]
    public Transform gearA;
    public Transform gearB;
    public float gearSpeed = 90f;        // 度/秒
    public float gearSpeedB = -90f;      // 反向啮合

    [Header("把手")]
    public Transform handle;             // 扳动时旋转的枢轴
    public float pulledAngle = 35f;
    public float handleSpeed = 8f;

    [Header("交互")]
    public Transform player2D;
    public float interactRadius = 4.5f;

    [Tooltip("允许交互的最大垂直高差（米）。必须在同一层平台上：站在上下层平台扳不到（E 提示也不出）")]
    public float verticalTolerance = 1.5f;

    [Tooltip("必须站在拉杆这一层的平台上：玩家脚下地面与拉杆平台的高差上限（米）。防止在下层平台往上跳够到拉杆")]
    public float tierTolerance = 0.4f;

    public bool startOn = false;

    // 拉杆所在平台的高度（Awake 用 2D 射线自动量；量不到就退化成只用 verticalTolerance）
    private float leverFloorY;
    private bool leverFloorFound;

    [Header("调试")]
    public bool logState = true;

    public bool Activated { get; private set; }

    /// <summary>现在还能不能按 E 扳它。开启后恒为 false。</summary>
    public bool CanInteract { get; private set; }

    /// <summary>2D 齿轮是否真的在转（角度有变化）</summary>
    public bool IsSpinning { get; private set; }

    private Transform spinTargetA;       // 真正被旋转的那个渲染体
    private Transform spinTargetB;
    private float lastGearAngle;

    private Quaternion handleHome;
    private Quaternion handlePulledPose;
    private bool homed;
    private bool handleLocked;           // ③ 定格后不再动

    private void Awake()
    {
        CanInteract = true;

        if (gearA == null || gearB == null) AutoFindGears();
        if (player2D == null)
        {
            var p = GameObject.Find("Player2D");
            if (p != null) player2D = p.transform;
        }

        CacheHandle();
        spinTargetA = ResolveSpinTarget(gearA);
        spinTargetB = ResolveSpinTarget(gearB);
        DetectLeverFloor();

        if (startOn) Activate();
    }

    /// <summary>量一下拉杆脚下平台的高度（2D 世界用 Collider2D，3D 射线打不到）</summary>
    private void DetectLeverFloor()
    {
        leverFloorFound = false;

        Vector3 origin = handle != null ? handle.position : transform.position;

        leverFloorFound = GroundTier.TryFloor2D(new Vector2(origin.x, origin.y + 0.05f), 8f, transform, out leverFloorY);
    }

    /// <summary>
    /// 玩家是不是"踩在拉杆这一层的平台上"。
    /// 口径：脚底取碰撞体包围盒底面（不是从身上打射线，那个会被平台顶骗到），
    ///       再从脚底往上抬一点点往下打 0.4m 的短射线确认踩实。
    ///   · 从下层往上跳、跳到空中 → 脚下 0.4m 内没有地面 → false
    ///   · 站在别的层平台 → 高差超 tierTolerance → false
    /// </summary>
    private bool PlayerOnSameTier()
    {
        if (player2D == null) return false;
        if (!leverFloorFound) return true;      // 没量到平台高度就不额外限制

        return GroundTier.IsStandingOn(player2D, leverFloorY, tierTolerance);
    }

    private void CacheHandle()
    {
        if (handle == null) return;
        handleHome = handle.localRotation;
        // 扳下姿态：相对初始角再转 pulledAngle（初始角不是 0 也不会错）
        handlePulledPose = handleHome * Quaternion.Euler(0f, 0f, pulledAngle);
        homed = true;
    }

    private void AutoFindGears()
    {
        List<Transform> found = new List<Transform>();
        foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (t == null) continue;
            if (!t.name.Contains("Gear2D")) continue;
            found.Add(t);
        }
        foreach (var t in found)
        {
            if (gearA == null) { gearA = t; continue; }
            if (gearB == null) { gearB = t; continue; }
        }
    }

    /// <summary>
    /// 单向开启。幂等：已经开启时再调用什么都不做（不会重复打日志、不会改姿态）。
    /// Play 模式自检直接调它，不需要真的按键盘。
    /// </summary>
    public void Activate()
    {
        if (Activated) return;
        if (!CanInteract) return;

        Activated = true;
        CanInteract = false;             // ② 关闭交互

        // ③ 把手从初始角平滑扳到终点角，到位置就定格
        if (handle != null && !homed) CacheHandle();

        if (spinTargetA == null) spinTargetA = ResolveSpinTarget(gearA);
        if (spinTargetB == null) spinTargetB = ResolveSpinTarget(gearB);

        if (logState) Debug.Log("[GearLever] 齿轮开关开启 → 交互已关闭、把手定格、齿轮持续转动（不可回退）");
    }

    /// <summary>
    /// 纯自转：只转"带网格渲染器的那个物体"自己的本地 Z 轴。
    /// 这样旋转轴就是网格自身的轴心，不涉及父物体、也不涉及任何世界中心点。
    /// </summary>
    private static Transform ResolveSpinTarget(Transform gear)
    {
        if (gear == null) return null;

        Renderer rd = gear.GetComponent<Renderer>();
        if (rd != null) return gear;

        rd = gear.GetComponentInChildren<Renderer>();
        if (rd != null) return rd.transform;

        return gear;
    }

    private static void Spin(Transform target, float degPerSec)
    {
        if (target == null) return;
        target.Rotate(0f, 0f, degPerSec * Time.deltaTime, Space.Self);
    }

    private void Update()
    {
        // ② 交互：靠近按 E（开启之后这条分支永远走不到）
        if (CanInteract && player2D != null && handle != null)
        {
            // 水平距离（2D 世界 z 固定在 200 附近，拉杆在别的平面，判 XY 就够）
            float d = Vector3.Distance(
                new Vector3(player2D.position.x, player2D.position.y, 0f),
                new Vector3(handle.position.x, handle.position.y, 0f));

            // 垂直高差限制：必须在同一层平台上，站在上下层不能扳
            bool sameTier = Mathf.Abs(player2D.position.y - handle.position.y) <= verticalTolerance;

            // 还要求"踩在平台地面上"：在下层平台往上跳、跳到半空都不算
            bool onTier = PlayerOnSameTier();

            if (sameTier && onTier && d <= interactRadius && MechanismInput.InteractDown) Activate();
        }

        // 齿轮自转：两个引用指向同一个物体时只转一次，
        // 否则 +90 与 -90 会互相抵消 → 齿轮看起来完全不动
        if (Activated)
        {
            Spin(spinTargetA, gearSpeed);
            if (spinTargetB != null && spinTargetB != spinTargetA) Spin(spinTargetB, gearSpeedB);
        }

        // 是否真的在转（供指示灯/总门读取）：量的是被打转的那个物体
        if (spinTargetA != null)
        {
            float a = spinTargetA.localEulerAngles.z;
            IsSpinning = Mathf.Abs(Mathf.DeltaAngle(a, lastGearAngle)) > 0.01f;
            lastGearAngle = a;
        }

        // ③ 把手：只有"已开启且没定格"才朝扳下姿态收敛；到位立刻定格，之后一帧都不再写。
        //    ★ 这里必须带 Activated 判断 ★ 漏掉它，Update 会在开局就把把手往扳下姿态拉，
        //    开关看起来一直是扳下的（第一版就踩了这个坑，靠 Play 模式实测才看出来）。
        if (handle != null && homed && Activated && !handleLocked)
        {
            handle.localRotation = Quaternion.Slerp(handle.localRotation, handlePulledPose,
                1f - Mathf.Exp(-handleSpeed * Time.deltaTime));

            if (Quaternion.Angle(handle.localRotation, handlePulledPose) < 0.5f)
            {
                handle.localRotation = handlePulledPose;
                handleLocked = true;     // ← 从这一帧起，把手角度不可能再变
            }
        }
    }

    // ---------------- 交互提示（CanBeUse）----------------
    // 开启后 CanUse = false ⇒ E 提示消失，和"关闭交互"是同一个口径。

    public override bool CanUse { get { return CanInteract; } }

    public override float UseRange { get { return interactRadius; } }

    /// <summary>
    /// 垂直高差超过阈值就当作"够不着"：E 提示不显示、任何按距离做的判定也过不了。
    /// 这样"必须站在对应平台上"这一条对提示和交互是同一个口径。
    /// </summary>
    public override float DistanceTo(Vector3 worldPoint)
    {
        if (Mathf.Abs(worldPoint.y - UseAnchor.y) > verticalTolerance)
        {
            return float.MaxValue;
        }

        // 站在下层平台往上跳（或者干脆悬空）时不做判定：E 提示不出现、交互也过不了
        if (!PlayerOnSameTier())
        {
            return float.MaxValue;
        }

        return base.DistanceTo(worldPoint);
    }

    public override Vector3 UseAnchor
    {
        get
        {
            if (handle != null) return handle.position + Vector3.up * 0.35f;
            return transform.position + Vector3.up * 1.2f;
        }
    }
}
