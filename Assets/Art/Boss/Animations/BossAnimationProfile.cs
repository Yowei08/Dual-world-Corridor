using System;
using UnityEngine;

/// <summary>
/// Boss 动画配置（放在 Assets/Art/Boss/Animations）
/// 每种状态是一条"多阶段时间轴"：蓄力 → 爆发 → 保持。
///
/// 重要约束：**躯干锁定**。中间的大块机体（Chest / Armor）在运行时完全不动，
/// 保持场景里默认的姿态与位置；所有表现都只发生在【手臂】和【背后圈】上：
///   倒下  → 背后圈下坠并翻倒 + 手臂垂落
///   压迫感 → 圈转速/圈胀大/圈脉动 + 手臂角度层次 + 轻微手臂震颤
/// </summary>
[CreateAssetMenu(fileName = "BossAnimationProfile", menuName = "Yowei/Boss Animation Profile")]
public class BossAnimationProfile : ScriptableObject
{
    [Serializable]
    public class Params
    {
        [Header("背后圈")]
        [Tooltip("圆环自转速度（度/秒）")]
        public float ringSpin = 25f;

        [Tooltip("圆环缩放（脉动：>1 变大，压迫感更强）")]
        public float ringScale = 1f;

        [Tooltip("圆环下落量（米，负数=往下掉；死亡/虚弱时圈垮下来）")]
        public float ringDrop = 0f;

        [Tooltip("圆环翻转角度（度，绕 X 轴；倒下时圈跟着歪）")]
        public float ringTiltX = 0f;

        [Tooltip("圆环是否移动到手前方（攻击2 用）")]
        public bool ringToHand = false;

        [Tooltip("圆环移动到目标点的距离")]
        public float ringForwardDistance = 13f;

        [Header("手臂")]
        [Tooltip("左手臂：0=垂下，+90=水平朝前，+150=举过头顶偏前")]
        public float armLPitch = 0f;

        [Tooltip("右手臂：0=垂下，+90=水平朝前，+150=举过头顶偏前")]
        public float armRPitch = 0f;

        [Tooltip("手臂张开的额外角度（正值向外）")]
        public float armSpread = 0f;

        [Tooltip("手臂高频震颤幅度（度）")]
        public float tremor = 0f;

        [Header("过渡")]
        [Tooltip("过渡速度，越大切换越快（爆发阶段给大值会有顿感）")]
        public float blend = 6f;
    }

    [Serializable]
    public class Phase
    {
        [Tooltip("阶段名")]
        public string name = "阶段";

        [Tooltip("这一阶段持续多久")]
        public float duration = 0.4f;

        [Tooltip("这一阶段的姿态")]
        public Params pose = new Params();
    }

    [Header("Idle：背后圈转动 + 呼吸压迫（循环）")]
    public Phase[] idleTimeline;

    [Header("巡逻：巡游摇摆（循环）")]
    public Phase[] patrolTimeline;

    [Header("攻击1：蓄力后拉 → 猛伸 → 保持")]
    public Phase[] attack1Timeline;

    [Header("攻击2：抬手蓄力 → 后仰蓄势 → 斜前推 + 圈到位 → 锁定")]
    public Phase[] attack2Timeline;

    [Header("攻击3：收臂 → 单手刺出 → 锁定")]
    public Phase[] attack3Timeline;

    [Header("虚弱：抽搐 → 圈垮下 → 喘息")]
    public Phase[] weakTimeline;

    [Header("死亡：僵直 → 踉跄 → 圈砸落 → 彻底垮塌")]
    public Phase[] dieTimeline;

    // ============================================================ 取用

    public Phase[] GetTimeline(int anim)
    {
        switch (anim)
        {
            case 1: return idleTimeline;
            case 2: return patrolTimeline;
            case 3: return attack1Timeline;
            case 4: return attack2Timeline;
            case 5: return attack3Timeline;
            case 6: return weakTimeline;
            case 7: return dieTimeline;
            default: return null;
        }
    }

    /// <summary>只有 Idle 和巡逻循环</summary>
    public static bool IsLoop(int anim)
    {
        return anim == 1 || anim == 2;
    }

    private static BossAnimationProfile instance;
    private static bool loaded;

    public static BossAnimationProfile Get()
    {
        if (!loaded)
        {
            loaded = true;
            instance = Resources.Load<BossAnimationProfile>("BossAnimationProfile");
        }

        return instance;
    }

    /// <summary>内置默认时间轴（资源缺失或资源里时间轴为空时使用）</summary>
    public static BossAnimationProfile Default()
    {
        BossAnimationProfile p = CreateInstance<BossAnimationProfile>();
        p.name = "BossAnimationProfile(Default)";
        p.idleTimeline = BuildIdle();
        p.patrolTimeline = BuildPatrol();
        p.attack1Timeline = BuildAttack1();
        p.attack2Timeline = BuildAttack2();
        p.attack3Timeline = BuildAttack3();
        p.weakTimeline = BuildWeak();
        p.dieTimeline = BuildDie();
        return p;
    }

    // ============================================================ 时间轴定义

    private static Params Pose(
        float ringSpin, float ringScale, float ringDrop, float ringTiltX,
        float armL, float armR, float tremor, float blend,
        bool ringToHand = false)
    {
        Params p = new Params();
        p.ringSpin = ringSpin;
        p.ringScale = ringScale;
        p.ringDrop = ringDrop;
        p.ringTiltX = ringTiltX;
        p.armLPitch = armL;
        p.armRPitch = armR;
        p.tremor = tremor;
        p.blend = blend;
        p.ringToHand = ringToHand;
        return p;
    }

    private static Phase Ph(string name, float duration, Params pose)
    {
        Phase phase = new Phase();
        phase.name = name;
        phase.duration = duration;
        phase.pose = pose;
        return phase;
    }

    private static Phase[] BuildIdle()
    {
        return new[]
        {
            // 圈慢下来、微缩，手臂微垂——蓄势
            Ph("沉", 1.5f, Pose(20f, 0.98f, 0f, 0f, 4f, 4f, 0.015f, 1.6f)),
            // 圈加速、胀大、手臂收回——抬升压迫
            Ph("起", 1.7f, Pose(34f, 1.08f, 0f, 0f, 2f, 2f, 0.03f, 1.6f)),
        };
    }

    private static Phase[] BuildPatrol()
    {
        return new[]
        {
            Ph("巡游前压", 1.3f, Pose(46f, 1.02f, 0f, -3f, 6f, 6f, 0.03f, 2.2f)),
            Ph("巡游回摆", 1.1f, Pose(34f, 0.97f, 0f, 3f, 3f, 3f, 0.02f, 2.2f)),
        };
    }

    private static Phase[] BuildAttack1()
    {
        return new[]
        {
            // ① 蓄力后拉：手臂收、圈开始加速
            Ph("蓄力后拉", 0.4f, Pose(280f, 1.04f, 0f, 0f, 42f, 42f, 0.04f, 7f)),
            // ② 猛地前伸：极快过渡 + 圈爆转（顿感）
            Ph("猛伸", 0.16f, Pose(980f, 1.2f, 0f, 0f, 93f, 93f, 0.08f, 26f)),
            // ③ 压迫保持
            Ph("压迫保持", 1.3f, Pose(760f, 1.12f, 0f, 0f, 90f, 90f, 0.05f, 9f)),
        };
    }

    private static Phase[] BuildAttack2()
    {
        return new[]
        {
            Ph("抬手蓄力", 0.6f, Pose(300f, 1.0f, 0f, 0f, 150f, 150f, 0.03f, 5f)),
            Ph("后仰蓄势", 0.45f, Pose(430f, 1.14f, 0f, -4f, 166f, 166f, 0.05f, 6f)),
            // 圈飞到手指着的位置
            Ph("斜前推+圈到位", 0.34f, Pose(980f, 1.26f, 0f, 0f, 118f, 118f, 0.09f, 18f, true)),
            Ph("锁定保持", 1.45f, Pose(820f, 1.16f, 0f, 0f, 126f, 126f, 0.06f, 8f, true)),
        };
    }

    private static Phase[] BuildAttack3()
    {
        return new[]
        {
            Ph("收臂蓄势", 0.42f, Pose(320f, 1.02f, 0f, 0f, 12f, 26f, 0.04f, 7f)),
            Ph("单手刺出", 0.15f, Pose(1020f, 1.22f, 0f, 0f, 16f, 96f, 0.09f, 24f)),
            Ph("锁定保持", 1.2f, Pose(790f, 1.13f, 0f, 0f, 22f, 90f, 0.05f, 9f)),
        };
    }

    // 虚弱：躯干不动，靠"圈垮下去 + 手臂垂落"表现
    private static Phase[] BuildWeak()
    {
        return new[]
        {
            Ph("被打断抽搐", 0.35f, Pose(150f, 1.0f, -0.5f, 6f, 20f, 20f, 0.16f, 12f)),
            Ph("圈垮下来", 0.5f, Pose(30f, 0.94f, -2.2f, 26f, 34f, 34f, 0.08f, 6f)),
            Ph("微弱喘息", 2.6f, Pose(10f, 0.96f, -2.6f, 32f, 40f, 40f, 0.035f, 2.5f)),
        };
    }

    // 死亡：躯干不动，圈砸落翻倒 + 双臂彻底垂落
    private static Phase[] BuildDie()
    {
        return new[]
        {
            Ph("痛苦僵直", 0.45f, Pose(130f, 1.05f, -0.4f, 6f, 30f, 30f, 0.22f, 9f)),
            Ph("踉跄", 0.4f, Pose(60f, 0.98f, -1.6f, 22f, 52f, 52f, 0.18f, 5f)),
            Ph("圈砸落", 0.6f, Pose(16f, 0.92f, -3.4f, 58f, 44f, 44f, 0.1f, 5f)),
            Ph("彻底垮塌", 0.9f, Pose(0f, 0.9f, -4.6f, 84f, 62f, 62f, 0f, 3.5f)),
        };
    }
}