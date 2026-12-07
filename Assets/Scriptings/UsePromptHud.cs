using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// 「按 E 交互」提示 HUD：玩家走近某个 <see cref="CanBeUse"/> 时，在它旁边画一个 E 键帽。
///
/// 设计口径
///   · 3D（现在）世界：冷色键帽 + 角标 "3D"
///   · 2D（过去）世界：暖色键帽 + 角标 "2D"
///   皮肤跟游戏整体的两套世界语言一致（3D 冷 / 2D 暖，暂停菜单也是这两套），玩家不用读字也能知道
///   眼前这个提示属于哪个世界；而 HUD 也只显示"当前世界"的交互（UseWorld 过滤），
///   所以不会出现 3D 世界里冒出一个 2D 提示的情况。
///
/// 数据来源：CanBeUseBehaviour.Registered（OnEnable 注册 / OnDisable 注销），
/// 不做每帧 FindObjectsOfType —— 场景里手稿 + 拾取物 + 机关上百个，扫场景会明显掉帧。
///
/// 纯代码生成、常驻，不需要在场景里拖任何引用。
/// </summary>
public class UsePromptHud : MonoBehaviour
{
    private static UsePromptHud instance;

    [Header("外观")]
    [Tooltip("键帽直径（像素）")]
    public float keySize = 56f;
    [Tooltip("提示相对物体锚点的屏幕偏移（像素）")]
    public Vector2 screenOffset = new Vector2(0f, 34f);

    // 3D（现在）= 冷色
    private static readonly Color Key3D = new Color(0.93f, 0.97f, 1.00f, 0.96f);
    private static readonly Color Glyph3D = new Color(0.06f, 0.11f, 0.16f, 1f);
    private static readonly Color Tag3D = new Color(0.60f, 0.82f, 1.00f, 1f);

    // 2D（过去）= 暖色
    private static readonly Color Key2D = new Color(1.00f, 0.85f, 0.52f, 0.96f);
    private static readonly Color Glyph2D = new Color(0.20f, 0.12f, 0.02f, 1f);
    private static readonly Color Tag2D = new Color(1.00f, 0.80f, 0.40f, 1f);

    private Canvas canvas;
    private RectTransform canvasRect;
    private RectTransform promptRoot;
    private CanvasGroup group;
    private Image keycap;
    private Text glyph;
    private Text worldTag;

    private Transform player3D;
    private Transform player2D;

    private bool visible;
    private float showT;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void AutoCreate()
    {
        if (instance != null) return;

        GameObject go = new GameObject("UsePromptHud");
        DontDestroyOnLoad(go);
        instance = go.AddComponent<UsePromptHud>();
    }

    private void Awake()
    {
        BuildUI();
        Hide();

        // 回归护栏：开局第一帧必须不可见。
        // （第一版 Hide() 里有 `if (!visible) return;`，导致开局屏幕正中间一直顶着一个白底 E 键帽，
        //   直到第一次走近东西才被顶掉。这种"看不见代码、只看得见画面"的错靠一行断言拦住。）
        if (promptRoot.gameObject.activeSelf)
        {
            Debug.LogError("[UsePromptHud] 初始化后提示节点仍然可见 —— 开局会在屏幕中间凭空显示 E");
        }
    }

    private void Update()
    {
        // 开场页 / 暂停时不提示
        // （攻击顿帧也会把 timeScale 设成 0，那不算暂停，否则每次命中怪物 E 提示会闪一下）
        if (SceneManager.GetActiveScene().name == "Startup"
            || (Time.timeScale <= 0.0001f && !PlayerAttack.HitStopActive))
        {
            Hide();
            return;
        }

        bool is3D = true;
        if (WorldSwitchManage.Instance != null) is3D = WorldSwitchManage.Instance.nowWorld;

        Transform player = is3D ? Resolve(ref player3D, "Player3D") : Resolve(ref player2D, "Player2D");
        if (player == null)
        {
            Hide();
            return;
        }

        CanBeUseBehaviour target = FindNearest(player, is3D);

        // 投影：用当前世界那台相机，投不到（背后/没相机）就不显示
        Camera cam = ActiveCamera(is3D);
        if (target == null || cam == null)
        {
            Hide();
            return;
        }

        Vector3 sp = cam.WorldToScreenPoint(target.UseAnchor);
        if (sp.z <= 0f)
        {
            Hide();
            return;
        }

        Show(target, new Vector2(sp.x, sp.y), is3D);
    }

    // ---------------- 选目标 ----------------

    private CanBeUseBehaviour FindNearest(Transform player, bool is3D)
    {
        CanBeUseBehaviour best = null;
        float bestDist = float.MaxValue;

        // 先清一次脏引用，再遍历；不要在遍历里改动列表
        CanBeUseBehaviour.Prune();

        // 用"当前世界"直接比，而不是全局的 DimensionState.ActiveIn ——
        // 开场页/测试场景里 WorldSwitchManage 可能还不存在，直接读会 NRE。
        DimensionMode current = is3D ? DimensionMode.Present3D : DimensionMode.Past2D;

        IReadOnlyList<CanBeUseBehaviour> all = CanBeUseBehaviour.Registered;
        for (int i = 0; i < all.Count; i++)
        {
            CanBeUseBehaviour c = all[i];
            if (c == null) continue;
            if (!c.isActiveAndEnabled || !c.gameObject.activeInHierarchy) continue;
            if (!c.CanUse) continue;
            if (c.UseWorld != DimensionMode.Both && c.UseWorld != current) continue;

            // 距离由交互体自己算（到碰撞体最近点 / 到手轮），HUD 只做比大小
            float range = Mathf.Max(0.01f, c.UseRange);
            float d = c.DistanceTo(player.position);
            if (d > range) continue;

            if (d < bestDist) { bestDist = d; best = c; }
        }

        return best;
    }

    private static Transform Resolve(ref Transform cache, string playerName)
    {
        if (cache != null) return cache;

        GameObject go = GameObject.Find(playerName);
        if (go != null) cache = go.transform;
        return cache;
    }

    private Camera ActiveCamera(bool is3D)
    {
        CameraCenter cc = CameraCenter.Instance;
        if (cc != null)
        {
            Camera c = is3D ? cc.camera3D : cc.camera2D;
            if (c != null) return c;
        }
        return Camera.main;
    }

    // ---------------- 显示 ----------------

    private void Show(CanBeUseBehaviour target, Vector2 screenPoint, bool is3D)
    {
        if (!visible)
        {
            visible = true;
            showT = 0f;
            promptRoot.gameObject.SetActive(true);
        }

        // 3D/2D 两套皮肤
        keycap.color = is3D ? Key3D : Key2D;
        glyph.color = is3D ? Glyph3D : Glyph2D;
        worldTag.color = is3D ? Tag3D : Tag2D;
        worldTag.text = is3D ? "3D" : "2D";

        // 屏幕位置：屏幕坐标 → 画布局部坐标
        Vector2 local;
        if (RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect, screenPoint, null, out local))
        {
            promptRoot.anchoredPosition = local + screenOffset;
        }

        // 出现动画：0.12 s 内 0.82→1 缩放 + 淡入
        showT = Mathf.Min(1f, showT + Time.unscaledDeltaTime / 0.12f);
        float e = Mathf.SmoothStep(0f, 1f, showT);
        promptRoot.localScale = Vector3.one * Mathf.Lerp(0.82f, 1f, e);
        group.alpha = e;
    }

    private void Hide()
    {
        // ★ 这里不能写 `if (!visible) return;` ★
        // 第一版就是那样：Awake 里调 Hide() 时 visible 本来就是 false，于是直接返回，
        // promptRoot 保持 BuildUI() 出来的激活状态（锚在画布中心、alpha=1），
        // 结果开局屏幕正中间一直顶着一个白底 "E / 3D" 键帽，直到第一次走近东西才被顶掉。
        visible = false;
        showT = 0f;

        if (group != null) group.alpha = 0f;
        if (promptRoot != null && promptRoot.gameObject.activeSelf)
        {
            promptRoot.gameObject.SetActive(false);
        }
    }

    // ---------------- 建 UI ----------------

    private void BuildUI()
    {
        GameObject canvasGo = new GameObject("Canvas");
        canvasGo.transform.SetParent(transform, false);

        canvas = canvasGo.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 520;                 // 盖在场景与其它世界 UI 之上

        canvasGo.AddComponent<CanvasScaler>();
        canvasGo.AddComponent<GraphicRaycaster>();
        canvasRect = canvasGo.GetComponent<RectTransform>();

        GameObject rootGo = new GameObject("Prompt");
        rootGo.transform.SetParent(canvasGo.transform, false);

        promptRoot = rootGo.AddComponent<RectTransform>();
        promptRoot.anchorMin = new Vector2(0.5f, 0.5f);
        promptRoot.anchorMax = new Vector2(0.5f, 0.5f);
        promptRoot.pivot = new Vector2(0.5f, 0.5f);
        promptRoot.sizeDelta = new Vector2(keySize, keySize);

        group = rootGo.AddComponent<CanvasGroup>();
        group.blocksRaycasts = false;
        group.interactable = false;

        // 键帽
        GameObject keyGo = new GameObject("Keycap");
        keyGo.transform.SetParent(rootGo.transform, false);
        keycap = keyGo.AddComponent<Image>();
        keycap.sprite = UiKit.RoundedRect();
        keycap.type = Image.Type.Sliced;
        keycap.raycastTarget = false;
        Stretch(keyGo.GetComponent<RectTransform>());

        // E 字
        GameObject glyphGo = new GameObject("Glyph");
        glyphGo.transform.SetParent(rootGo.transform, false);
        glyph = glyphGo.AddComponent<Text>();
        glyph.font = UiKit.UiFont();
        glyph.text = "E";
        glyph.fontSize = Mathf.RoundToInt(keySize * 0.62f);
        glyph.fontStyle = FontStyle.Bold;
        glyph.alignment = TextAnchor.MiddleCenter;
        glyph.raycastTarget = false;
        glyph.horizontalOverflow = HorizontalWrapMode.Overflow;
        glyph.verticalOverflow = VerticalWrapMode.Overflow;
        Stretch(glyphGo.GetComponent<RectTransform>());

        // 世界角标 3D / 2D
        GameObject tagGo = new GameObject("WorldTag");
        tagGo.transform.SetParent(rootGo.transform, false);
        worldTag = tagGo.AddComponent<Text>();
        worldTag.font = UiKit.UiFont();
        worldTag.text = "3D";
        worldTag.fontSize = Mathf.RoundToInt(keySize * 0.30f);
        worldTag.fontStyle = FontStyle.Bold;
        worldTag.alignment = TextAnchor.MiddleCenter;
        worldTag.raycastTarget = false;
        worldTag.horizontalOverflow = HorizontalWrapMode.Overflow;

        RectTransform tagRt = tagGo.GetComponent<RectTransform>();
        tagRt.anchorMin = new Vector2(0.5f, 0f);
        tagRt.anchorMax = new Vector2(0.5f, 0f);
        tagRt.pivot = new Vector2(0.5f, 1f);
        tagRt.sizeDelta = new Vector2(keySize * 1.6f, keySize * 0.42f);
        tagRt.anchoredPosition = new Vector2(0f, -3f);

        // 建完就关掉：没有目标时一帧都不该画（见 Hide() 的注释）
        group.alpha = 0f;
        promptRoot.gameObject.SetActive(false);
    }

    private static void Stretch(RectTransform rt)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;
    }
}
