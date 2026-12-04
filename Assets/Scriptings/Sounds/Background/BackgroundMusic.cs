using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// 背景音乐 + 环境底噪 —— 脚本：Scriptings/Sounds/Background
///
/// ── 播放范围（按地图实际坐标，从场景容器名读出来的）──────────────
///  标题界面 Startup            ：大厅曲（需求表 BGM-01A 适用主界面）
///  Act_01_Welcome_000_228      ：大厅双轨        ┐ 第一、二幕
///  Act_02_Workshop_228_540     ：大厅双轨        ┘
///  Act_03_Archives_540_662     ：圣殿双轨        ┐ 第三、四幕（含 Boss）
///  Act_04_Finale_662_900       ：圣殿双轨        ┘
///  分界 X = 540（带 6 单位回滞，站在门口不会来回切歌）
///
/// ── 特殊限制 ───────────────────────────────────────────────
///  Boss 战（BossWorld 激活）  ：关闭背景音乐，保留环境底噪
///  结局                      ：关闭背景音乐后播结局曲（接口已预留，当前不调用）
///
/// ── 性能约定（避免卡死）────────────────────────────────────
///  · 4 条常驻音源全部是 Streaming（BGM 双轨 + 环境双轨），内存占用只有几十 KB
///  · 玩家引用只查一次并缓存，不做每帧 GameObject.Find
///  · 坐标判定每 0.25 秒一次，不是每帧
/// </summary>
public static class BackgroundMusic
{
    public enum Area
    {
        Hall,      // 第一、二幕
        Sanctum,   // 第三、四幕
    }

    // ---- 资源路径（相对 Resources/Sounds/）----
    public const string Hall3D = "BGM/BGM_Hall_3D_Loop";
    public const string Hall2D = "BGM/BGM_Hall_2D_Loop";
    public const string Sanctum3D = "BGM/BGM_Sanctum_3D_Loop";
    public const string Sanctum2D = "BGM/BGM_Sanctum_2D_Loop";
    public const string EndingTrue = "BGM/BGM_Ending_True";
    public const string EndingHidden = "BGM/BGM_Ending_Hidden";
    public const string Ambience3D = "Ambience/AMB_Ruins_Wind_Loop";
    public const string Ambience2D = "Ambience/AMB_Past_Clockwork_Loop";

    /// <summary>维度交叉淡变（需求表 0.5~0.6s）</summary>
    public const float DimensionCrossfade = 0.55f;

    /// <summary>进 / 出 Boss 战的淡变</summary>
    public const float BossFade = 1.2f;

    /// <summary>地图分界：Act_03 起点 X = 540</summary>
    public const float SanctumStartX = 540f;

    /// <summary>分界回滞</summary>
    public const float AreaHysteresis = 6f;

    private static BackgroundMusicHost host;

    private static BackgroundMusicHost Host
    {
        get
        {
            if (host != null)
            {
                return host;
            }

            GameObject found = GameObject.Find("[BackgroundMusic]");

            if (found == null)
            {
                found = new GameObject("[BackgroundMusic]");
                Object.DontDestroyOnLoad(found);
            }

            host = found.GetComponent<BackgroundMusicHost>();

            if (host == null)
            {
                host = found.AddComponent<BackgroundMusicHost>();
            }

            return host;
        }
    }

    /// <summary>进游戏自动常驻（只创建宿主，音源由宿主 Start 铺开）</summary>
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void AutoStart()
    {
        BackgroundMusicHost h = Host;

        if (h == null)
        {
            Debug.LogWarning("[BackgroundMusic] 宿主创建失败，音乐不播放（不影响游戏）");
        }
    }

    // ============================================================ 对外接口

    public static Area CurrentArea
    {
        get => Host.area;
        set => Host.SetArea(value, 1.2f);
    }

    public static bool Is3D => Host.is3D;

    public static float BgmVolume
    {
        get => Host.bgmVolume;
        set => Host.SetBgmVolume(value, 0.2f);
    }

    public static float AmbienceVolume
    {
        get => Host.ambienceVolume;
        set => Host.SetAmbienceVolume(value, 0.2f);
    }

    public static void SetArea(Area area, float fade = 1.2f) => Host.SetArea(area, fade);

    public static void SetDimension(bool is3D, float fade = DimensionCrossfade) => Host.SetDimension(is3D, fade);

    /// <summary>进入 Boss 战：关闭背景音乐（环境底噪保留）</summary>
    public static void EnterBossFight(float fade = BossFade) => Host.SetBossFight(true, fade);

    /// <summary>离开 Boss 战：淡回当前区域音乐</summary>
    public static void ExitBossFight(float fade = BossFade) => Host.SetBossFight(false, fade);

    /// <summary>
    /// 【预留·当前不调用】结局曲：会先关闭背景音乐，再淡入结局曲（单次不循环）。
    /// 结局音乐做好后接一行 BackgroundMusic.PlayEnding(true) 即生效。
    /// </summary>
    public static void PlayEnding(bool trueEnding, float fade = 1.5f) =>
        Host.PlayEnding(trueEnding ? EndingTrue : EndingHidden, fade);

    public static void StopAll(float fade = 0.6f) => Host.StopAll(fade);

    /// <summary>
    /// 压制开关：Boss 战 / 结局期间由 BossBattleAudio 打开。
    /// 打开后场景 BGM 一律强制静音，任何逻辑改音量都不会响。
    /// </summary>
    public static void Suppress(bool on)
    {
        Host.suppressed = on;

        if (on)
        {
            Host.HardSilence();
        }
        else
        {
            Host.SetAmbienceVolume(Host.ambienceVolume, 0.8f);
            Host.ResumeAfterSilence();
            Host.ApplyBgmVolumes(0.8f);
        }
    }

    public static void Pause(bool paused) => Host.SetPaused(paused);

    public static bool IsBgmPlaying => Host.IsBgmAudible;
}

/// <summary>
/// BGM 宿主：2 条 BGM 轨（双轨同步）+ 2 条环境底噪 + 1 条结局轨。
/// 只给 BackgroundMusic 用；任何 clip 缺失都只会让对应轨沉默，不会中断游戏。
/// </summary>
public class BackgroundMusicHost : MonoBehaviour
{
    public BackgroundMusic.Area area = BackgroundMusic.Area.Hall;
    public bool is3D = true;
    public float bgmVolume = 0.7f;
    public float ambienceVolume = 0.45f;

    private bool inBossFight;
    private bool endingPlaying;

    /// <summary>外部压制开关（Boss 战 / 结局期间由 BossBattleAudio 打开）</summary>
    public bool suppressed;

    /// <summary>
    /// 强制静音：取消残留淡变 + 音量归零 + 暂停。
    /// 连环境底噪（风声/钟表声）一起停 —— 玩家会把它们也当成"背景音乐"。
    /// </summary>
    public void HardSilence()
    {
        Silence(bgm3D);
        Silence(bgm2D);
        Silence(amb3D);
        Silence(amb2D);
    }

    private static void Silence(AudioSource source)
    {
        if (source == null)
        {
            return;
        }

        SoundKit.CancelFade(source);
        source.volume = 0f;

        if (source.isPlaying)
        {
            source.Pause();
        }
    }

    /// <summary>解除压制后恢复播放（含环境底噪）</summary>
    public void ResumeAfterSilence()
    {
        if (bgm3D != null && !bgm3D.isPlaying) bgm3D.UnPause();
        if (bgm2D != null && !bgm2D.isPlaying) bgm2D.UnPause();
        if (amb3D != null && !amb3D.isPlaying) amb3D.UnPause();
        if (amb2D != null && !amb2D.isPlaying) amb2D.UnPause();
    }

    private AudioSource bgm3D;
    private AudioSource bgm2D;
    private AudioSource amb3D;
    private AudioSource amb2D;
    private AudioSource endingSource;

    private string pair3D;
    private string pair2D;

    // 游戏侧观测值（只在游戏真的变化时跟随；手动调用的值不会被覆盖）
    private bool gameWorldIs3D = true;
    private bool gameBossActive;
    private bool gameInSanctum;

    // 缓存玩家，按 0.25s 节流检查位置
    private Transform player3D;
    private Transform player2D;
    private float areaCheckTimer;


    // ============================================================ 启动

    private void Start()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;

        StartAmbience();
        SetArea(BackgroundMusic.Area.Hall, 1.5f);
    }

    private void OnDestroy()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        // 换场景重铺：底噪常驻，区域回到默认再交给坐标判定
        StartAmbience();

        if (pair3D == null)
        {
            SetArea(BackgroundMusic.Area.Hall, 1.0f);
        }
    }

    // ============================================================ 每帧

    private void Update()
    {

        // 维度跟随（Q 切换时游戏状态变化才触发）
        bool worldIs3D = WorldSwitchManage.Instance == null || WorldSwitchManage.Instance.nowWorld;

        if (worldIs3D != gameWorldIs3D)
        {
            gameWorldIs3D = worldIs3D;
            SetDimension(worldIs3D);
        }

        // Boss 战跟随
        bool bossNow = BossWorld.Instance != null && BossWorld.Instance.gameObject.activeSelf;

        if (bossNow != gameBossActive)
        {
            gameBossActive = bossNow;
            SetBossFight(bossNow, BackgroundMusic.BossFade);
        }

        // 区域跟随：0.25 秒检查一次玩家 X 坐标
        areaCheckTimer += Time.unscaledDeltaTime;

        if (areaCheckTimer >= 0.25f)
        {
            areaCheckTimer = 0f;
            UpdateAreaByPosition();
        }
    }

    // ============================================================ 区域（按坐标）

    private void UpdateAreaByPosition()
    {
        Transform player = ResolvePlayer();

        if (player == null)
        {
            return;
        }

        float x = player.position.x;

        bool sanctum = gameInSanctum
            ? x >= BackgroundMusic.SanctumStartX - BackgroundMusic.AreaHysteresis
            : x >= BackgroundMusic.SanctumStartX + BackgroundMusic.AreaHysteresis;

        if (sanctum != gameInSanctum)
        {
            gameInSanctum = sanctum;
            SetArea(sanctum ? BackgroundMusic.Area.Sanctum : BackgroundMusic.Area.Hall, 1.2f);
        }
    }

    private Transform ResolvePlayer()
    {
        if (player3D == null)
        {
            GameObject go = GameObject.Find("Player3D");
            if (go != null) player3D = go.transform;
        }

        if (player2D == null)
        {
            GameObject go = GameObject.Find("Player2D");
            if (go != null) player2D = go.transform;
        }

        Transform picked = is3D ? player3D : player2D;

        if (picked == null)
        {
            picked = player3D != null ? player3D : player2D;
        }

        return picked;
    }

    // ============================================================ 环境底噪

    private void StartAmbience()
    {
        if (amb3D == null)
        {
            amb3D = SoundKit.CreateSource(BackgroundMusic.Ambience3D, is3D ? ambienceVolume : 0f, true);

            if (amb3D != null)
            {
                amb3D.Play();
            }
        }

        if (amb2D == null)
        {
            amb2D = SoundKit.CreateSource(BackgroundMusic.Ambience2D, is3D ? 0f : ambienceVolume, true);

            if (amb2D != null)
            {
                amb2D.Play();
            }
        }
    }

    // ============================================================ 区域 / 维度 / Boss

    public void SetArea(BackgroundMusic.Area target, float fade)
    {
        area = target;

        // 被压制（Boss 战 / 结局）时不换曲、不抬音量
        if (suppressed)
        {
            HardSilence();
            return;
        }

        string want3D = target == BackgroundMusic.Area.Hall ? BackgroundMusic.Hall3D : BackgroundMusic.Sanctum3D;
        string want2D = target == BackgroundMusic.Area.Hall ? BackgroundMusic.Hall2D : BackgroundMusic.Sanctum2D;

        if (pair3D == want3D && pair2D == want2D && bgm3D != null && bgm2D != null)
        {
            ApplyBgmVolumes(fade);
            return;
        }

        StopSource(ref bgm3D, fade);
        StopSource(ref bgm2D, fade);

        bgm3D = SoundKit.CreateSource(want3D, 0f, true);
        bgm2D = SoundKit.CreateSource(want2D, 0f, true);

        if (bgm3D != null) bgm3D.Play();
        if (bgm2D != null) bgm2D.Play();

        pair3D = want3D;
        pair2D = want2D;

        ApplyBgmVolumes(fade);
    }

    public void SetDimension(bool is3DNow, float fade = BackgroundMusic.DimensionCrossfade)
    {
        is3D = is3DNow;

        ApplyBgmVolumes(fade);

        if (suppressed)
        {
            Silence(amb3D);
            Silence(amb2D);
            return;
        }

        SoundKit.FadeTo(amb3D, is3D ? ambienceVolume : 0f, fade);
        SoundKit.FadeTo(amb2D, is3D ? 0f : ambienceVolume, fade);
    }

    /// <summary>BGM 目标音量：Boss 战 / 结局 / 外部压制期间为 0</summary>
    public void ApplyBgmVolumes(float fade)
    {
        if (suppressed)
        {
            HardSilence();
            return;
        }

        bool allowed = !inBossFight && !endingPlaying;
        float t3 = allowed && is3D ? bgmVolume : 0f;
        float t2 = allowed && !is3D ? bgmVolume : 0f;

        SoundKit.FadeTo(bgm3D, t3, fade);
        SoundKit.FadeTo(bgm2D, t2, fade);
    }

    public void SetBossFight(bool bossNow, float fade)
    {
        inBossFight = bossNow;
        ApplyBgmVolumes(fade);
    }

    /// <summary>结局：先关 BGM，再淡入结局曲（单次）</summary>
    public void PlayEnding(string pathUnderSounds, float fade)
    {
        endingPlaying = true;
        inBossFight = false;
        ApplyBgmVolumes(fade);

        StopSource(ref endingSource, fade);

        endingSource = SoundKit.CreateSource(pathUnderSounds, 0f, false);

        if (endingSource == null)
        {
            return;
        }

        endingSource.Play();
        SoundKit.FadeTo(endingSource, bgmVolume, fade);
    }

    // ============================================================ 音量 / 停止 / 暂停

    public void SetBgmVolume(float volume, float fade)
    {
        bgmVolume = Mathf.Clamp01(volume);
        ApplyBgmVolumes(fade);
    }

    public void SetAmbienceVolume(float volume, float fade)
    {
        ambienceVolume = Mathf.Clamp01(volume);

        // 被压制（Boss 战 / 结局）时不允许把底噪抬回来
        if (suppressed)
        {
            Silence(amb3D);
            Silence(amb2D);
            return;
        }

        SoundKit.FadeTo(amb3D, is3D ? ambienceVolume : 0f, fade);
        SoundKit.FadeTo(amb2D, is3D ? 0f : ambienceVolume, fade);
    }

    public bool IsBgmAudible =>
        (bgm3D != null && bgm3D.volume > 0.01f) || (bgm2D != null && bgm2D.volume > 0.01f);

    public void StopAll(float fade)
    {
        StopSource(ref bgm3D, fade);
        StopSource(ref bgm2D, fade);
        StopSource(ref amb3D, fade);
        StopSource(ref amb2D, fade);
        StopSource(ref endingSource, fade);

        pair3D = null;
        pair2D = null;
        endingPlaying = false;
        inBossFight = false;
    }

    public void SetPaused(bool paused)
    {
        SetPausedOn(bgm3D, paused);
        SetPausedOn(bgm2D, paused);
        SetPausedOn(amb3D, paused);
        SetPausedOn(amb2D, paused);
        SetPausedOn(endingSource, paused);
    }

    // ============================================================ 内部


    private static void StopSource(ref AudioSource source, float fade)
    {
        if (source == null)
        {
            return;
        }

        source.Stop();
        Destroy(source);
        source = null;
    }

    private static void SetPausedOn(AudioSource source, bool paused)
    {
        if (source == null)
        {
            return;
        }

        if (paused) source.Pause();
        else source.UnPause();
    }
}