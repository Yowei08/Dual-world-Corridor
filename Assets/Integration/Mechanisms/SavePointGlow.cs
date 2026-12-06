// SavePointGlow.cs —— 存档点的交互表现（3D 与 2D 一起管）。
//
// 口径：
//   · 未激活（默认）→ 红光
//   · 激活（玩家走过存过档，SavePoint.isUsed == true）→ 绿光
//   · 2D 那份存档点只是图片（SpriteRenderer，不挂任何逻辑），由这里的 3D 逻辑同步染色：
//     水晶 + 背后光晕一起变红/绿，这样 2D 世界里也能看出这个存档点有没有激活。
//
// 3D 一侧的表现：
//   · 水晶 Renderer 用 MaterialPropertyBlock 染 _BaseColor / _EmissionColor（不改共享材质，不互相影响）
//   · 自建一盏 Point Light 放在水晶位置，照亮石座与金柱（"发出红光/绿光"的主体）
//
// 为什么用 MPB 而不是改材质：Crystal.mat 是三个存档点共用的资产，直接改会把所有存档点一起改掉。

using UnityEngine;

[RequireComponent(typeof(SavePoint))]
public class SavePointGlow : MonoBehaviour
{
    [Header("数据源")]
    [Tooltip("留空自动取本物体上的 SavePoint")]
    public SavePoint savePoint;

    [Header("颜色")]
    public Color inactiveColor = new Color(0.95f, 0.20f, 0.16f, 1f);   // 未激活：红
    public Color activeColor = new Color(0.18f, 0.90f, 0.30f, 1f);     // 已激活：绿（少蓝，避免自发光被压成白）

    [Header("3D 表现")]
    [Tooltip("水晶渲染体；留空自动找子物体里的 Crystal")]
    public Renderer crystalRenderer;
    [Tooltip("点光源；留空自动建一个挂在点光锚点上")]
    public Light glowLight;
    public float lightRange = 7f;
    public float inactiveIntensity = 2.4f;
    public float activeIntensity = 4.0f;

    [Header("2D 对应体（纯图片，无逻辑）")]
    [Tooltip("2D 存档点的水晶 SpriteRenderer：跟 3D 同步红/绿")]
    public SpriteRenderer crystal2D;
    [Tooltip("2D 存档点的光晕 SpriteRenderer：跟 3D 同步红/绿")]
    public SpriteRenderer glow2D;
    public float inactiveGlowAlpha = 0.45f;
    public float activeGlowAlpha = 0.80f;

    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    private static readonly int ColorId = Shader.PropertyToID("_Color");
    private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

    private MaterialPropertyBlock mpb;
    private bool applied;
    private bool lastState;

    private void Awake()
    {
        EnsureInit();
    }

    /// <summary>
    /// 惰性初始化：编辑模式下 AddComponent 不会跑 Awake，
    /// 而摆场景/自检会直接调 Refresh()，所以这里必须自己把引用补齐。
    ///
    /// 注意：点光源**不再运行时生成**（取消程序化生成），它现在是场景里常驻的子物体
    /// "SavePoint_Light"；引用为空只报警，不会偷偷建一盏。
    /// </summary>
    private void EnsureInit()
    {
        if (savePoint == null) savePoint = GetComponent<SavePoint>();
        if (crystalRenderer == null) crystalRenderer = FindCrystal(transform);
        if (glowLight == null) glowLight = GetComponentInChildren<Light>(true);
        if (glowLight == null)
        {
            Debug.LogWarning("[SavePointGlow] " + name + " 没有点光源：请在场景里放一个 SavePoint_Light，或把 Light 拖到 glowLight 上");
        }
        if (mpb == null) mpb = new MaterialPropertyBlock();
    }

    private void Update()
    {
        EnsureInit();

        bool on = savePoint != null && savePoint.isUsed;

        // 只在状态变化时改材质/灯，避免每帧写 PropertyBlock
        if (applied && on == lastState) return;
        applied = true;
        lastState = on;
        Apply(on);
    }

    /// <summary>立刻套用一次状态（摆场景 / 自检可以直接调；编辑模式也能用）。</summary>
    public void Refresh()
    {
        applied = false;
        Update();
    }

    private void Apply(bool active)
    {
        Color c = active ? activeColor : inactiveColor;

        if (glowLight != null)
        {
            glowLight.color = c;
            glowLight.intensity = active ? activeIntensity : inactiveIntensity;
            glowLight.range = lightRange;
            glowLight.enabled = true;
        }

        if (crystalRenderer != null)
        {
            crystalRenderer.GetPropertyBlock(mpb);
            mpb.SetColor(BaseColorId, c);
            mpb.SetColor(ColorId, c);
            mpb.SetColor(EmissionColorId, c * (active ? 1.5f : 1.2f));   // HDR 自发光（别太高，高了会被 tonemap 洗白）
            crystalRenderer.SetPropertyBlock(mpb);
        }

        if (crystal2D != null) crystal2D.color = c;

        if (glow2D != null)
        {
            float a = active ? activeGlowAlpha : inactiveGlowAlpha;
            glow2D.color = new Color(c.r, c.g, c.b, a);
        }
    }

    private static Renderer FindCrystal(Transform root)
    {
        foreach (Renderer r in root.GetComponentsInChildren<Renderer>(true))
        {
            if (r == null) continue;
            if (r.name == "Crystal") return r;
        }
        return null;
    }
}
