using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;

/// <summary>
/// 左上角玩家 HUD：按世界切换两套皮肤（3D 现在=冷色 / 2D 过去=暖色），血量实时同步。
/// 实现方式：空血图铺底 + 满血水晶叠在上面，掉血时隐藏对应水晶，露出空电池。
/// 纯代码生成、自动创建并常驻，不需要在场景里拖任何引用。
/// </summary>
public class PlayerHud : MonoBehaviour
{
    private static PlayerHud instance;

    // 皮肤图都是 1024×1024
    private const float SrcSize = 1024f;
    // 裁水晶时内缩的像素（和裁图脚本保持一致）
    private const float Inset = 3f;

    // 冷色（3D 现在）三段电池原始包围盒：x0, y0, x1, y1（图片顶部为 y=0）
    private static readonly float[,] ColdSegments =
    {
        { 596f, 372f, 685f, 562f },
        { 714f, 368f, 804f, 581f },
        { 835f, 362f, 923f, 560f }
    };

    // 暖色（2D 过去）三段电池原始包围盒
    private static readonly float[,] WarmSegments =
    {
        { 513f, 358f, 662f, 603f },
        { 663f, 358f, 812f, 603f },
        { 813f, 358f, 962f, 603f }
    };

    [Tooltip("HUD 显示宽度（像素），按图片正方形比例")]
    [SerializeField] private float displayWidth = 400f;

    [Header("HP 数字（运行时叠加，原图里的 3/3 已经用 Tools/ArtGen/make_hud_nohp.py 擦掉）")]
    [Tooltip("数字中心相对 HUD 左上角的位置（按 displayWidth = 400 时的像素）")]
    [SerializeField] private Vector2 hpTextOffset = new Vector2(281.5f, -91.6f);

    [Tooltip("字号（按 displayWidth = 400 时）")]
    [SerializeField] private float hpFontSize = 34f;

    [Tooltip("冷色（3D）数字颜色，取自原图灰字")]
    [SerializeField] private Color coldHpColor = new Color(0.42f, 0.43f, 0.44f, 1f);

    [Tooltip("暖色（2D）数字颜色，取自原图金字")]
    [SerializeField] private Color warmHpColor = new Color(0.88f, 0.71f, 0.47f, 1f);

    private GameObject coldRoot;
    private GameObject warmRoot;
    private Image[] coldSegs;
    private Image[] warmSegs;
    private Text coldHpText;
    private Text warmHpText;
    private GameObject canvasRoot;

    // 数字只在数值变化时重刷，避免每帧拼字符串
    private int lastHp = int.MinValue;
    private int lastMax = int.MinValue;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void AutoCreate()
    {
        if (instance != null)
        {
            return;
        }

        GameObject go = new GameObject("PlayerHud");
        DontDestroyOnLoad(go);
        instance = go.AddComponent<PlayerHud>();
    }

    private void Awake()
    {
        BuildUI();

        // Startup 场景直接隐藏，避免创建后第一帧闪现
        if (SceneManager.GetActiveScene().name == "Startup")
        {
            canvasRoot.SetActive(false);
        }
    }

    private void Update()
    {
        if (coldRoot == null || canvasRoot == null)
        {
            return;
        }

        // 只在游戏场景（2D/3D）显示血条，Startup 场景隐藏
        bool inStartup = SceneManager.GetActiveScene().name == "Startup";

        if (canvasRoot.activeSelf == inStartup)
        {
            canvasRoot.SetActive(!inStartup);
        }

        if (inStartup)
        {
            return;
        }

        // 世界切换：3D（现在）= 冷色，2D（过去）= 暖色
        bool is3D = WorldSwitchManage.Instance.nowWorld;

        if (coldRoot.activeSelf != is3D)
        {
            coldRoot.SetActive(is3D);
        }

        if (warmRoot.activeSelf != !is3D)
        {
            warmRoot.SetActive(!is3D);
        }

        // 血量同步：两套皮肤共用同一个 PlayerHealth 血量
        int hp = PlayerHealth.CurrentHealth;
        ApplySegments(coldSegs, hp);
        ApplySegments(warmSegs, hp);

        // 数字实时同步（原图里的 "HP 3/3" 是画死的，这里改成运行时文字）
        int max = PlayerHealth.MaxHealth;

        if (hp != lastHp || max != lastMax)
        {
            lastHp = hp;
            lastMax = max;

            string label = "HP " + hp + "/" + max;

            if (coldHpText != null) coldHpText.text = label;
            if (warmHpText != null) warmHpText.text = label;
        }
    }

    /// <summary>血量够哪几格就显示哪几格的水晶，剩下的露出底部空电池。</summary>
    private void ApplySegments(Image[] segs, int hp)
    {
        if (segs == null)
        {
            return;
        }

        for (int j = 0; j < segs.Length; j++)
        {
            bool full = j < hp;

            if (segs[j].gameObject.activeSelf != full)
            {
                segs[j].gameObject.SetActive(full);
            }
        }
    }

    private void BuildUI()
    {
        GameObject canvasGo = new GameObject("Canvas");
        canvasGo.transform.SetParent(transform, false);
        canvasRoot = canvasGo;
        Canvas canvas = canvasGo.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 500;

        coldRoot = BuildHud(canvas.transform, "Cold",
            "UI/PlayerHudColdEmpty", "UI/PlayerHudColdSeg", ColdSegments, coldHpColor, out coldSegs, out coldHpText);

        warmRoot = BuildHud(canvas.transform, "Warm",
            "UI/PlayerHudWarmEmpty", "UI/PlayerHudWarmSeg", WarmSegments, warmHpColor, out warmSegs, out warmHpText);

        coldRoot.SetActive(true);
        warmRoot.SetActive(false);
    }

    private GameObject BuildHud(Transform parent, string name, string emptyPath, string segPrefix,
        float[,] segments, Color hpColor, out Image[] segs, out Text hpText)
    {
        // 容器：锚在屏幕左上角
        GameObject root = new GameObject(name);
        root.transform.SetParent(parent, false);
        RectTransform rootRt = root.AddComponent<RectTransform>();
        rootRt.anchorMin = new Vector2(0f, 1f);
        rootRt.anchorMax = new Vector2(0f, 1f);
        rootRt.pivot = new Vector2(0f, 1f);
        rootRt.sizeDelta = new Vector2(displayWidth, displayWidth);
        rootRt.anchoredPosition = new Vector2(16f, -16f);

        // 空血皮肤（铺底）—— 优先用擦掉烤死数字的版本
        Sprite empty = Resources.Load<Sprite>(emptyPath + "_NoHP");
        if (empty == null)
        {
            empty = Resources.Load<Sprite>(emptyPath);
            Debug.LogWarning("[PlayerHud] 缺少 " + emptyPath + "_NoHP（跑 Tools/ArtGen/make_hud_nohp.py 生成），"
                + "先用原图；原图上烤死的 HP 数字会和动态数字叠在一起");
        }

        if (empty == null)
        {
            Debug.LogWarning("[PlayerHud] 找不到 " + emptyPath + "（需导入为 Sprite）");
        }

        Image bg = root.AddComponent<Image>();
        bg.sprite = empty;
        bg.raycastTarget = false;

        // 三段满血水晶（叠在对应电池格上）
        float scale = displayWidth / SrcSize;
        segs = new Image[segments.GetLength(0)];

        for (int j = 0; j < segs.Length; j++)
        {
            GameObject segGo = new GameObject("Seg_" + j);
            segGo.transform.SetParent(root.transform, false);

            Image seg = segGo.AddComponent<Image>();
            seg.sprite = Resources.Load<Sprite>(segPrefix + j);
            seg.raycastTarget = false;

            RectTransform rt = segGo.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);

            float x0 = (segments[j, 0] + Inset) * scale;
            float y0 = (segments[j, 1] + Inset) * scale;
            float w = (segments[j, 2] - segments[j, 0] - Inset * 2f) * scale;
            float h = (segments[j, 3] - segments[j, 1] - Inset * 2f) * scale;

            rt.sizeDelta = new Vector2(w, h);
            rt.anchoredPosition = new Vector2(x0, -y0);

            segs[j] = seg;
        }

        // HP 数字：位置/字号按 displayWidth = 400 的标定值等比缩放，
        // 正好压在美术图原来那行 "HP 3/3" 的位置上
        float k = displayWidth / 400f;

        GameObject textGo = new GameObject("HpText");
        textGo.transform.SetParent(root.transform, false);

        hpText = textGo.AddComponent<Text>();
        hpText.font = UiKit.UiFont();
        hpText.fontStyle = FontStyle.Bold;
        hpText.alignment = TextAnchor.MiddleCenter;
        hpText.color = hpColor;
        hpText.raycastTarget = false;
        hpText.horizontalOverflow = HorizontalWrapMode.Overflow;
        hpText.verticalOverflow = VerticalWrapMode.Overflow;
        hpText.fontSize = Mathf.Max(8, Mathf.RoundToInt(hpFontSize * k));

        // 细描边：美术图里那行字本身也带一点暗边，亮背景上更好读
        Outline outline = textGo.AddComponent<Outline>();
        outline.effectColor = new Color(0f, 0f, 0f, 0.35f);
        outline.effectDistance = new Vector2(1.2f, -1.2f);

        RectTransform textRt = textGo.GetComponent<RectTransform>();
        textRt.anchorMin = new Vector2(0f, 1f);
        textRt.anchorMax = new Vector2(0f, 1f);
        textRt.pivot = new Vector2(0.5f, 0.5f);
        textRt.sizeDelta = new Vector2(displayWidth * 0.6f, displayWidth * 0.14f);
        textRt.anchoredPosition = new Vector2(hpTextOffset.x * k, hpTextOffset.y * k);

        hpText.text = "HP " + PlayerHealth.CurrentHealth + "/" + PlayerHealth.MaxHealth;

        return root;
    }
}
