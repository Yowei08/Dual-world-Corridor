// UiResolutionAdapter.cs
// 统一的 UI 分辨率适配器：让所有 uGUI 界面在任何分辨率下都按同一基准等比缩放，
// 并且把缩放夹在 [minScale, maxScale] 之间，避免"4K 上小到看不清 / 小窗口时挤爆屏幕"。
//
// 为什么需要它：
//   本项目大量 Canvas 是代码里 new 出来的，只 AddComponent<CanvasScaler>()，
//   默认是 ConstantPixelSize + scaleFactor 1 —— 完全不随分辨率变。同一套像素尺寸在
//   1920×1080 刚好，在 3840×2160 就只剩一半大，在 1280×720 又会溢出。
//
// 设计要点：
//   · 零接线：RuntimeInitializeOnLoadMethod 自动建一个 DontDestroyOnLoad 宿主；
//     每次场景加载 + 每 rescanInterval 秒兜底重扫，能接住"运行时才创建"的 HUD。
//   · 只处理根 Canvas 且 renderMode != WorldSpace；嵌套 Canvas 强制 1 倍（缩放由根 Canvas 统一给），
//     避免双重缩放。
//   · 已有自己缩放配置的 Canvas（例如转场特效用了 ScaleWithScreenSize）默认尊重不动；
//     想统一接管就把 respectExistingScalers 关掉。
//   · 缩放比例自己算（对数插值，等价于 Unity 的 MatchWidthOrHeight 0.5）——
//     好处是能精确夹上下限；Unity 的 ScaleWithScreenSize 没有上下限，超宽屏/超小窗口会失控。
//   · 分辨率变化时只在变化的那一帧重算，平时零开销。

using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

[DisallowMultipleComponent]
public class UiResolutionAdapter : MonoBehaviour
{
    [Header("基准分辨率（UI 按这个尺寸设计）")]
    public Vector2 referenceResolution = new Vector2(1920f, 1080f);

    [Header("缩放策略")]
    [Tooltip("0 = 完全按宽度缩放，1 = 完全按高度缩放，0.5 = 折中（推荐）")]
    [Range(0f, 1f)] public float matchWidthOrHeight = 0.5f;

    [Header("缩放上下限")]
    [Tooltip("超小窗口时的最小缩放，避免 UI 缩成一团")]
    public float minScale = 0.6f;

    [Tooltip("4K / 超宽屏时的最大缩放，避免 UI 撑爆")]
    public float maxScale = 2.5f;

    [Header("整体倍率")]
    [Tooltip("玩家可调的无障碍倍率，乘在计算出来的缩放上（1 = 不额外放大）")]
    [Range(0.5f, 1.5f)] public float userScale = 1f;

    [Header("行为")]
    [Tooltip("尊重已经配置过的 Canvas（ScaleWithScreenSize 等），不去覆盖")]
    public bool respectExistingScalers = true;

    [Tooltip("兜底重扫间隔（秒），用来接住运行时新建的 Canvas；<=0 表示不重扫")]
    public float rescanInterval = 1f;

    // ---------------- 运行时宿主 ----------------

    private static UiResolutionAdapter instance;

    /// <summary>
    /// 全局实例。做成"自愈"的：项目里允许关闭域重载 / 边玩边编译，
    /// 那种情况下静态字段会被清空但场景里的对象还活着，所以拿不到就现查一次。
    /// </summary>
    public static UiResolutionAdapter Instance
    {
        get
        {
            if (instance != null) return instance;
            instance = Object.FindFirstObjectByType<UiResolutionAdapter>(FindObjectsInactive.Include);
            return instance;
        }
        private set { instance = value; }
    }

    /// <summary>当前实际生效的缩放（调试/自检用）。</summary>
    public float CurrentScale { get; private set; }

    private int lastWidth;
    private int lastHeight;
    private float nextScanTime;
    private readonly List<Canvas> buffer = new List<Canvas>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        // 每次进入 Play / 域重载后清一次，避免拿到上一次会话的僵尸引用
        instance = null;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Boot()
    {
        EnsureHost();
    }

    /// <summary>确保场景里有一个适配器（没有就建一个常驻的）。</summary>
    public static UiResolutionAdapter EnsureHost()
    {
        UiResolutionAdapter found = Instance;
        if (found != null) return found;

        GameObject go = new GameObject("[UiResolutionAdapter]");
        Object.DontDestroyOnLoad(go);
        instance = go.AddComponent<UiResolutionAdapter>();
        return instance;
    }

    private void Awake()
    {
        // 已经有别的实例在管，就把自己撤掉（Instance 自愈，不会拿着僵尸引用误判）
        UiResolutionAdapter existing = Instance;
        if (existing != null && existing != this)
        {
            Destroy(gameObject);
            return;
        }

        instance = this;
        if (transform.parent == null) DontDestroyOnLoad(gameObject);

        lastWidth = Screen.width;
        lastHeight = Screen.height;
        ApplyAll();
    }

    private void OnEnable()
    {
        // 域重载后 Awake 不会再跑，但 OnEnable 会；这里补一次，保证 Instance 一定指回活着的对象
        if (instance == null) instance = this;

        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private void OnDisable()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
    }

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        // 新场景里的 Canvas 可能还没 Awake 完，下一帧再扫一次最稳
        if (Instance != null) Instance.nextScanTime = 0f;
    }

    private void Update()
    {
        // 分辨率/窗口大小变了 → 立刻重算
        if (Screen.width != lastWidth || Screen.height != lastHeight)
        {
            lastWidth = Screen.width;
            lastHeight = Screen.height;
            ApplyAll();
            return;
        }

        // 兜底：接住运行时才创建的 Canvas
        if (rescanInterval > 0f && Time.unscaledTime >= nextScanTime)
        {
            nextScanTime = Time.unscaledTime + rescanInterval;
            ApplyAll();
        }
    }

    /// <summary>立刻重算并套用到所有 Canvas（改了参数可以直接调）。</summary>
    public void Refresh()
    {
        lastWidth = Screen.width;
        lastHeight = Screen.height;
        ApplyAll();
    }

    [ContextMenu("立即重新适配")]
    private void RefreshFromMenu() { Refresh(); }

    private void ApplyAll()
    {
        CurrentScale = ComputeScale(Screen.width, Screen.height);

        buffer.Clear();
        buffer.AddRange(Object.FindObjectsByType<Canvas>(FindObjectsInactive.Include, FindObjectsSortMode.None));

        int applied = 0, skipped = 0, added = 0;
        for (int i = 0; i < buffer.Count; i++)
        {
            Canvas canvas = buffer[i];
            if (canvas == null) continue;
            if (canvas.renderMode == RenderMode.WorldSpace) continue;   // 世界空间名牌不归这里管

            CanvasScaler scaler = canvas.GetComponent<CanvasScaler>();
            if (scaler == null)
            {
                // 有些 Canvas（队友的 PauseMenu / PlayerHud / Act1Hud）压根没挂 CanvasScaler，
                // 没有它 Canvas 永远是 1 倍。这里补一个，运行时补的不会污染场景。
                if (!canvas.isRootCanvas) continue;
                scaler = canvas.gameObject.AddComponent<CanvasScaler>();
                added++;
            }

            if (TryApply(canvas, scaler)) applied++; else skipped++;
        }
        buffer.Clear();

        Debug.Log("[UiResolution] " + Screen.width + "×" + Screen.height
            + " → scale=" + CurrentScale.ToString("F3")
            + "（接管 " + applied + " 个 Canvas，新补 scaler " + added + " 个，尊重原配置跳过 " + skipped + " 个）");
    }

    private bool TryApply(Canvas canvas, CanvasScaler scaler)
    {
        if (canvas == null || scaler == null) return false;

        if (!canvas.isRootCanvas)
        {
            // 嵌套 Canvas 的缩放由根 Canvas 统一给，自己必须保持 1 倍
            if (scaler.uiScaleMode != CanvasScaler.ScaleMode.ConstantPixelSize || !Mathf.Approximately(scaler.scaleFactor, 1f))
            {
                scaler.uiScaleMode = CanvasScaler.ScaleMode.ConstantPixelSize;
                scaler.scaleFactor = 1f;
            }
            return false;
        }

        // 人家已经自己配过缩放（例如转场特效），别覆盖
        if (respectExistingScalers && scaler.uiScaleMode != CanvasScaler.ScaleMode.ConstantPixelSize) return false;

        scaler.uiScaleMode = CanvasScaler.ScaleMode.ConstantPixelSize;
        scaler.scaleFactor = CurrentScale;
        scaler.referencePixelsPerUnit = 100f;

        // 像素对齐会让细线/圆角在高缩放下丢失，统一关掉
        canvas.pixelPerfect = false;
        return true;
    }

    // ---------------- 缩放计算 ----------------

    /// <summary>按当前设置算某个分辨率下的缩放。</summary>
    public float ComputeScale(int width, int height)
    {
        return ComputeScale(width, height, referenceResolution, matchWidthOrHeight, minScale, maxScale, userScale);
    }

    /// <summary>
    /// 纯函数版（自检/预览用，不依赖实例）。
    /// 对数插值：等价于 Unity CanvasScaler 的 MatchWidthOrHeight，但结果可以夹在 [minScale, maxScale]。
    /// </summary>
    public static float ComputeScale(int width, int height, Vector2 reference,
        float match, float minScale, float maxScale, float userScale)
    {
        if (width <= 0 || height <= 0) return 1f;
        if (reference.x <= 1f || reference.y <= 1f) return 1f;

        float logW = Mathf.Log((float)width / reference.x, 2f);
        float logH = Mathf.Log((float)height / reference.y, 2f);
        float logAvg = Mathf.Lerp(logW, logH, Mathf.Clamp01(match));

        float scale = Mathf.Pow(2f, logAvg) * Mathf.Max(0.01f, userScale);
        float lo = Mathf.Min(minScale, maxScale);
        float hi = Mathf.Max(minScale, maxScale);
        return Mathf.Clamp(scale, lo, hi);
    }
}
