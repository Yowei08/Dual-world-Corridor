using UnityEngine;

/// <summary>
/// Boss 战音频控制（独立脚本）—— 脚本：Scriptings/Sounds/BossBattle｜音频：Resources/BossSounds/Boss
///
/// 一整套 Boss 战音频，含：
///   全局战斗 BGM（60s 循环）、三种攻击音效、破盾、受击、死亡、加农炮
///
/// ── Boss 战期间关闭其他背景音乐 ──────────────────────────────
///  进入 BossWorld 时会调用 BackgroundMusic.EnterBossFight() 关掉场景 BGM，
///  战斗结束（BossWorld 关闭）再恢复；同时自己播 Boss 战 BGM。
///
/// ── 入场（BossReady 视频）─────��─────────────────────────────
///  入场音乐已移除：Boss 登场的音乐由入场视频**自带的音轨**提供，
///  视频播放期间用 SuspendForVideo() 压掉战斗 BGM，播完 ResumeAfterVideo() 再起，
///  这样视频音轨和 BGM 不会叠在一起。
///
/// ── 时间轴对齐 ────────────────────────────────────────────
///  攻击音效长度 = BossAttack 的前摇 + 持续时间（攻击1 3+3s、攻击2 4+2s、攻击3 三次）
/// </summary>
public static class BossBattleAudio
{
    // ---- 音频路径（相对 Resources/）----
    public const string Root = "BossSounds/Boss/";

    public const string BattleBgm = Root + "BGM_Boss_Battle_Loop";
    public const string Attack1 = Root + "Boss_Attack1_Laser";
    public const string Attack2 = Root + "Boss_Attack2_Matrix";
    public const string Attack3Cycle = Root + "Boss_Attack3_TrackFire";
    public const string ShieldBreak = Root + "Boss_ShieldBreak";
    public const string Hurt = Root + "Boss_Hurt";
    public const string Death = Root + "Boss_Death";
    public const string Cannon = Root + "Cannon_Fire";

    // 新增：二重旋律伴奏（与战斗 BGM 同长度 90s，同步起播）
    public const string BattleAccomp = Root + "BGM_Boss_Battle_Accomp";

    // 新增：机械背景底噪（8s 循环）
    public const string GearAmbience = Root + "AMB_Boss_GearTurn_Loop";
    public const string ClankAmbience = Root + "AMB_Boss_Clank_Loop";

    /// <summary>BGM 音量</summary>
    public static float BgmVolume { get; set; } = 0.75f;

    /// <summary>音效音量</summary>
    public static float SfxVolume { get; set; } = 0.95f;

    private static bool inBattle;

    /// <summary>入场视频播放中：期间不出战斗 BGM（让视频自带音轨独占）</summary>
    private static bool videoHold;

    /// <summary>当前是否处于 Boss 战（BGM 已接管）</summary>
    public static bool InBattle => inBattle;

    /// <summary>
    /// 兜底：只要 Boss 有任何战斗行为（攻击/受击/破盾/死亡），
    /// 就确保已经在 Boss 战状态（BGM 接管 + 场景 BGM 关闭）。防止状态检测漏判。
    /// </summary>
    private static void EnsureBattle()
    {
        if (!inBattle)
        {
            BeginBossFight(false);
        }
    }

    // ============================================================ 预热（消除首次播放延迟）

    private static bool warmed;

    /// <summary>
    /// 预热：把所有 Boss 音效提前加载进内存、并预建音源池。
    /// 不做这一步的话，第一次攻击会因为"现场解码 + 新建 AudioSource"而延迟几十毫秒。
    /// </summary>
    public static void Warmup()
    {
        if (warmed)
        {
            return;
        }

        warmed = true;

        // ① 提前把 clip 数据读进内存（DecompressOnLoad + preload 已是常驻，这里再兜一层）
        AudioClip[] clips =
        {
            Load(Attack1), Load(Attack2), Load(Attack3Cycle),
            Load(ShieldBreak), Load(Hurt), Load(Death), Load(Cannon),
        };

        for (int i = 0; i < clips.Length; i++)
        {
            if (clips[i] != null && clips[i].loadState != AudioDataLoadState.Loaded)
            {
                clips[i].LoadAudioData();
            }
        }

        // ② 预建音源（避免第一次播放时 AddComponent 卡一下）
        SoundKit.Warmup(12);
    }

    // ============================================================ 加载

    /// <summary>
    /// 进游戏就创建宿主：这样 BossWorld 激活 / 关闭能被自动检测，
    /// 入场音乐、战斗 BGM、关闭场景 BGM 全自动，不依赖任何其它脚本调用。
    /// </summary>
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        BossBattleAudioHost host = BossBattleAudioHost.Ensure();

        if (host == null)
        {
            Debug.LogWarning("[BossBattleAudio] 宿主创建失败，Boss 战音乐不会自动播放（不影响游戏）");
            return;
        }

        Warmup();   // 进场景就预热，Boss 战第一声不会延迟
    }

    private static AudioClip Load(string path)
    {
        AudioClip clip = Resources.Load<AudioClip>(path);

        if (clip == null)
        {
            Debug.LogWarning("[BossBattleAudio] 缺少音频: Resources/" + path);
        }

        return clip;
    }

    // ============================================================ 音乐

    /// <summary>
    /// 入场视频（BossReady）开始播放时调用：压掉 Boss 战 BGM，让视频自带音轨独占。
    /// </summary>
    public static void SuspendForVideo()
    {
        videoHold = true;
        StopBattleBgm(0.2f);
    }

    /// <summary>
    /// 入场视频播完后调用：如果已经在 Boss 战里，就把战斗 BGM 接上。
    /// </summary>
    public static void ResumeAfterVideo()
    {
        videoHold = false;

        if (inBattle)
        {
            PlayBattleBgm();
        }
    }

    /// <summary>播放 / 继续 Boss 战斗 BGM（60s 循环）</summary>
    public static void PlayBattleBgm()
    {
        BossBattleAudioHost.PlayLoop(Load(BattleBgm), BgmVolume);
        BossBattleAudioHost.PlayAccomp(Load(BattleAccomp), BgmVolume * 0.55f);
        BossBattleAudioHost.PlayAmbience(Load(GearAmbience), Load(ClankAmbience));
    }

    /// <summary>淡出 Boss 战斗 BGM</summary>
    public static void StopBattleBgm(float fade = 1.5f)
    {
        BossBattleAudioHost.StopLoop(fade);
        BossBattleAudioHost.StopAccomp(fade);
        BossBattleAudioHost.StopAmbience(fade);
    }

    /// <summary>Boss 战开始：关别的 BGM → 起战斗 BGM（入场音由入场视频自带音轨提供）</summary>
    public static void BeginBossFight(bool withEnterMusic = true)
    {
        // 彻底压掉场景 BGM（不只是淡出，直接静音锁住）
        BackgroundMusic.Suppress(true);
        BackgroundMusic.EnterBossFight(1.0f);

        inBattle = true;

        Warmup();   // 先把音效准备好，避免第一条攻击音迟到

        // withEnterMusic 参数保留只为不改调用点：入场音乐已经移除，登场音走视频音轨。
        // 视频播放期间先不起 BGM，等 BossStartVideo 播完调 ResumeAfterVideo() 再接上。
        if (videoHold)
        {
            return;
        }

        BossBattleAudioHost.Ensure();
        PlayBattleBgm();
    }

    /// <summary>Boss 战结束：停 Boss BGM，解压并恢复场景 BGM</summary>
    public static void EndBossFight()
    {
        inBattle = false;
        videoHold = false;
        StopBattleBgm(1.5f);
        BackgroundMusic.ExitBossFight(1.5f);
        BackgroundMusic.Suppress(false);
    }

    // ============================================================ 攻击 / 反馈

    // 攻击音带 3~4 秒前摇，必须留句柄：
    // boss 死亡 / 玩家死亡重置时要把这些长音掐掉，否则人已经死了激光还在响。
    private static AudioSource attack1Source;
    private static AudioSource attack2Source;
    private static AudioSource attack3Source;

    /// <summary>攻击1：激光（3s 蓄力 + 3s 喷射）</summary>
    public static AudioSource PlayAttack1()
    {
        EnsureBattle();
        StopSource(ref attack1Source);
        attack1Source = SoundKit.Play(Load(Attack1), SfxVolume);
        return attack1Source;
    }

    /// <summary>攻击2：矩阵（4s 蓄能 + 2s 爆发）</summary>
    public static AudioSource PlayAttack2()
    {
        EnsureBattle();
        StopSource(ref attack2Source);
        attack2Source = SoundKit.Play(Load(Attack2), SfxVolume);
        return attack2Source;
    }

    /// <summary>攻击3：一轮完整攻击（跟踪蓄力 3s → 蓄满 → 激光发射 → 尾音，共 5s）。
    /// 攻击3 共 3 轮，每轮开始时调用一次。</summary>
    public static AudioSource PlayAttack3Cycle()
    {
        EnsureBattle();
        StopSource(ref attack3Source);
        attack3Source = SoundKit.Play(Load(Attack3Cycle), SfxVolume);
        return attack3Source;
    }

    /// <summary>
    /// 掐掉所有 boss 攻击音。
    /// 调用点：boss 死亡、玩家死亡重置、攻击状态退出。
    /// </summary>
    public static void StopAttackSfx()
    {
        StopSource(ref attack1Source);
        StopSource(ref attack2Source);
        StopSource(ref attack3Source);
    }

    private static void StopSource(ref AudioSource source)
    {
        if (source == null)
        {
            return;
        }

        source.Stop();
        source = null;
    }

    /// <summary>按技能编号播（1/2/3）</summary>
    public static AudioSource PlayAttack(int skill)
    {
        return skill == 1 ? PlayAttack1() : skill == 2 ? PlayAttack2() : PlayAttack3Cycle();
    }

    /// <summary>破盾：晶甲碎裂 + 低频轰</summary>
    public static AudioSource PlayShieldBreak() { EnsureBattle(); return SoundKit.Play(Load(ShieldBreak), SfxVolume); }

    /// <summary>受击：金属被砸凹 + 伺服受力</summary>
    public static AudioSource PlayHurt(float volume = 0.85f) { EnsureBattle(); return SoundKit.Play(Load(Hurt), volume); }

    /// <summary>死亡：哀呜 + 齿轮卡死 + 坍塌</summary>
    public static AudioSource PlayDeath() { EnsureBattle(); return SoundKit.Play(Load(Death), SfxVolume); }

    /// <summary>加农炮</summary>
    public static AudioSource PlayCannon() => SoundKit.Play(Load(Cannon), SfxVolume);
}

/// <summary>
/// Boss 战音频宿主（运行时自动创建，只给 BossBattleAudio 用）
/// 负责：入场音乐 → 战斗 BGM 自动衔接、Boss 战状态跟随、音量淡变。
/// </summary>
public class BossBattleAudioHost : MonoBehaviour
{
    private static BossBattleAudioHost instance;

    private AudioSource bgm;
    private AudioSource accomp;
    private AudioSource gearAmb;
    private AudioSource clankAmb;

    private bool bossActive;
    private bool initialized;

    /// <summary>Boss 战状态防抖时间（秒），避免切换世界时抖动导致反复重启音乐</summary>
    private const float StateDebounce = 0.5f;
    private bool pendingActive;
    private float pendingTime;

    private void Awake()
    {
        if (instance != null && instance != this)
        {
            Destroy(this);
            return;
        }

        instance = this;
        DontDestroyOnLoad(gameObject);
    }

    private void OnDestroy()
    {
        if (instance == this)
        {
            instance = null;
        }
    }

    public static BossBattleAudioHost Ensure()
    {
        if (instance != null)
        {
            return instance;
        }

        GameObject go = GameObject.Find("[BossBattleAudio]");

        if (go == null)
        {
            go = new GameObject("[BossBattleAudio]");
        }

        instance = go.GetComponent<BossBattleAudioHost>();

        if (instance == null)
        {
            instance = go.AddComponent<BossBattleAudioHost>();
        }

        return instance;
    }

    public static void PlayLoop(AudioClip clip, float volume)
    {
        BossBattleAudioHost host = Ensure();

        if (host == null || clip == null)
        {
            return;
        }

        if (host.bgm == null)
        {
            host.bgm = host.NewSource(clip, true, true);
        }
        else if (host.bgm.clip != clip)
        {
            host.bgm.clip = clip;
        }

        if (host.bgm != null && !host.bgm.isPlaying)
        {
            host.bgm.Play();
        }

        host.bgm.volume = Mathf.Clamp01(volume);
    }

    public static void StopLoop(float fade)
    {
        if (instance == null || instance.bgm == null)
        {
            return;
        }

        instance.bgm.volume = 0f;
        instance.bgm.Stop();
    }

    /// <summary>二重旋律伴奏：和主曲同时起播、同长度，音量比主曲低</summary>
    public static void PlayAccomp(AudioClip clip, float volume)
    {
        BossBattleAudioHost host = Ensure();

        if (host == null || clip == null)
        {
            return;
        }

        if (host.accomp == null)
        {
            host.accomp = host.NewSource(clip, true, false);
        }
        else if (host.accomp.clip != clip)
        {
            host.accomp.Stop();
            host.accomp.clip = clip;
        }

        if (host.accomp != null)
        {
            host.accomp.volume = Mathf.Clamp01(volume);

            // 已经在播就不重启（重启会造成音频断点/卡顿）
            if (!host.accomp.isPlaying) host.accomp.Play();
        }
    }

    public static void StopAccomp(float fade)
    {
        if (instance == null || instance.accomp == null)
        {
            return;
        }

        instance.accomp.volume = 0f;
        instance.accomp.Stop();
    }

    /// <summary>机械背景底噪：齿轮转动 + 零件碰撞，低音量循环</summary>
    public static void PlayAmbience(AudioClip gear, AudioClip clank)
    {
        BossBattleAudioHost host = Ensure();

        if (host == null)
        {
            return;
        }

        if (gear != null)
        {
            if (host.gearAmb == null) host.gearAmb = host.NewSource(gear, true, false);
            else if (host.gearAmb.clip != gear) host.gearAmb.clip = gear;

            if (host.gearAmb != null)
            {
                host.gearAmb.volume = 0.35f;
                if (!host.gearAmb.isPlaying) host.gearAmb.Play();
            }
        }

        if (clank != null)
        {
            if (host.clankAmb == null) host.clankAmb = host.NewSource(clank, true, false);
            else if (host.clankAmb.clip != clank) host.clankAmb.clip = clank;

            if (host.clankAmb != null)
            {
                host.clankAmb.volume = 0.28f;
                if (!host.clankAmb.isPlaying) host.clankAmb.Play();
            }
        }
    }

    public static void StopAmbience(float fade)
    {
        if (instance == null)
        {
            return;
        }

        if (instance.gearAmb != null) { instance.gearAmb.volume = 0f; instance.gearAmb.Stop(); }
        if (instance.clankAmb != null) { instance.clankAmb.volume = 0f; instance.clankAmb.Stop(); }
    }

    // ---- 内部 ----

    private AudioSource NewSource(AudioClip clip, bool loop, bool playOnAwake)
    {
        AudioSource source = gameObject.AddComponent<AudioSource>();
        source.clip = clip;
        source.loop = loop;
        source.playOnAwake = playOnAwake;
        source.spatialBlend = 0f;
        source.volume = 0f;
        return source;
    }

    private void Update()
    {
        // 跟随 BossWorld 状态：进 / 出 Boss 战（自动触发，无需其它脚本）
        bool now = BossWorld.Instance != null && BossWorld.Instance.gameObject.activeSelf;

        if (!initialized)
        {
            initialized = true;
            bossActive = now;

            // 进场景时 Boss 战已经开打（例如直接读档到 Boss）：立刻接管
            if (now)
            {
                BossBattleAudio.BeginBossFight(true);
            }

            return;
        }

        // 防抖：状态要持续 0.5 秒才生效。
        // 世界切换（2D/3D）时会有大量对象 SetActive 抖动，若不防抖会反复重启 Boss 音乐 → 卡顿。
        if (now == bossActive)
        {
            pendingActive = now;
            pendingTime = 0f;
            return;
        }

        if (now != pendingActive)
        {
            pendingActive = now;
            pendingTime = 0f;
        }

        pendingTime += Time.unscaledDeltaTime;

        if (pendingTime < StateDebounce)
        {
            return;
        }

        bossActive = now;
        pendingTime = 0f;

        if (now)
        {
            BossBattleAudio.BeginBossFight(true);
        }
        else
        {
            BossBattleAudio.EndBossFight();
        }
    }
}
