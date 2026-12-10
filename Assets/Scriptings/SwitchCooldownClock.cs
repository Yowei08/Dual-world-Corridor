// SwitchCooldownClock.cs —— 世界切换冷却的钟表 UI（界面右下角）。
//
// 口径（玩家怎么读）：
//   · CD 归零 → 指针指正上方（12 点）= 随时可切
//   · 刚切完 → CD = 2 秒，指针指正下方（6 点），随 CD 线性转回上方，2 秒走完一圈的一半
//
// 数据来源：只订阅 EventManage 的切换广播（WorldSwitchManage.UseEvent 成功切换时才发），
// **不读取也不修改 PlayerCenter** —— 那 2 秒在这里是自己计时的（cooldownSeconds，默认 2）。
// 所以就算以后 PlayerCenter 的规则改了，这块 UI 也只跟着 cooldownSeconds 走，互不影响。
//
// 纯代码生成、常驻，不需要在场景里拖引用（和 PlayerHud / UsePromptHud 一致）。

using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class SwitchCooldownClock : MonoBehaviour
{
    [Header("CD 规则")]
    [Tooltip("切换冷却（秒）。自己计时，不读 PlayerCenter")]
    public float cooldownSeconds = 2f;

    [Header("外观")]
    [Tooltip("表盘直径（像素）。内部刻度/指针/轴心都按这个直径等比缩放")]
    public float clockSize = 156f;
    [Tooltip("距屏幕右下角的边距（像素）")]
    public Vector2 margin = new Vector2(32f, 32f);

    private static readonly Color RimColor = new Color(0.05f, 0.06f, 0.08f, 0.85f);
    private static readonly Color FaceColor = new Color(0.14f, 0.15f, 0.18f, 0.94f);
    private static readonly Color TickColor = new Color(0.80f, 0.84f, 0.90f, 0.85f);
    private static readonly Color MajorTickColor = new Color(0.98f, 0.87f, 0.55f, 0.95f);
    private static readonly Color NeedleReady = new Color(0.98f, 0.85f, 0.45f, 1f);   // 可用：金
    private static readonly Color NeedleCooling = new Color(0.95f, 0.38f, 0.30f, 1f); // 冷却：红

    private static SwitchCooldownClock instance;

    private CanvasGroup group;
    private RectTransform needle;
    private Image needleImage;

    private float cd;
    private bool subscribed;

    /// <summary>剩余冷却（秒）。调试/自检用。</summary>
    public float Remaining { get { return cd; } }

    /// <summary>指针当前角度（0 = 指上，-180 = 指下）。调试/自检用。</summary>
    public float NeedleAngle
    {
        get { return needle == null ? 0f : Mathf.DeltaAngle(0f, needle.localEulerAngles.z); }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Boot()
    {
        if (instance != null) return;

        GameObject go = new GameObject("SwitchCooldownClock");
        DontDestroyOnLoad(go);
        instance = go.AddComponent<SwitchCooldownClock>();
    }

    private void Awake()
    {
        BuildUI();
        cd = 0f;                       // 开局就是可用状态：指针指上
        ApplyNeedle(0f);
    }

    private void Update()
    {
        EnsureSubscribed();

        // 开场页不显示（其余时候常显，冷却中也能看见指针在转）
        bool inStartup = SceneManager.GetActiveScene().name == "Startup";
        if (group != null) group.alpha = inStartup ? 0f : 1f;

        if (cd > 0f) cd = Mathf.Max(0f, cd - Time.deltaTime);

        float t = cooldownSeconds > 0.0001f ? Mathf.Clamp01(cd / cooldownSeconds) : 0f;
        ApplyNeedle(t);
    }

    /// <summary>成功切换世界时被 EventManage 回调（失败/被拒绝的切换不会走到这里）。</summary>
    private void OnWorldSwitched()
    {
        cd = Mathf.Max(0f, cooldownSeconds);
        ApplyNeedle(1f);               // 立刻指向正下方，然后每帧随 cd 递减转回上方
    }

    private void EnsureSubscribed()
    {
        if (subscribed) return;
        EventManage.Instance.AddSwitchEvent(OnWorldSwitched);
        subscribed = true;
    }

    private void OnDestroy()
    {
        if (subscribed) EventManage.Instance.RemoveSwitchEvent(OnWorldSwitched);
        if (instance == this) instance = null;
    }

    // ---------------- 指针 ----------------

    /// <summary>t：剩余比例 1 → 0。1 = 指下（刚切完），0 = 指上（可用）。</summary>
    private void ApplyNeedle(float t)
    {
        if (needle == null) return;

        // 负角度：从正下方经由右侧转回正上方（读起来像秒表回位）
        needle.localEulerAngles = new Vector3(0f, 0f, -180f * Mathf.Clamp01(t));

        if (needleImage != null)
        {
            needleImage.color = Color.Lerp(NeedleReady, NeedleCooling, Mathf.Clamp01(t));
        }
    }

    // ---------------- 建 UI ----------------

    private void BuildUI()
    {
        GameObject canvasGo = new GameObject("Canvas");
        canvasGo.transform.SetParent(transform, false);

        Canvas canvas = canvasGo.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 505;              // 血条 500 之上、E 提示 520 之下
        canvasGo.AddComponent<CanvasScaler>();
        canvasGo.AddComponent<GraphicRaycaster>();

        group = canvasGo.AddComponent<CanvasGroup>();
        group.blocksRaycasts = false;
        group.interactable = false;

        GameObject rootGo = new GameObject("Clock");
        rootGo.transform.SetParent(canvasGo.transform, false);

        RectTransform rootRt = rootGo.AddComponent<RectTransform>();
        rootRt.anchorMin = new Vector2(1f, 0f);          // 右下角
        rootRt.anchorMax = new Vector2(1f, 0f);
        rootRt.pivot = new Vector2(1f, 0f);
        rootRt.sizeDelta = new Vector2(clockSize, clockSize);
        rootRt.anchoredPosition = new Vector2(-margin.x, margin.y);

        // 所有小尺寸都按表盘直径等比换算（以 96 px 的设计值为基准），
        // 这样只改 clockSize 就能整体放大，刻度不会显得太细。
        float u = clockSize / 96f;

        // 外圈（深色底盘，做出表壳的厚度感）
        AddCircle(rootGo.transform, "Rim", clockSize, RimColor);

        // 表盘
        AddCircle(rootGo.transform, "Face", clockSize - 8f * u, FaceColor);

        // 12 个刻度：0 = 12 点，每 30°
        float tickRadius = clockSize * 0.40f;
        Vector2 majorSize = new Vector2(3.5f * u, 13f * u);
        Vector2 minorSize = new Vector2(2f * u, 8f * u);

        for (int i = 0; i < 12; i++)
        {
            bool major = (i % 3) == 0;                    // 12 / 3 / 6 / 9 点加粗加长
            float ang = i * 30f;
            float rad = ang * Mathf.Deg2Rad;

            GameObject tickGo = new GameObject("Tick" + i);
            tickGo.transform.SetParent(rootGo.transform, false);

            Image tick = tickGo.AddComponent<Image>();
            tick.sprite = UiKit.RoundedRect();
            tick.type = Image.Type.Sliced;
            tick.color = major ? MajorTickColor : TickColor;
            tick.raycastTarget = false;

            RectTransform tr = tickGo.GetComponent<RectTransform>();
            tr.anchorMin = new Vector2(0.5f, 0.5f);
            tr.anchorMax = new Vector2(0.5f, 0.5f);
            tr.pivot = new Vector2(0.5f, 0.5f);
            tr.sizeDelta = major ? majorSize : minorSize;
            tr.anchoredPosition = new Vector2(Mathf.Sin(rad) * tickRadius, Mathf.Cos(rad) * tickRadius);
            tr.localEulerAngles = new Vector3(0f, 0f, -ang);      // 让刻度沿半径方向
        }

        // 指针：pivot 放在底端，锚到表盘中心 → 旋转它等于绕表心转
        GameObject needleGo = new GameObject("Needle");
        needleGo.transform.SetParent(rootGo.transform, false);

        needleImage = needleGo.AddComponent<Image>();
        needleImage.sprite = UiKit.RoundedRect();
        needleImage.type = Image.Type.Sliced;
        needleImage.color = NeedleReady;
        needleImage.raycastTarget = false;

        needle = needleGo.GetComponent<RectTransform>();
        needle.anchorMin = new Vector2(0.5f, 0.5f);
        needle.anchorMax = new Vector2(0.5f, 0.5f);
        needle.pivot = new Vector2(0.5f, 0f);                     // 底端 = 表心
        needle.sizeDelta = new Vector2(5f * u, clockSize * 0.34f);
        needle.anchoredPosition = Vector2.zero;

        // 轴心盖帽
        AddCircle(rootGo.transform, "Hub", 14f * u, new Color(0.92f, 0.90f, 0.84f, 1f));
    }

    private static Image AddCircle(Transform parent, string name, float diameter, Color color)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);

        Image img = go.AddComponent<Image>();
        img.sprite = UiKit.Circle();
        img.color = color;
        img.raycastTarget = false;

        RectTransform rt = go.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(0.5f, 0.5f);
        rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = new Vector2(diameter, diameter);
        rt.anchoredPosition = Vector2.zero;

        return img;
    }
}
