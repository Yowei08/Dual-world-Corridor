// GameFinish.cs
// 通关终点（最后一枚碎片）：玩家靠近按 E 拾取 → 全屏播终局视频 GameLast → 播完自动回 Startup 界面。
//
// 用法：挂在 3D / 2D 两份「最后碎片」上，挂同一个组件即可。
//   提示属于哪个世界：基类 promptWorld = Auto 会按提示点 z 自动判（z>100 算 2D），
//   所以 3D 那份只在 3D 出 E，2D 那份只在 2D 出 E，不用手动配。
//
// 与 BossStartVideo 的相同套路：暂停全部逻辑 → 16:9 黑边全屏 → 视频自带音轨（可增益放大）→ 收尾跳场景。
// 区别：这里的视频放完不是恢复逻辑，而是直接 LoadScene(startupScene)。

using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnityEngine.Video;

[DisallowMultipleComponent]
public class GameFinish : CanBeUseBehaviour
{
    [Header("交互")]
    [Tooltip("留空自动找当前世界的玩家（Player3D / Player2D）")]
    public Transform player;

    [Tooltip("走近多远能按 E")]
    public float radius = 3.5f;

    [Header("终局视频")]
    [Tooltip("Resources 下的视频路径（不带扩展名）")]
    public string videoPath = "GameLast/GameLast";

    [Tooltip("视频音轨放大倍数：1 = 原样，4.0 ≈ +12dB（带软削波，不会炸）")]
    [Range(0.5f, 6f)]
    public float videoAudioGain = 4f;

    [Tooltip("强制观看比例")]
    public float aspectWidth = 16f;
    public float aspectHeight = 9f;

    [Tooltip("上下额外黑边（占屏幕高度比例）")]
    [Range(0f, 0.3f)]
    public float letterboxPadding = 0.06f;

    [Header("结束")]
    [Tooltip("播完回哪个场景")]
    public string startupScene = "Startup";

    [Tooltip("视频播完后黑屏停留多久再切场景（秒）")]
    public float blackHoldSeconds = 0.8f;

    // ---------------- 状态 ----------------

    /// <summary>本碎片是否已经被拾取（拾取后不再出 E）</summary>
    public bool Finished { get; private set; }

    /// <summary>整局终局流程是否正在跑（静态：防止 3D/2D 两份同时触发）</summary>
    private static bool running;

    /// <summary>
    /// 终局是否正在进行（静态）。别的 HUD（例如 ChronoStory 画在屏幕底部的交互提示条）
    /// 读它来在动画播放期间闭嘴 —— 只影响"是否画提示"，不参与任何玩法逻辑。
    /// </summary>
    public static bool EndingActive { get; private set; }

    private Transform player3D;
    private Transform player2D;

    // ---- 播放期 ----
    private GameObject canvasRoot;
    private RectTransform videoRect;
    private VideoPlayer videoPlayer;
    private RenderTexture renderTarget;
    private float savedTimeScale = 1f;
    private bool musicSilenced;
    private readonly List<Behaviour> suspended = new List<Behaviour>();

    // ---------------- CanBeUse ----------------

    public override bool CanUse
    {
        get { return !Finished && !running; }
    }

    public override float UseRange
    {
        get { return Mathf.Max(0.5f, radius); }
    }

    /// <summary>
    /// 距离改成量"到物体可见包围盒的最近点"。
    /// 基类默认拿 UseAnchor（提示点，在物体**顶部**）量距离：这份碎片是个 4m 高的展台，
    /// 站在旁边 2.5m 处实测也能算出 4.06m，永远进不了交互范围。提示点仍留在顶部（E 徽章位置对）。
    /// </summary>
    public override float DistanceTo(Vector3 worldPoint)
    {
        Bounds b;
        if (TryGetBounds(out b))
        {
            return Vector3.Distance(worldPoint, b.ClosestPoint(worldPoint));
        }

        return Vector3.Distance(worldPoint, transform.position);
    }

    private void Start()
    {
        // 每次进场景都重置一次（不然重开一局会一直被上一次的终局流程挡住）
        running = false;

        if (player == null)
        {
            ResolvePlayer();
        }
    }

    private void Update()
    {
        if (Finished || running)
        {
            return;
        }

        Transform p = ResolvePlayer();
        if (p == null)
        {
            return;
        }

        if (DistanceTo(p.position) > UseRange)
        {
            return;
        }

        if (MechanismInput.InteractDown)
        {
            BeginFinish();
        }
    }

    /// <summary>找当前世界的玩家（3D 拿 Player3D，2D 拿 Player2D）</summary>
    private Transform ResolvePlayer()
    {
        bool is3D = true;

        if (WorldSwitchManage.Instance != null)
        {
            is3D = WorldSwitchManage.Instance.nowWorld;
        }

        if (is3D)
        {
            if (player3D == null)
            {
                GameObject go = GameObject.Find("Player3D");
                if (go != null) player3D = go.transform;
            }
            return player3D != null ? player3D : player;
        }

        if (player2D == null)
        {
            GameObject go = GameObject.Find("Player2D");
            if (go != null) player2D = go.transform;
        }
        return player2D != null ? player2D : player;
    }

    // ---------------- 终局流程 ----------------

    /// <summary>拾取并进入终局（也允许外部/调试直接调）</summary>
    public void BeginFinish()
    {
        if (Finished || running)
        {
            return;
        }

        Finished = true;
        running = true;
        EndingActive = true;

        Debug.Log("[GameFinish] 拾取最后一枚碎片 → 播放终局视频: Resources/" + videoPath);

        StartCoroutine(EndingRoutine());
    }

    private IEnumerator EndingRoutine()
    {
        VideoClip clip = Resources.Load<VideoClip>(videoPath);

        if (clip == null)
        {
            Debug.LogWarning("[GameFinish] 找不到终局视频 Resources/" + videoPath + "，直接回 " + startupScene);
            yield return new WaitForSecondsRealtime(blackHoldSeconds);
            LoadStartup();
            yield break;
        }

        PauseAllLogic();
        BuildUI(clip);

        videoPlayer.Prepare();

        float wait = 0f;

        // 冷启动解码可能要好几秒（BossReady 实测会超过 5s），给到 20s
        while (!videoPlayer.isPrepared && wait < 20f)
        {
            wait += Time.unscaledDeltaTime;
            yield return null;
        }

        if (!videoPlayer.isPrepared)
        {
            Debug.LogWarning("[GameFinish] 终局视频准备超时（>20s），直接回 " + startupScene);
            Cleanup();
            yield return new WaitForSecondsRealtime(blackHoldSeconds);
            LoadStartup();
            yield break;
        }

        videoPlayer.Play();

        // 等它播完。注意不能用"isPlaying 变 false 就算结束"这种写法：
        // 刚 Play() 时播放器还在缓冲（isPlaying 仍是 false），会立刻误判成结束、把视频砍掉。
        // 所以要先确认"真的开始播过"（sawPlaying），再对停播留 0.5s 确认窗口。
        float played = 0f;
        float stalledFor = 0f;
        bool sawPlaying = false;
        float limit = (float)clip.length + 8f;   // 兜底上限

        while (played < limit)
        {
            float dt = Time.unscaledDeltaTime;
            played += dt;

            if (videoPlayer.isPlaying)
            {
                sawPlaying = true;
                stalledFor = 0f;
            }
            else if (sawPlaying)
            {
                stalledFor += dt;
            }

            // ① 播到结尾
            if (sawPlaying && videoPlayer.time >= (float)clip.length - 0.15f)
            {
                break;
            }

            // ② 已经开始播过、且停播超过 0.5s → 真的结束（或出错）
            if (stalledFor > 0.5f)
            {
                break;
            }

            yield return null;
        }

        Debug.Log("[GameFinish] 终局视频结束：播放 " + played.ToString("F2") + "s / 视频 "
            + ((float)clip.length).ToString("F2") + "s，画面时间 " + videoPlayer.time.ToString("F2") + "s");

        if (played >= limit)
        {
            Debug.LogWarning("[GameFinish] 终局视频播放超过上限，强制结束");
        }

        Cleanup();

        // 黑屏停一下再切场景，避免最后一个画面被硬切
        yield return new WaitForSecondsRealtime(Mathf.Max(0f, blackHoldSeconds));

        LoadStartup();
    }

    private void LoadStartup()
    {
        Time.timeScale = 1f;

        if (string.IsNullOrEmpty(startupScene))
        {
            Debug.LogWarning("[GameFinish] startupScene 没填，返回不回去");
            return;
        }

        Debug.Log("[GameFinish] 终局结束 → 返回 " + startupScene);
        SceneManager.LoadScene(startupScene);
    }

    // ---------------- 暂停 / 恢复 ----------------

    private void PauseAllLogic()
    {
        savedTimeScale = Time.timeScale;
        Time.timeScale = 0f;

        // 和 Boss 入场视频一个口径：视频期间所有背景音乐让位给视频自带音轨
        SilenceMusic();

        suspended.Clear();
        Suspend<PlayerController2D>();
        Suspend<PlayerController3D>();
        Suspend<PlayerAttack>();
        Suspend<PlayerHealth>();
        Suspend<InputCenter>();
    }

    // ---------------- 背景音乐 ----------------

    /// <summary>
    /// 压掉所有背景音乐（Boss 战那套 + 场景 BGM），让终局视频的音轨独占。
    /// 与 BossStartVideo 用的是同一对接口：BossBattleAudio.SuspendForVideo / BackgroundMusic.Suppress。
    /// </summary>
    private void SilenceMusic()
    {
        if (musicSilenced)
        {
            return;
        }

        musicSilenced = true;

        BossBattleAudio.SuspendForVideo();   // 停 Boss 战 BGM / 伴奏 / 环境音
        BackgroundMusic.Suppress(true);      // 场景 BGM 直接压死（不只是淡出）

        Debug.Log("[GameFinish] 终局视频开始：已暂停全部背景音乐");
    }

    /// <summary>恢复背景音乐（正常流程用不到——播完就切场景了；中途销毁时兜底）</summary>
    private void RestoreMusic()
    {
        if (!musicSilenced)
        {
            return;
        }

        musicSilenced = false;

        BackgroundMusic.Suppress(false);
        BossBattleAudio.ResumeAfterVideo();
    }

    private void Suspend<T>() where T : Behaviour
    {
        T[] found = Object.FindObjectsByType<T>(FindObjectsInactive.Include, FindObjectsSortMode.None);

        for (int i = 0; i < found.Length; i++)
        {
            T behaviour = found[i];

            if (behaviour == null || !behaviour.enabled) continue;
            if (behaviour is GameFinish) continue;

            suspended.Add(behaviour);
            behaviour.enabled = false;
        }
    }

    private void ResumeAllLogic()
    {
        for (int i = 0; i < suspended.Count; i++)
        {
            if (suspended[i] != null) suspended[i].enabled = true;
        }

        suspended.Clear();
        Time.timeScale = savedTimeScale <= 0f ? 1f : savedTimeScale;
    }

    // ---------------- 视频画面 ----------------

    private void BuildUI(VideoClip clip)
    {
        canvasRoot = new GameObject("GameFinishCanvas");

        Canvas canvas = canvasRoot.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 31000;

        CanvasScaler scaler = canvasRoot.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ConstantPixelSize;

        canvasRoot.AddComponent<GraphicRaycaster>();

        // 黑底：画面之外全黑
        GameObject bgGo = new GameObject("BlackBars", typeof(RectTransform));
        bgGo.transform.SetParent(canvasRoot.transform, false);
        Image bg = bgGo.AddComponent<Image>();
        bg.color = Color.black;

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

        renderTarget = new RenderTexture(1920, 1080, 0, RenderTextureFormat.ARGB32);
        renderTarget.Create();

        videoPlayer = canvasRoot.AddComponent<VideoPlayer>();
        videoPlayer.playOnAwake = false;
        videoPlayer.isLooping = false;
        videoPlayer.source = VideoSource.VideoClip;
        videoPlayer.clip = clip;
        videoPlayer.renderMode = VideoRenderMode.RenderTexture;
        videoPlayer.targetTexture = renderTarget;
        videoPlayer.audioOutputMode = VideoAudioOutputMode.AudioSource;
        videoPlayer.playbackSpeed = 1f;
        videoPlayer.skipOnDrop = true;

        AudioSource audio = canvasRoot.AddComponent<AudioSource>();
        audio.playOnAwake = false;
        audio.volume = 1f;
        videoPlayer.SetTargetAudioSource(0, audio);
        videoPlayer.EnableAudioTrack(0, true);

        // 视频自带音轨偏小就推一把（注意：这个物体上只能有这一个 AudioSource，
        // 多一个会让 OnAudioFilterRead 报 "multiple AudioSources"，所以不在这里加别的音源）
        AudioGainBoost boost = canvasRoot.AddComponent<AudioGainBoost>();
        boost.gain = Mathf.Clamp(videoAudioGain, 0.5f, 6f);
        boost.softClip = true;

        raw.texture = renderTarget;
        UpdateVideoLayout();
    }

    private void UpdateVideoLayout()
    {
        if (videoRect == null) return;

        float screenW = Screen.width;
        float screenH = Screen.height;

        if (screenW <= 0f || screenH <= 0f) return;

        float padding = Mathf.Clamp01(letterboxPadding);
        float availableH = screenH * (1f - 2f * padding);
        float targetAspect = aspectWidth / Mathf.Max(0.0001f, aspectHeight);

        float w = screenW;
        float h = w / targetAspect;

        if (h > availableH)
        {
            h = availableH;
            w = h * targetAspect;
        }

        videoRect.sizeDelta = new Vector2(w, h);
        videoRect.anchoredPosition = Vector2.zero;
    }

    private void Cleanup()
    {
        if (videoPlayer != null)
        {
            videoPlayer.Stop();
            Destroy(videoPlayer);
            videoPlayer = null;
        }

        if (canvasRoot != null)
        {
            Destroy(canvasRoot);
            canvasRoot = null;
        }

        videoRect = null;

        if (renderTarget != null)
        {
            renderTarget.Release();
            Destroy(renderTarget);
            renderTarget = null;
        }
    }

    private void OnDestroy()
    {
        EndingActive = false;
        RestoreMusic();

        // 中途被销毁（切场景/退出）时别把 timeScale 留在 0
        if (running && Time.timeScale <= 0f)
        {
            ResumeAllLogic();
        }
    }
}
