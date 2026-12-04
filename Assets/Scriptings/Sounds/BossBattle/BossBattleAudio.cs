using UnityEngine;

/// <summary>
/// Boss 战音频控制（独立脚本）—— 脚本：Scriptings/Sounds/BossBattle｜音频：Resources/BossSounds/Boss
///
/// 一整套 Boss 战音频，含：
///   入场动画音乐、全局战斗 BGM（60s 循环）、三种攻击音效、破盾、受击、死亡、加农炮
///
/// ── Boss 战期间关闭其他背景音乐 ──────────────────────────────
///  进入 BossWorld 时会调用 BackgroundMusic.EnterBossFight() 关掉场景 BGM，
///  战斗结束（BossWorld 关闭）再恢复；同时自己播 Boss 战 BGM。
///
/// ── 时间轴对齐 ────────────────────────────────────────────
///  入场音乐长度 = 入场视频长度（10.04s），播完自动切战斗 BGM
///  攻击音效长度 = BossAttack 的前摇 + 持续时间（攻击1 3+3s、攻击2 4+2s、攻击3 三次）
/// </summary>
public static class BossBattleAudio
{
    // ---- 音频路径（相对 Resources/）----
    public const string Root = "BossSounds/Boss/";

    public const string BattleBgm = Root + "BGM_Boss_Battle_Loop";
    public const string EnterMusic = Root + "Boss_Enter_Rage";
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

    /// <summary>入场音乐时长（= 入场视频 10.04s）</summary>
    public const float EnterDuration = 10.04f;

    /// <summary>BGM 音量</summary>
    public static float BgmVolume { get; set; } = 0.75f;

    /// <summary>音效音量</summary>
    public static float SfxVolume { get; set; } = 0.95f;

    private static bool inBattle;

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
    /// 播放入场动画音乐（超燃 10 秒），并关闭其他背景音乐。
    /// 播完由 BossBattleAudioHost 自动切到战斗 BGM。
    /// </summary>
    public static void PlayEnterMusic()
    {
        BossBattleAudioHost.PlayEnter(Load(EnterMusic), EnterDuration);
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

    /// <summary>Boss 战开始：关别的 BGM → 播入场 → 自动转战斗 BGM</summary>
    public static void BeginBossFight(bool withEnterMusic = true)
    {
        // 彻底压掉场景 BGM（不只是淡出，直接静音锁住）
        BackgroundMusic.Suppress(true);
        BackgroundMusic.EnterBossFight(1.0f);

        inBattle = true;

        Warmup();   // 先把音效准备好，避免第一条攻击音迟到

        BossBattleAudioHost host = BossBattleAudioHost.Ensure();

        if (host != null)
        {
            host.PlayIntroThenBattle(withEnterMusic);
        }
    }

    /// <summary>Boss 战结束：停 Boss BGM，解压并恢复场景 BGM</summary>
    public static void EndBossFight()
    {
        inBattle = false;
        StopBattleBgm(1.5f);
        BackgroundMusic.ExitBossFight(1.5f);
        BackgroundMusic.Suppress(false);
    }

    // ============================================================ 攻击 / 反馈

    /// <summary>攻击1：激光（3s 蓄力 + 3s 喷射）</summary>
    public static AudioSource PlayAttack1() { EnsureBattle(); return SoundKit.Play(Load(Attack1), SfxVolume); }

    /// <summary>攻击2：矩阵（4s 蓄能 + 2s 爆发）</summary>
    public static AudioSource PlayAttack2() { EnsureBattle(); return SoundKit.Play(Load(Attack2), SfxVolume); }

    /// <summary>攻击3：一轮完整攻击（跟踪蓄力 3s → 蓄满 → 激光发射 → 尾音，共 5s）。
    /// 攻击3 共 3 轮，每轮开始时调用一次。</summary>
    public static AudioSource PlayAttack3Cycle() { EnsureBattle(); return SoundKit.Play(Load(Attack3Cycle), SfxVolume); }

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
    private AudioSource enter;
    private float enterTimer;
    private bool introPending;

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

    /// <summary>
    /// Boss 战音乐启动流程：
    ///   有入场音乐 → 先播 10.04s 入场曲，播完自动切 60s 战斗 BGM
    ///   无入场音乐 → 直接播战斗 BGM
    /// </summary>
    public void PlayIntroThenBattle(bool withEnterMusic)
    {
        AudioClip enterClip = Resources.Load<AudioClip>(BossBattleAudio.EnterMusic);

        if (withEnterMusic && enterClip != null)
        {
            // 先静音战斗 BGM，入场曲独占
            if (bgm != null) bgm.volume = 0f;

            enterTimer = enterClip.length > 0.5f ? enterClip.length : BossBattleAudio.EnterDuration;

            if (enter != null)
            {
                enter.Stop();
                Destroy(enter);
            }

            enter = NewSource(enterClip, true, false);
            enter.volume = 0.95f;
            if (enter != null) enter.Play();

            introPending = true;
        }
        else
        {
            introPending = false;
            enterTimer = 0f;
            BossBattleAudio.PlayBattleBgm();
        }
    }

    // ---- 对外（只给 BossBattleAudio 调）----

    public static void PlayEnter(AudioClip clip, float duration)
    {
        BossBattleAudioHost host = Ensure();

        if (host == null)
        {
            return;
        }

        host.PlayIntroThenBattle(true);
    }

    private static void PlayEnterLegacy(AudioClip clip, float duration)
    {
        BossBattleAudioHost host = Ensure();

        if (host == null || clip == null)
        {
            return;
        }

        // 入场音乐期间先把战斗 BGM 静音（不销毁，等衔接）
        if (host.bgm != null)
        {
            host.bgm.volume = 0f;
        }

        if (host.enter != null)
        {
            host.enter.Stop();
            Destroy(host.enter);
        }

        host.enter = host.NewSource(clip, true, false);
        host.enter.volume = 0.95f;

        if (host.enter != null)
        {
            host.enter.Play();
        }

        host.enterTimer = Mathf.Max(0.5f, duration);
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
        // 入场音乐播完 → 自动转战斗 BGM
        if (introPending)
        {
            enterTimer -= Time.unscaledDeltaTime;

            if (enterTimer <= 0f)
            {
                introPending = false;

                if (enter != null)
                {
                    enter.Stop();
                }

                BossBattleAudio.PlayBattleBgm();
            }
        }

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