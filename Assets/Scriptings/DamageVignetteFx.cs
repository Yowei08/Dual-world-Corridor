// DamageVignetteFx.cs
// 受伤时的屏幕泛红：全屏红色暗角在掉血的一瞬间闪一下，然后快速褪掉；
// 血量见底（默认剩 1）时叠加一层很轻的脉动，提示"快死了"。
//
// 实现口径：
//   · **不改 PlayerHealth 的任何逻辑**：这里只轮询它的静态血量 CurrentHealth，
//     发现比上一帧少就触发一次闪光。所以受伤/无敌/回血/死亡流程一行都没动。
//   · 纯代码生成 UI（程序化径向暗角贴图），自动创建并常驻，不需要在场景里拖引用。
//   · 用 unscaledDeltaTime 计时：Boss 视频/暂停（timeScale=0）期间也能正常淡出。

using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

[DisallowMultipleComponent]
[DefaultExecutionOrder(700)]
public class DamageVignetteFx : MonoBehaviour
{
    [Header("受伤闪光")]
    [Tooltip("闪光初始不透明度")]
    [Range(0f, 1f)] public float flashAlpha = 0.55f;

    [Tooltip("每秒衰减多少不透明度（3 ≈ 0.18 秒闪完褪掉）")]
    public float fadeSpeed = 3f;

    [Tooltip("泛红色调")]
    public Color tint = new Color(0.78f, 0.03f, 0.03f, 1f);

    [Header("低血量脉动")]
    [Tooltip("血量 <= 这个值时常驻微弱脉动（填 0 = 关闭）")]
    public int lowHealthAt = 1;

    [Range(0f, 1f)] public float lowHealthAlpha = 0.16f;
    public float lowHealthPulseSpeed = 3.2f;

    [Header("画布层级")]
    [Tooltip("要压住 HUD(500)、但低于交互提示(520)/弹窗(530)")]
    public int sortingOrder = 510;

    // ---------------- 运行时 ----------------

    private static DamageVignetteFx instance;

    private GameObject canvasRoot;
    private Image vignette;
    private int lastHp;
    private float alpha;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void AutoCreate()
    {
        if (instance != null)
        {
            return;
        }

        GameObject go = new GameObject("DamageVignetteFx");
        DontDestroyOnLoad(go);
        instance = go.AddComponent<DamageVignetteFx>();
    }

    private void Awake()
    {
        if (instance != null && instance != this)
        {
            Destroy(gameObject);
            return;
        }

        instance = this;
        lastHp = PlayerHealth.CurrentHealth;

        BuildUI();

        if (SceneManager.GetActiveScene().name == "Startup")
        {
            canvasRoot.SetActive(false);
        }
    }

    private void Update()
    {
        if (vignette == null || canvasRoot == null)
        {
            return;
        }

        bool inStartup = SceneManager.GetActiveScene().name == "Startup";

        if (canvasRoot.activeSelf == inStartup)
        {
            canvasRoot.SetActive(!inStartup);
        }

        if (inStartup)
        {
            return;
        }

        int hp = PlayerHealth.CurrentHealth;

        // 掉血 → 闪
        if (hp < lastHp)
        {
            alpha = Mathf.Max(alpha, flashAlpha);
        }

        lastHp = hp;

        // 低血量常驻脉动（很轻，不挡视线）
        float pulse = 0f;

        if (lowHealthAt > 0 && hp > 0 && hp <= lowHealthAt)
        {
            float w = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * lowHealthPulseSpeed);
            pulse = lowHealthAlpha * w;
        }

        // 闪光按真实时间衰减
        alpha = Mathf.Max(pulse, alpha - fadeSpeed * Time.unscaledDeltaTime);
        alpha = Mathf.Clamp01(alpha);

        Color c = tint;
        c.a = alpha;

        // 每帧写 color 只在值变化时才真的要提交，这里 alpha 连续变化，直接写即可（一个 Image 开销可忽略）
        vignette.color = c;
        vignette.enabled = alpha > 0.001f;
    }

    private void BuildUI()
    {
        canvasRoot = new GameObject("Canvas");
        canvasRoot.transform.SetParent(transform, false);

        Canvas canvas = canvasRoot.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = sortingOrder;

        CanvasScaler scaler = canvasRoot.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ConstantPixelSize;

        GameObject imgGo = new GameObject("Vignette", typeof(RectTransform));
        imgGo.transform.SetParent(canvasRoot.transform, false);

        vignette = imgGo.AddComponent<Image>();
        vignette.sprite = BuildVignetteSprite();
        vignette.color = new Color(tint.r, tint.g, tint.b, 0f);
        vignette.raycastTarget = false;      // 不挡点击
        vignette.enabled = false;

        RectTransform rt = imgGo.GetComponent<RectTransform>();
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;
    }

    /// <summary>程序化径向暗角：中心全透明、越靠边越实，白色（上色靠 Image.color）</summary>
    private static Sprite BuildVignetteSprite(int size = 256, float inner = 0.34f, float power = 1.7f)
    {
        Texture2D tex = new Texture2D(size, size, TextureFormat.ARGB32, false);
        tex.name = "DamageVignette";
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Bilinear;

        Color32[] px = new Color32[size * size];
        Vector2 center = new Vector2((size - 1) * 0.5f, (size - 1) * 0.5f);
        float maxR = size * 0.5f;

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float r = Vector2.Distance(new Vector2(x, y), center) / maxR;
                float a = Mathf.Clamp01((r - inner) / Mathf.Max(0.0001f, 1f - inner));
                a = Mathf.Pow(a, power);
                px[y * size + x] = new Color32(255, 255, 255, (byte)(a * 255f));
            }
        }

        tex.SetPixels32(px);
        tex.Apply();

        Sprite sp = Sprite.Create(tex, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), 100f);
        sp.name = "DamageVignette";
        return sp;
    }
}
