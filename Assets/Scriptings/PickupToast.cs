// PickupToast.cs —— 拾取碎片时的能力解锁弹窗。
//
// 用法：PickupToast.Show("已激活二段跳");        // 碎片一【共鸣之眼】
//       PickupToast.Show("已激活过去残影（鼠标右键释放）");  // 碎片二【刻度之心】
//
// 纯代码生成、常驻，不需要在场景里拖引用（和 UsePromptHud 一致）。
// 表现：屏幕中上方一块深色圆角面板 + 金色文字 + 底部金色亮线，
//       淡入 0.18 s → 停留 holdSeconds → 淡出 0.4 s，带一点弹出缩放。
//
// 为什么放在屏幕中上方而不是跟随物体：碎片拾取后物体就销毁了（PickupItem 直接 Destroy），
// 跟着物体走的话面板会立刻失去锚点；能力提示是全局事件，固定位置更清楚。

using UnityEngine;
using UnityEngine.UI;

public class PickupToast : MonoBehaviour
{
    private static PickupToast instance;

    [Header("表现")]
    [Tooltip("停留时间（秒）")]
    public float holdSeconds = 2.4f;
    [Tooltip("淡入时长")]
    public float fadeIn = 0.18f;
    [Tooltip("淡出时长")]
    public float fadeOut = 0.4f;
    [Tooltip("面板底部亮线颜色")]
    public Color accentColor = new Color(0.98f, 0.84f, 0.50f, 0.95f);

    private static readonly Color PanelColor = new Color(0.06f, 0.06f, 0.09f, 0.88f);
    private static readonly Color TextColor = new Color(0.99f, 0.90f, 0.66f, 1f);

    private RectTransform panel;
    private CanvasGroup group;
    private Text label;
    private Image accent;

    private float timer;
    private bool showing;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Boot()
    {
        if (instance != null) return;

        GameObject go = new GameObject("PickupToast");
        DontDestroyOnLoad(go);
        instance = go.AddComponent<PickupToast>();
    }

    /// <summary>弹一条能力解锁提示。没有实例/空文本时安全忽略。</summary>
    public static void Show(string text)
    {
        if (instance == null || string.IsNullOrEmpty(text)) return;
        instance.ShowInternal(text);
    }

    private void Awake()
    {
        BuildUI();
        HideNow();
    }

    private void ShowInternal(string text)
    {
        label.text = text;

        // 面板宽度跟着文字走（夹在 320~920 之间，太长也不会出屏）
        float w = Mathf.Clamp(label.preferredWidth + 120f, 320f, 920f);
        panel.sizeDelta = new Vector2(w, 92f);
        if (accent != null) accent.rectTransform.sizeDelta = new Vector2(w - 48f, 3f);

        timer = 0f;
        showing = true;
        group.alpha = 0f;
        panel.localScale = new Vector3(0.94f, 0.94f, 1f);
        panel.gameObject.SetActive(true);
    }

    private void Update()
    {
        if (!showing) return;

        timer += Time.unscaledDeltaTime;

        float alpha;
        if (timer < fadeIn) alpha = timer / fadeIn;
        else if (timer < fadeIn + holdSeconds) alpha = 1f;
        else alpha = 1f - Mathf.Clamp01((timer - fadeIn - holdSeconds) / fadeOut);

        group.alpha = Mathf.SmoothStep(0f, 1f, alpha);

        float pop = Mathf.Clamp01(timer / Mathf.Max(0.01f, fadeIn));
        float s = Mathf.Lerp(0.94f, 1f, Mathf.SmoothStep(0f, 1f, pop));
        panel.localScale = new Vector3(s, s, 1f);

        if (timer >= fadeIn + holdSeconds + fadeOut) HideNow();
    }

    private void HideNow()
    {
        showing = false;
        timer = 0f;
        if (group != null) group.alpha = 0f;
        if (panel != null && panel.gameObject.activeSelf) panel.gameObject.SetActive(false);
    }

    private void BuildUI()
    {
        GameObject canvasGo = new GameObject("Canvas");
        canvasGo.transform.SetParent(transform, false);

        Canvas canvas = canvasGo.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 530;                 // 在 E 提示(520) 之上
        canvasGo.AddComponent<CanvasScaler>();
        canvasGo.AddComponent<GraphicRaycaster>();

        GameObject panelGo = new GameObject("ToastPanel");
        panelGo.transform.SetParent(canvasGo.transform, false);

        panel = panelGo.AddComponent<RectTransform>();
        panel.anchorMin = new Vector2(0.5f, 0.72f);   // 屏幕中上方
        panel.anchorMax = new Vector2(0.5f, 0.72f);
        panel.pivot = new Vector2(0.5f, 0.5f);
        panel.sizeDelta = new Vector2(480f, 92f);
        panel.anchoredPosition = Vector2.zero;

        group = panelGo.AddComponent<CanvasGroup>();
        group.blocksRaycasts = false;
        group.interactable = false;

        Image bg = panelGo.AddComponent<Image>();
        bg.sprite = UiKit.RoundedRect();
        bg.type = Image.Type.Sliced;
        bg.color = PanelColor;
        bg.raycastTarget = false;

        // 底部金色亮线
        GameObject accentGo = new GameObject("Accent");
        accentGo.transform.SetParent(panelGo.transform, false);
        accent = accentGo.AddComponent<Image>();
        accent.sprite = UiKit.RoundedRect();
        accent.type = Image.Type.Sliced;
        accent.color = accentColor;
        accent.raycastTarget = false;

        RectTransform accentRt = accentGo.GetComponent<RectTransform>();
        accentRt.anchorMin = new Vector2(0.5f, 0f);
        accentRt.anchorMax = new Vector2(0.5f, 0f);
        accentRt.pivot = new Vector2(0.5f, 0f);
        accentRt.sizeDelta = new Vector2(432f, 3f);
        accentRt.anchoredPosition = new Vector2(0f, 14f);

        label = UiKit.Label(panelGo.transform, "Text", "", 30, TextColor, TextAnchor.MiddleCenter);
    }
}
