using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnityEngine.Video;

/// <summary>
/// Boss 登场动画：boss 从巡逻进入战斗的那一刻，暂停全部游戏逻辑，
/// 全屏播放 BossReady 视频（强制 16:9 观看，多余部分用黑边补齐，上下也留黑边），
/// 播放结束后自动恢复逻辑。
///
/// 这个脚本不需要挂到任何场景物体上，进场景会自动创建自己。
/// 触发点：BossWorld 被激活（BossPatrol 结束 → BossWorld.Build()）就是"进入战斗"。
/// </summary>
// 变更标记 1
[DisallowMultipleComponent]
public class BossStartVideo : MonoBehaviour
{
    [Header("视频")]
    [Tooltip("Resources 下的视频路径（不带扩展名）")]
    public string videoPath = "BossStartVideo/BossReady";

    [Header("音频")]
    [Tooltip("视频自带音轨的放大倍数：1 = 原样，2.2 ≈ +6.8dB，3.2 ≈ +10dB")]
    [Range(0.5f, 6f)]
    public float videoAudioGain = 2.2f;

    [Tooltip("和视频一起播的配乐（Resources 路径，不带扩展名）")]
    public string musicPath = "BossSounds/Boss/BossReady_Intro_Music";

    [Tooltip("配乐音量（压在人声/视频音轨下面当铺底）")]
    [Range(0f, 1f)]
    public float musicVolume = 0.6f;

    [Header("观看比例")]
    [Tooltip("强制观看比例：16:9")]
    public float aspectWidth = 16f;
    public float aspectHeight = 9f;

    [Tooltip("上下额外黑边（占屏幕高度的比例，0.05 = 每边留 5%）")]
    [Range(0f, 0.3f)]
    public float letterboxPadding = 0.06f;

    [Tooltip("画面最大高度占屏幕高度的比例，避免超宽屏时画面过高")]
    [Range(0.3f, 1f)]
    public float maxHeightRatio = 1f;

    // ---- 运行时 ----
    private static BossStartVideo instance;

    private VideoPlayer player;
    private RenderTexture targetTexture;
    private GameObject canvasRoot;
    private RectTransform videoRect;
    private bool playing;
    private bool started;
    private float playTimer;
    private float savedTimeScale = 1f;
    private VideoClip clip;
    private AudioClip musicClip;
    private AudioSource musicSource;
    private bool musicStarted;
    private float musicResyncTimer;

    // 播放期间被挂起的游戏逻辑脚本（播完原样恢复）
    private readonly List<Behaviour> suspended = new List<Behaviour>();

    // 上一次看到的 BossWorld 激活状态，用来抓"刚进入战斗"的那一帧
    private bool lastBossWorldActive;
    private bool bossWorldSeen;

    /// <summary>进场景自动启动（不需要挂场景）</summary>
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        if (instance != null)
        {
            return;
        }

        GameObject host = new GameObject("BossStartVideo");
        DontDestroyOnLoad(host);
        instance = host.AddComponent<BossStartVideo>();
    }

    private void Awake()
    {
        if (instance != null && instance != this)
        {
            Destroy(gameObject);
            return;
        }

        instance = this;
        clip = Resources.Load<VideoClip>(videoPath);

        // 备用路径：万一把视频放到了 Resources/Videos 下也能找到
        if (clip == null)
        {
            clip = Resources.Load<VideoClip>("Videos/BossReady");
        }

        if (clip == null)
        {
            Debug.LogWarning("[BossStartVideo] 找不到视频: Resources/" + videoPath);
        }

        // 配乐（和视频叠播的 10 秒铺底）
        musicClip = Resources.Load<AudioClip>(musicPath);

        if (musicClip == null)
        {
            Debug.LogWarning("[BossStartVideo] 找不到配乐: Resources/" + musicPath + "（视频音轨照常播）");
        }
    }

    private void Update()
    {
        if (playing)
        {
            // 每帧强制保持暂停：防止别的脚本（比如攻击顿帧的协程）把 timeScale 改回去
            if (!Mathf.Approximately(Time.timeScale, 0f))
            {
                Time.timeScale = 0f;
            }

            UpdateVideoLayout();

            // 配乐等视频真正滚起来（isPlaying 且 time 已经走过去）再起，
            // 并把它对齐到视频当前进度，保证音画同步（prepare 阶段的 frame 不可信）
            if (!musicStarted && musicSource != null && musicSource.clip != null
                && player != null && player.isPlaying && player.time > 0.05)
            {
                musicStarted = true;

                float startAt = (float)player.time;
                if (startAt > 0f && startAt < musicSource.clip.length - 0.1f)
                {
                    musicSource.time = startAt;
                }

                musicSource.Play();
            }

            // 漂移校正：视频解码跟不上真实时间（编辑器掉帧 + skipOnDrop）时，
            // 按真实时间走的配乐会慢慢跑到前面。每 1s 量一次，偏差超过 0.15s 就把配乐拉回视频时钟。
            if (musicStarted && musicSource != null && musicSource.isPlaying
                && player != null && player.isPlaying)
            {
                musicResyncTimer += Time.unscaledDeltaTime;

                if (musicResyncTimer >= 1f)
                {
                    musicResyncTimer = 0f;

                    float target = (float)player.time;
                    float off = musicSource.time - target;

                    if (target > 0.05f && Mathf.Abs(off) > 0.15f)
                    {
                        // 实测正常情况偏移一直在 ±0.08s 内，只有解码严重掉帧才会走到这里
                        Debug.Log("[BossStartVideo] 音画漂移校正: music=" + musicSource.time.ToString("F2")
                            + " → video=" + target.ToString("F2") + "（偏移 " + off.ToString("F2") + "）");
                        musicSource.time = target;
                    }
                }
            }

            if (player != null && player.isPlaying)
            {
                started = true;
            }

            if (started)
            {
                playTimer += Time.unscaledDeltaTime;
            }
            else if (player != null && player.isPrepared)
            {
                started = true;
            }

            // 正常播完：以视频时长为准（timeScale=0 时播放器状态可能抖动，不能拿 isPlaying 当结束依据）
            float duration = clip != null ? (float)clip.length : 0f;

            if (duration > 0.05f)
            {
                if (playTimer >= duration + 0.25f)
                {
                    Finish();
                    return;
                }
            }
            else if (started && playTimer > 1f)
            {
                Finish();
                return;
            }

            // 播放器被中断（出错/被系统跳过）：播到一半以上才当作异常结束
            if (started && player != null && !player.isPlaying && playTimer > Mathf.Max(0.5f, duration * 0.5f))
            {
                Finish();
            }

            return;
        }

        // ---- 检测：BossWorld 从"未激活"变成"激活" = boss 从巡逻进入战斗 ----
        BossWorld world = BossWorld.Instance;

        if (world == null)
        {
            bossWorldSeen = false;
            lastBossWorldActive = false;
            return;
        }

        bool active = world.gameObject.activeSelf;

        // 第一次见到时只记录状态，不算"进入战斗"（场景刚加载时 BossWorld 会自己关掉）
        if (!bossWorldSeen)
        {
            bossWorldSeen = true;
            lastBossWorldActive = active;
            return;
        }

        if (active && !lastBossWorldActive)
        {
            Play();
        }

        lastBossWorldActive = active;
    }

    /// <summary>开始播放：暂停全部逻辑 + 全屏 16:9 画面</summary>
    public void Play()
    {
        if (playing || clip == null)
        {
            return;
        }

        playing = true;
        started = false;
        musicStarted = false;
        musicResyncTimer = 0f;
        playTimer = 0f;

        // 视频自带音轨独占：先把 Boss 战 BGM 压掉，播完在 Finish() 里接回来
        BossBattleAudio.SuspendForVideo();

        // 暂停全部游戏逻辑
        PauseAllLogic();

        BuildUI();
        StartCoroutine(PlayWhenReady());
    }

    // ============================================================ 暂停 / 恢复全部逻辑

    /// <summary>
    /// 暂停所有游戏逻辑：
    /// ① timeScale = 0（玩家移动、跳跃、重力、动画、物理全部停）
    /// ② 另外把游戏逻辑脚本显式 enabled = false —— 防止有脚本用 unscaled 时间或自己改回 timeScale
    /// </summary>
    private void PauseAllLogic()
    {
        savedTimeScale = Time.timeScale;
        Time.timeScale = 0f;

        suspended.Clear();

        Suspend<PlayerController2D>();
        Suspend<PlayerController3D>();
        Suspend<Boss>();
        Suspend<Monster>();
        Suspend<PlayerAttack>();
        Suspend<PlayerHealth>();
        Suspend<InputCenter>();
    }

    private void Suspend<T>() where T : Behaviour
    {
        T[] found = Object.FindObjectsByType<T>(FindObjectsInactive.Include, FindObjectsSortMode.None);

        for (int i = 0; i < found.Length; i++)
        {
            T behaviour = found[i];

            if (behaviour == null || !behaviour.enabled)
            {
                continue;
            }

            // 不要把自己的组件停掉
            if (behaviour is BossStartVideo)
            {
                continue;
            }

            suspended.Add(behaviour);
            behaviour.enabled = false;
        }
    }

    /// <summary>恢复全部逻辑</summary>
    private void ResumeAllLogic()
    {
        for (int i = 0; i < suspended.Count; i++)
        {
            if (suspended[i] != null)
            {
                suspended[i].enabled = true;
            }
        }

        suspended.Clear();

        Time.timeScale = savedTimeScale <= 0f ? 1f : savedTimeScale;
    }

    private IEnumerator PlayWhenReady()
    {
        player.Prepare();

        float wait = 0f;

        // 冷启动解码 5MB 的 H.264 可能要好几秒（实测首次 Prepare 会超过 5s），
        // 超时太短会直接跳过整段入场动画，所以给到 20s；期间画面是黑底，不会穿帮。
        while (!player.isPrepared && wait < 20f)
        {
            wait += Time.unscaledDeltaTime;
            yield return null;
        }

        if (!player.isPrepared)
        {
            Debug.LogWarning("[BossStartVideo] 视频准备超时（>20s），跳过动画");
            Finish();
            yield break;
        }

        player.Play();
        started = true;

        // 配乐不在这里起：视频 Prepare 完之后首帧还有一点延迟，
        // 这里直接 Play() 会让配乐比画面早 1 秒多。改在 Update 里等"视频真的出帧"再起。
    }

    // ============================================================ UI

    private void BuildUI()
    {
        if (canvasRoot != null)
        {
            return;
        }

        // 画布：全屏覆盖，压在所有 UI 之上
        canvasRoot = new GameObject("BossStartVideoCanvas");
        Canvas canvas = canvasRoot.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 30000;

        CanvasScaler scaler = canvasRoot.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ConstantPixelSize;

        canvasRoot.AddComponent<GraphicRaycaster>();

        // 黑色底：把画面之外全部盖成黑边
        GameObject bgGo = new GameObject("BlackBars", typeof(RectTransform));
        bgGo.transform.SetParent(canvasRoot.transform, false);

        Image bg = bgGo.AddComponent<Image>();
        bg.color = Color.black;
        bg.raycastTarget = true;

        RectTransform bgRect = bgGo.GetComponent<RectTransform>();
        bgRect.anchorMin = Vector2.zero;
        bgRect.anchorMax = Vector2.one;
        bgRect.offsetMin = Vector2.zero;
        bgRect.offsetMax = Vector2.zero;

        // 视频画面
        GameObject videoGo = new GameObject("VideoScreen", typeof(RectTransform));
        videoGo.transform.SetParent(canvasRoot.transform, false);

        RawImage raw = videoGo.AddComponent<RawImage>();
        raw.raycastTarget = false;
        videoRect = videoGo.GetComponent<RectTransform>();
        videoRect.anchorMin = new Vector2(0.5f, 0.5f);
        videoRect.anchorMax = new Vector2(0.5f, 0.5f);
        videoRect.pivot = new Vector2(0.5f, 0.5f);

        // 渲染纹理 + 播放器
        targetTexture = new RenderTexture(1920, 1080, 0, RenderTextureFormat.ARGB32);
        targetTexture.Create();

        player = canvasRoot.AddComponent<VideoPlayer>();
        player.playOnAwake = false;
        player.isLooping = false;
        player.source = VideoSource.VideoClip;
        player.clip = clip;
        player.renderMode = VideoRenderMode.RenderTexture;
        player.targetTexture = targetTexture;
        player.audioOutputMode = VideoAudioOutputMode.AudioSource;
        player.playbackSpeed = 1f;
        player.skipOnDrop = true;

        AudioSource audio = canvasRoot.AddComponent<AudioSource>();
        audio.playOnAwake = false;
        audio.volume = 1f;
        player.SetTargetAudioSource(0, audio);
        player.EnableAudioTrack(0, true);

        // 视频自带音轨偏小：同物体挂增益滤波把它推大（volume 上限是 1，推不上去）
        // 注意：AudioGainBoost 用的是 OnAudioFilterRead，Unity 规定"一个物体只能有一个 AudioSource
        // 走这个过滤器"，所以下面配乐必须放到**子物体**上，否则会报
        // "GameObject has multiple AudioSources..."，视频音频管线也会错乱（prepare 卡住）。
        AudioGainBoost boost = canvasRoot.AddComponent<AudioGainBoost>();
        boost.gain = Mathf.Clamp(videoAudioGain, 0.5f, 6f);
        boost.softClip = true;

        // 配乐：单独一个子物体，和视频同时起，压在视频音轨下面
        GameObject musicGo = new GameObject("IntroMusic");
        musicGo.transform.SetParent(canvasRoot.transform, false);

        musicSource = musicGo.AddComponent<AudioSource>();
        musicSource.clip = musicClip;
        musicSource.playOnAwake = false;
        musicSource.loop = false;
        musicSource.spatialBlend = 0f;
        musicSource.volume = Mathf.Clamp01(musicVolume);

        raw.texture = targetTexture;
        UpdateVideoLayout();
    }

    /// <summary>
    /// 强制 16:9：先按上下留出黑边，再按 16:9 塞进剩余空间；多出来的部分由黑色底盖住。
    /// 任何分辨率下都只会看到 16:9 的画面 + 黑边。
    /// </summary>
    private void UpdateVideoLayout()
    {
        if (videoRect == null)
        {
            return;
        }

        float screenW = Screen.width;
        float screenH = Screen.height;

        if (screenW <= 0f || screenH <= 0f)
        {
            return;
        }

        float padding = Mathf.Clamp01(letterboxPadding);
        float availableH = Mathf.Min(screenH * Mathf.Clamp01(maxHeightRatio), screenH) * (1f - 2f * padding);
        float availableW = screenW;
        float targetAspect = aspectWidth / Mathf.Max(0.0001f, aspectHeight);

        float w = availableW;
        float h = w / targetAspect;

        if (h > availableH)
        {
            h = availableH;
            w = h * targetAspect;
        }

        videoRect.sizeDelta = new Vector2(w, h);
        videoRect.anchoredPosition = Vector2.zero;
    }

    // ============================================================ 结束

    /// <summary>播放结束：清理画面并恢复逻辑</summary>
    public void Finish()
    {
        if (!playing)
        {
            return;
        }

        playing = false;
        started = false;

        if (player != null)
        {
            player.Stop();
            Destroy(player);
            player = null;
        }

        if (musicSource != null)
        {
            musicSource.Stop();
            musicSource = null;
        }

        if (canvasRoot != null)
        {
            Destroy(canvasRoot);
            canvasRoot = null;
        }

        videoRect = null;

        if (targetTexture != null)
        {
            targetTexture.Release();
            Destroy(targetTexture);
            targetTexture = null;
        }

        // 恢复所有被挂起的游戏逻辑 + timeScale
        ResumeAllLogic();

        // 视频结束：如果已经在 Boss 战里，把战斗 BGM 接上
        BossBattleAudio.ResumeAfterVideo();
    }

    private void OnDestroy()
    {
        if (instance == this)
        {
            instance = null;
        }

        if (playing)
        {
            ResumeAllLogic();
            BossBattleAudio.ResumeAfterVideo();   // 别让视频中途销毁把 BGM 一直压着
        }
    }
}