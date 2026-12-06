// UiKit.cs —— 代码生成 UI 的共用小工具：内置字体 + 程序化圆角九宫格精灵。
//
// 为什么要有它：UsePromptHud（E 提示）和 PickupToast（拾取弹窗）都要"内置字体 + 圆角底"，
// 各复制一份贴图生成代码迟早会漂移。这里收成一处，两边都调。
//
// 字体注意：Unity 6 里 Arial.ttf 已经没了（GetBuiltinResource 会抛 ArgumentException），
// 内置只有 LegacyRuntime.ttf；拿不到再退系统字体。

using UnityEngine;
using UnityEngine.UI;

public static class UiKit
{
    private static Font cachedFont;
    private static Sprite cachedRounded;
    private static Sprite cachedCircle;

    public static Font UiFont()
    {
        if (cachedFont != null) return cachedFont;

        // 注意：方法名不能叫 Font()，否则方法体内 `Font.xxx` 会解析成方法组（CS0119）
        cachedFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        if (cachedFont == null)
        {
            cachedFont = Font.CreateDynamicFontFromOSFont(
                new[] { "Microsoft YaHei UI", "Segoe UI", "Arial" }, 32);
        }
        return cachedFont;
    }

    /// <summary>白色圆角矩形（9 宫格拉伸），Image 用 Type.Sliced；上色靠 Image.color。</summary>
    public static Sprite RoundedRect()
    {
        if (cachedRounded != null) return cachedRounded;

        const int size = 64;
        const int radius = 18;

        Texture2D tex = new Texture2D(size, size, TextureFormat.ARGB32, false);
        tex.name = "UiKit_RoundedRect";
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Bilinear;

        Color32[] px = new Color32[size * size];
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float a = 1f;
                int cx = Mathf.Min(x, size - 1 - x);
                int cy = Mathf.Min(y, size - 1 - y);

                if (cx < radius && cy < radius)
                {
                    float dx = radius - cx;
                    float dy = radius - cy;
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    a = Mathf.Clamp01(radius - d + 0.5f);      // 边缘 1 px 抗锯齿
                }

                px[y * size + x] = new Color32(255, 255, 255, (byte)(a * 255f));
            }
        }

        tex.SetPixels32(px);
        tex.Apply();

        cachedRounded = Sprite.Create(tex, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f),
            100f, 0, SpriteMeshType.FullRect, new Vector4(radius, radius, radius, radius));
        cachedRounded.name = "UiKit_RoundedRect";
        return cachedRounded;
    }

    /// <summary>白色实心圆（边缘抗锯齿），Image 用 Simple 拉伸即可。</summary>
    public static Sprite Circle()
    {
        if (cachedCircle != null) return cachedCircle;

        const int size = 128;
        Texture2D tex = new Texture2D(size, size, TextureFormat.ARGB32, false);
        tex.name = "UiKit_Circle";
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Bilinear;

        Color32[] px = new Color32[size * size];
        Vector2 center = new Vector2((size - 1) * 0.5f, (size - 1) * 0.5f);
        float radius = size * 0.5f - 1f;

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float d = Vector2.Distance(new Vector2(x, y), center);
                float a = Mathf.Clamp01(radius - d + 0.5f);   // 边缘 1 px 抗锯齿
                px[y * size + x] = new Color32(255, 255, 255, (byte)(a * 255f));
            }
        }

        tex.SetPixels32(px);
        tex.Apply();

        cachedCircle = Sprite.Create(tex, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), 100f);
        cachedCircle.name = "UiKit_Circle";
        return cachedCircle;
    }

    /// <summary>建一个铺满父级的 Text（不负责布局，只给字体/对齐/射线三件套）。</summary>
    public static Text Label(Transform parent, string name, string content, int fontSize,
        Color color, TextAnchor anchor, FontStyle style = FontStyle.Bold)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);

        Text t = go.AddComponent<Text>();
        t.font = UiFont();
        t.text = content;
        t.fontSize = fontSize;
        t.fontStyle = style;
        t.alignment = anchor;
        t.color = color;
        t.raycastTarget = false;
        t.horizontalOverflow = HorizontalWrapMode.Overflow;
        t.verticalOverflow = VerticalWrapMode.Overflow;

        RectTransform rt = go.GetComponent<RectTransform>();
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;
        return t;
    }
}
