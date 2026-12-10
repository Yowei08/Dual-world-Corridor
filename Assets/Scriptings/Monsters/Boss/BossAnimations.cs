using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Boss 动画总控（多阶段时间轴 + 程序化细节）
///
/// ★ 躯干锁定：中间的大块机体（Chest / Armor）运行时不旋转、不位移，
///   完全保持场景里默认的姿态。所有动画只作用在两个地方：
///     BossRingPivot    —— 背后圈（16 段 + 星盘）：自转、缩放脉动、下坠、翻倒、攻击2 飞到手前
///     BossArmPivot_L/R —— 左右手臂：绕肩部枢轴旋转（垂下 / 朝前 / 举过头顶）
///
/// 每种状态是一条多阶段时间轴（蓄力 → 爆发 → 保持），段间插值过渡，
/// 叠加圈脉动与手臂高频震颤，让动作有层次、有压迫感，且不会动到躯干。
/// </summary>
[DisallowMultipleComponent]
public class BossAnimations : MonoBehaviour
{
    public enum BossAnim
    {
        None = 0,
        Idle = 1,
        Patrol = 2,
        Attack1 = 3,
        Attack2 = 4,
        Attack3 = 5,
        Weak = 6,
        Die = 7,
    }

    private static readonly Dictionary<Transform, BossAnimations> cache = new Dictionary<Transform, BossAnimations>();

    public static BossAnimations For(Transform bossRoot)
    {
        if (bossRoot == null)
        {
            return null;
        }

        if (cache.TryGetValue(bossRoot, out BossAnimations anim) && anim != null)
        {
            return anim;
        }

        anim = bossRoot.GetComponent<BossAnimations>();

        if (anim == null)
        {
            anim = bossRoot.gameObject.AddComponent<BossAnimations>();
        }

        cache[bossRoot] = anim;
        return anim;
    }

    /// <summary>状态脚本一行调用</summary>
    public static void Play(Transform bossRoot, BossAnim anim)
    {
        BossAnimations instance = For(bossRoot);

        if (instance != null)
        {
            instance.Play(anim);
        }
    }

    // ---- 骨架 ----
    private bool built;
    private Transform bodyPivot;   // 只作为分组节点，运行时不再改动它（躯干锁定）
    private Transform ringPivot;
    private Transform armPivotL;
    private Transform armPivotR;

    private BossAnimationProfile profile;
    private BossAnim current = BossAnim.None;

    // ---- 时间轴 ----
    private BossAnimationProfile.Phase[] timeline;
    private bool timelineLoop;
    private int phaseIndex;
    private float phaseTimer;
    private float animTimer;

    // ---- 当前值 / 目标值 ----
    private float ringSpin, ringScale = 1f, ringDrop, ringTiltX, armLPitch, armRPitch, armSpread, tremor;
    private float ringForwardDistance = 13f;
    private float ringAngle;

    private float targetRingSpin, targetRingScale = 1f, targetRingDrop, targetRingTiltX;
    private float targetArmLPitch, targetArmRPitch, targetArmSpread, targetTremor;
    private float targetRingForwardDistance = 13f;
    private float targetBlend = 6f;

    private bool ringToHand;
    private Vector3 ringHome;

    private Vector3 armLHome;
    private Vector3 armRHome;
    private float armLength = 9f;

    // 躯干初始姿态（用于校验"锁定"）
    private Vector3 bodyHomePos;
    private Quaternion bodyHomeRot;

    public BossAnim Current => current;
    public int PhaseIndex => phaseIndex;
    public int PhaseCount => timeline != null ? timeline.Length : 0;

    public string PhaseName =>
        timeline != null && timeline.Length > 0 && phaseIndex < timeline.Length && timeline[phaseIndex] != null
            ? timeline[phaseIndex].name
            : "-";

    // ============================================================ 对外 API

    public void PlayIdle() => Play(BossAnim.Idle);
    public void PlayPatrol() => Play(BossAnim.Patrol);
    public void PlayAttack1() => Play(BossAnim.Attack1);
    public void PlayAttack2() => Play(BossAnim.Attack2);
    public void PlayAttack3() => Play(BossAnim.Attack3);
    public void PlayWeak() => Play(BossAnim.Weak);
    public void PlayDie() => Play(BossAnim.Die);

    public void Play(BossAnim anim)
    {
        EnsureBuilt();
        EnsureProfile();

        if (anim == current)
        {
            return;
        }

        current = anim;
        animTimer = 0f;
        phaseIndex = 0;
        phaseTimer = 0f;

        timeline = profile.GetTimeline((int)anim);
        timelineLoop = BossAnimationProfile.IsLoop((int)anim);

        if (timeline == null || timeline.Length == 0)
        {
            ringToHand = false;
            return;
        }

        ApplyPhase(timeline[0]);
    }

    private void EnsureProfile()
    {
        if (profile != null)
        {
            return;
        }

        profile = BossAnimationProfile.Get();

        if (profile == null || profile.idleTimeline == null || profile.idleTimeline.Length == 0)
        {
            profile = BossAnimationProfile.Default();
        }
    }

    private void ApplyPhase(BossAnimationProfile.Phase phase)
    {
        if (phase == null || phase.pose == null)
        {
            return;
        }

        BossAnimationProfile.Params p = phase.pose;

        targetRingSpin = p.ringSpin;
        targetRingScale = Mathf.Max(0.1f, p.ringScale);
        targetRingDrop = p.ringDrop;
        targetRingTiltX = p.ringTiltX;
        targetArmLPitch = p.armLPitch;
        targetArmRPitch = p.armRPitch;
        targetArmSpread = p.armSpread;
        targetTremor = p.tremor;
        targetBlend = Mathf.Max(0.5f, p.blend);
        targetRingForwardDistance = p.ringForwardDistance > 0.1f ? p.ringForwardDistance : 13f;
        ringToHand = p.ringToHand;
    }

    // ============================================================ 搭骨架

    private void EnsureBuilt()
    {
        if (built)
        {
            return;
        }

        built = true;

        bodyPivot = new GameObject("BossBodyPivot").transform;
        bodyPivot.SetParent(transform, false);
        bodyPivot.localPosition = Vector3.zero;
        bodyPivot.localRotation = Quaternion.identity;
        bodyPivot.localScale = Vector3.one;

        bodyHomePos = bodyPivot.localPosition;
        bodyHomeRot = bodyPivot.localRotation;

        List<Transform> children = new List<Transform>();

        for (int i = 0; i < transform.childCount; i++)
        {
            Transform child = transform.GetChild(i);

            if (child != bodyPivot)
            {
                children.Add(child);
            }
        }

        for (int i = 0; i < children.Count; i++)
        {
            children[i].SetParent(bodyPivot, true);
        }

        BuildRing();
        BuildArms();
    }

    private void BuildRing()
    {
        List<Transform> halos = new List<Transform>();
        CollectByName(bodyPivot, "Halo", halos);

        if (halos.Count == 0)
        {
            return;
        }

        Vector3 center = Vector3.zero;

        for (int i = 0; i < halos.Count; i++)
        {
            center += bodyPivot.InverseTransformPoint(halos[i].position);
        }

        center /= halos.Count;

        ringPivot = new GameObject("BossRingPivot").transform;
        ringPivot.SetParent(bodyPivot, false);
        ringPivot.localPosition = center;
        ringPivot.localRotation = Quaternion.identity;
        ringHome = center;

        for (int i = 0; i < halos.Count; i++)
        {
            halos[i].SetParent(ringPivot, true);
        }
    }

    private void BuildArms()
    {
        List<Transform> arms = new List<Transform>();
        // 注意：Armor（躯干）名字里也含 "arm"，必须排除，否则躯干会被当成手臂跟着转
        CollectArmParts(bodyPivot, arms);

        List<Transform> left = new List<Transform>();
        List<Transform> right = new List<Transform>();

        for (int i = 0; i < arms.Count; i++)
        {
            Vector3 localPos = bodyPivot.InverseTransformPoint(arms[i].position);

            if (localPos.x < 0f)
            {
                left.Add(arms[i]);
            }
            else
            {
                right.Add(arms[i]);
            }
        }

        armPivotL = MakeArmPivot("BossArmPivot_L", left, out armLHome);
        armPivotR = MakeArmPivot("BossArmPivot_R", right, out armRHome);
    }

    /// <summary>
    /// 收集"手臂"部件：名字里带 arm，但排除 armor（躯干）、以及 ring/halo 之类。
    /// </summary>
    private static void CollectArmParts(Transform root, List<Transform> result)
    {
        for (int i = 0; i < root.childCount; i++)
        {
            Transform child = root.GetChild(i);
            string lower = child.name.ToLower();

            bool isArm = lower.Contains("arm") && !lower.Contains("armor");
            bool isNoise = lower.Contains("halo") || lower.Contains("ring") || lower.Contains("pivot");

            if (isArm && !isNoise)
            {
                result.Add(child);
                continue;   // 手臂内部不再往下拆
            }

            CollectArmParts(child, result);
        }
    }

    private Transform MakeArmPivot(string pivotName, List<Transform> parts, out Vector3 home)
    {
        home = Vector3.zero;

        if (parts.Count == 0)
        {
            return null;
        }

        Vector3 sum = Vector3.zero;
        Bounds bounds = new Bounds(parts[0].position, Vector3.zero);
        float maxY = float.MinValue;

        for (int i = 0; i < parts.Count; i++)
        {
            Vector3 local = bodyPivot.InverseTransformPoint(parts[i].position);
            sum += local;
            maxY = Mathf.Max(maxY, local.y);

            Renderer r = parts[i].GetComponent<Renderer>();

            if (r != null)
            {
                bounds.Encapsulate(r.bounds);
            }
        }

        Vector3 center = sum / parts.Count;
        Vector3 pivotLocal = new Vector3(center.x, maxY, center.z);

        Transform pivot = new GameObject(pivotName).transform;
        pivot.SetParent(bodyPivot, false);
        pivot.localPosition = pivotLocal;
        pivot.localRotation = Quaternion.identity;

        for (int i = 0; i < parts.Count; i++)
        {
            parts[i].SetParent(pivot, true);
        }

        home = pivotLocal;
        armLength = Mathf.Max(armLength, bounds.size.y * 0.5f);

        return pivot;
    }

    private static void CollectByName(Transform root, string keyword, List<Transform> result)
    {
        for (int i = 0; i < root.childCount; i++)
        {
            Transform child = root.GetChild(i);

            if (child.name.ToLower().Contains(keyword.ToLower()))
            {
                result.Add(child);
            }

            CollectByName(child, keyword, result);
        }
    }

    // ============================================================ 每帧驱动

    private void Update()
    {
        if (!built)
        {
            return;
        }

        float dt = Time.deltaTime;

        if (dt <= 0f)
        {
            return;
        }

        animTimer += dt;
        AdvanceTimeline(dt);

        // ---- 插值到目标姿态 ----
        float speed = targetBlend;
        ringSpin = Mathf.Lerp(ringSpin, targetRingSpin, dt * speed);
        ringScale = Mathf.Lerp(ringScale, targetRingScale, dt * speed);
        ringDrop = Mathf.Lerp(ringDrop, targetRingDrop, dt * speed);
        ringTiltX = Mathf.Lerp(ringTiltX, targetRingTiltX, dt * speed);
        armLPitch = Mathf.Lerp(armLPitch, targetArmLPitch, dt * speed);
        armRPitch = Mathf.Lerp(armRPitch, targetArmRPitch, dt * speed);
        armSpread = Mathf.Lerp(armSpread, targetArmSpread, dt * speed);
        tremor = Mathf.Lerp(tremor, targetTremor, dt * speed);
        ringForwardDistance = Mathf.Lerp(ringForwardDistance, targetRingForwardDistance, dt * speed);

        // ---- 背后圈：自转 + 翻转 + 下坠 + 呼吸脉动 ----
        if (ringPivot != null)
        {
            ringAngle += ringSpin * dt;

            // 脉动：转得越快抖得越明显
            float pulse = ringScale * (1f + 0.025f * Mathf.Sin(animTimer * 9f) * Mathf.Clamp01(ringSpin / 200f));
            ringPivot.localScale = new Vector3(pulse, pulse, pulse);

            // 圈的位置：默认在家里；攻击2 飞到手前方；再叠加下落
            Vector3 targetPos = ringHome;

            if (ringToHand && armPivotR != null)
            {
                targetPos = armRHome + Vector3.back * (armLength + ringForwardDistance);
            }

            targetPos.y += ringDrop;
            ringPivot.localPosition = Vector3.Lerp(ringPivot.localPosition, targetPos, dt * Mathf.Max(2f, speed * 0.6f));

            // 圈的姿态：绕机体正面轴自转 + 倒下时整体翻倒
            ringPivot.localRotation = Quaternion.Euler(ringTiltX, 0f, ringAngle);
        }

        // ---- 手臂（带高频震颤）----
        float shake = tremor * 18f * Mathf.Sin(animTimer * 47f);
        ApplyArm(armPivotL, -1f, armLPitch + shake);
        ApplyArm(armPivotR, 1f, armRPitch + shake * 0.8f);

        // ---- 躯干：锁定，强制保持初始姿态 ----
        if (bodyPivot != null)
        {
            bodyPivot.localPosition = bodyHomePos;
            bodyPivot.localRotation = bodyHomeRot;
            bodyPivot.localScale = Vector3.one;
        }
    }

    private void AdvanceTimeline(float dt)
    {
        if (timeline == null || timeline.Length == 0)
        {
            return;
        }

        phaseTimer += dt;

        BossAnimationProfile.Phase phase = timeline[Mathf.Clamp(phaseIndex, 0, timeline.Length - 1)];
        float duration = phase != null ? Mathf.Max(0.05f, phase.duration) : 0.4f;

        if (phaseTimer < duration)
        {
            return;
        }

        phaseTimer -= duration;
        phaseIndex += 1;

        if (phaseIndex >= timeline.Length)
        {
            if (timelineLoop)
            {
                phaseIndex = 0;
            }
            else
            {
                phaseIndex = timeline.Length - 1;   // 不循环：停在最后一段
                phaseTimer = 0f;
                return;
            }
        }

        ApplyPhase(timeline[phaseIndex]);
    }

    private void ApplyArm(Transform pivot, float side, float pitch)
    {
        if (pivot == null)
        {
            return;
        }

        // 手臂自然垂下是 -Y；pitch 0=垂下，+90=朝前(本地 -Z)，+150=举过头顶偏前
        Vector3 dir = Quaternion.AngleAxis(pitch, Vector3.right) * Vector3.down;
        pivot.localRotation = Quaternion.FromToRotation(Vector3.down, dir);
    }
}