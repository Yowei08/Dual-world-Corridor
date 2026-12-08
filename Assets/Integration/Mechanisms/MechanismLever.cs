// MechanismLever.cs
// 拉杆：玩家靠近按 E 扳动，触发 UnityEvent。用于白模的 Central_Lever / Bell_Lever。
//
// ★ 单向齿轮开关（oneWay = true，默认）★
//   齿轮开关的策划口径是「只能开、不能关」，所以这里的三个约束必须同时成立：
//     ① 只能开不能关   —— 第一次扳下后 IsPulled 永久为 true，代码里没有任何写回 false 的路径
//     ② 开启后关掉交互 —— CanInteract 变 false，之后的 E 输入连判定都不再走（不是"判了再忽略"）
//     ③ 动画不回退     —— 把手在扳下的那一帧就定在终点姿态，Update 里不再每帧重写，
//                        也不存在"松手回 0"的分支；任何外部脚本推开它都由
//                        LevelGearLever 的定格逻辑负责拉回，绝不会回到初始角
//
//   为什么要这么写：上一版是"按 E 来回切换"，第二次按 E 会把 pivot.localRotation 写回 0°。
//   齿轮已经在转、门已经开，把手却弹回去，玩家会以为开关被关掉了 —— 这是纯逻辑错误。

using UnityEngine;
using UnityEngine.Events;

public class MechanismLever : CanBeUseBehaviour
{
    [Header("引用")]
    public Transform pivot;
    public Transform player;
    [Tooltip("2D 玩家（可选）")]
    public Transform player2D;

    [Header("规则")]
    public float interactRadius = 4f;

    [Tooltip("允许交互的最大垂直高差（米）。必须在同一层平台上：站在上下层平台扳不到（E 提示也不出）")]
    public float verticalTolerance = 1.5f;

    public float pullAngle = 35f;

    [Tooltip("把手扳动的角速度（与 LevelGearLever.handleSpeed 同一口径）。" +
             "按指数收敛，数值越大越快；<=0 表示瞬间到位（老行为）")]
    public float pullSpeed = 8f;

    [Header("单向锁存")]
    [Tooltip("勾上 = 齿轮开关语义：只能开不能关，开启后交互关闭，把手姿态不可回退")]
    public bool oneWay = true;

    [Header("事件")]
    public UnityEvent onPulled;
    public UnityEvent onReleased;

    [Header("调试")]
    public bool logState = true;

    public bool IsPulled { get; private set; }

    /// <summary>
    /// 现在还能不能按 E 扳它。单向拉杆一旦扳下就恒为 false（HUD/提示可以读它决定是否显示提示）。
    /// </summary>
    public bool CanInteract { get; private set; }

    private Quaternion pivotHome;
    private bool pivotHomeCaptured;

    // 扳动动画：目标是把手该到的姿态，逐帧收敛过去
    private Quaternion pivotTarget;
    private bool pivotAnimating;

    private void Awake()
    {
        if (onPulled == null) onPulled = new UnityEvent();
        if (onReleased == null) onReleased = new UnityEvent();
        CanInteract = true;
        CaptureHome();
    }

    private void CaptureHome()
    {
        if (pivotHomeCaptured || pivot == null) return;
        pivotHome = pivot.localRotation;
        pivotHomeCaptured = true;
    }

    private void Update()
    {
        // ★ 动画必须先跑 ★
        //   下面每一个 return 都是"这个开关不再响应输入"的分支（已扳下 / 世界不符 / 够不着），
        //   如果把手动画写在它们后面，扳下的瞬间手臂就停在第 0° 再也不动了。
        AnimatePivot();

        if (DimensionState.Busy) return;

        // ② 开启后关掉交互：直接短路，连距离判定都不做
        if (oneWay && !CanInteract) return;

        // ★ 世界一致性 ★
        //   提示 HUD 只显示"当前世界"的交互（UseWorld 过滤），所以 2D 世界里这个 3D 拉杆是
        //   没有 E 提示的；但下面这段投影判定会照样通过，于是"没提示也能扳"。
        //   这里补上同一口径的世界判断，让输入和提示严格一致。
        if (!WorldAllowsInput) return;

        Transform who = (DimensionState.Is2D && player2D != null) ? player2D : player;
        if (who == null) return;

        // 2D 世界里玩家的 z 固定在 200 附近，而拉杆在 z≈0：判定前先把拉杆投到玩家所在的平面
        Vector3 leverPos = transform.position;
        if (DimensionState.Is2D) leverPos.z = who.position.z;

        // 垂直高差限制：必须在同一层平台上
        if (Mathf.Abs(who.position.y - UseAnchor.y) > verticalTolerance) return;

        if ((who.position - leverPos).sqrMagnitude > interactRadius * interactRadius) return;
        if (!MechanismInput.InteractDown) return;

        if (oneWay) PullOnce();
        else Toggle();
    }

    /// <summary>
    /// 单向扳下。幂等：已经扳下之后再调用不会重复触发事件、不会改变姿态。
    /// （Play 模式自检直接调它，不需要真的按键盘。）
    /// </summary>
    public void PullOnce()
    {
        if (oneWay)
        {
            if (!CanInteract || IsPulled) return;

            IsPulled = true;
            CanInteract = false;      // ② 之后按 E 彻底没反应
            BeginPullPose();          // ③ 定下扳下姿态（平滑收敛，到位后定格）
            if (onPulled != null) onPulled.Invoke();
            if (logState) Debug.Log("[Lever] " + name + " 扳下 → 单向锁定（不可关闭，交互已关闭）");
            return;
        }

        // 兼容旧的双向拉杆
        if (!IsPulled) Pull();
    }

    /// <summary>
    /// 双向拉杆：拉下（oneWay = false 时可用）
    /// </summary>
    public void Pull()
    {
        if (IsPulled) return;
        IsPulled = true;
        BeginPullPose();
        if (onPulled != null) onPulled.Invoke();
    }

    /// <summary>双向拉杆：松开（oneWay = true 时不允许回退，这里无效）</summary>
    public void Release()
    {
        if (oneWay) return;           // ① 单向开关没有"关"这条路
        if (!IsPulled) return;
        IsPulled = false;
        BeginPullPose(true);
        if (onReleased != null) onReleased.Invoke();
    }

    private void Toggle()
    {
        if (IsPulled) Release();
        else Pull();
    }

    /// <summary>
    /// ③ 把把手钉在扳下姿态：相对初始角再转 pullAngle，之后没有任何回写。
    ///
    /// ★ 为什么改成"先定目标再收敛"★
    ///   同物体上还挂着 LevelGearLever，它用 Slerp 把同一个 pivot 平滑扳过去（handleSpeed）。
    ///   这里如果直接一次性写死 localRotation，等于把那个平滑动画当场掐掉 —— 实测就是
    ///   "按 E 的瞬间整根杆一下就抽到终点"，看起来像被整体掀了一下，没有动画。
    ///   所以这里只记目标，由 AnimatePivot 逐帧收敛；pullSpeed <= 0 时保留老的瞬间到位行为。
    /// </summary>
    private void BeginPullPose(bool backToHome = false)
    {
        if (pivot == null) return;

        CaptureHome();

        pivotTarget = backToHome ? pivotHome : pivotHome * Quaternion.Euler(0f, 0f, pullAngle);

        if (pullSpeed <= 0f)
        {
            pivot.localRotation = pivotTarget;
            pivotAnimating = false;
            return;
        }

        pivotAnimating = true;
    }

    /// <summary>把手朝目标姿态收敛；到位置就定格（之后一帧都不再写 localRotation）。</summary>
    private void AnimatePivot()
    {
        if (!pivotAnimating || pivot == null) return;

        pivot.localRotation = Quaternion.Slerp(pivot.localRotation, pivotTarget,
            1f - Mathf.Exp(-pullSpeed * Time.deltaTime));

        if (Quaternion.Angle(pivot.localRotation, pivotTarget) < 0.5f)
        {
            pivot.localRotation = pivotTarget;
            pivotAnimating = false;      // ← 从这一帧起，把手角度不可能再变
        }
    }

    // ---------------- 交互提示（CanBeUse）----------------
    // 单向开关扳下后 CanUse = false：E 提示会跟着交互一起消失，不用另外写一套判断。

    public override bool CanUse { get { return !oneWay || CanInteract; } }

    public override float UseRange { get { return interactRadius; } }

    /// <summary>垂直高差超过阈值就当作"够不着"：E 提示不显示，交互判定也过不了。</summary>
    public override float DistanceTo(Vector3 worldPoint)
    {
        if (Mathf.Abs(worldPoint.y - UseAnchor.y) > verticalTolerance)
        {
            return float.MaxValue;
        }

        return base.DistanceTo(worldPoint);
    }

    public override Vector3 UseAnchor
    {
        get
        {
            if (pivot != null) return pivot.position + Vector3.up * 0.35f;
            return transform.position + Vector3.up * 1.2f;
        }
    }
}
