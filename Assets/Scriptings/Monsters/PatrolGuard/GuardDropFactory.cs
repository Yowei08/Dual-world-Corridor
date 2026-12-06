using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 小怪死亡后的掉落物生成。
/// 同一掉落物同时生成 3D（球形）和 2D（圆形 Sprite）两份，并用同一个 dropId 同步拾取状态。
/// </summary>
public static class GuardDropFactory
{
    private static readonly Color ShieldColor = new Color(0.9f, 0.45f, 0.1f, 1f);
    private static readonly Dictionary<string, List<GameObject>> activeDrops =
        new Dictionary<string, List<GameObject>>();

    private static Sprite circleSprite;

    /// <summary>掉落物被拾取（参数为 dropId）。机关门等可以订阅它。</summary>
    public static event System.Action<string> OnCollected;

    /// <summary>拾取计数（给"轮询式"的门用，避免事件订阅时序问题）</summary>
    public static int CollectedCount { get; private set; }
    public static string LastCollectedId { get; private set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetOnPlay()
    {
        activeDrops.Clear();
        circleSprite = null;
    }

    /// <summary>
    /// 盾巡卫死亡时掉落，只作为拾取物，不产生能力效果。
    /// </summary>
    public static void SpawnShieldDrop(Vector3 position, string guardId)
    {
        string dropId = $"ShieldDrop_{guardId}";
        // 掉落只生成 3D 一份（2D 世界里不再出现拾取物）
        Create3DDrop(position, $"Shield_Drop_{guardId}", ShieldColor, dropId);
    }

    /// <summary>
    /// 任意一份掉落被销毁时，清掉同 dropId 的另一份。
    /// </summary>
    public static void Collect(string dropId, GameObject source)
    {
        if (string.IsNullOrEmpty(dropId) || !activeDrops.TryGetValue(dropId, out List<GameObject> drops))
        {
            return;
        }

        activeDrops.Remove(dropId);

        CollectedCount++;
        LastCollectedId = dropId;

        if (OnCollected != null) OnCollected(dropId);

        for (int i = 0; i < drops.Count; i++)
        {
            GameObject drop = drops[i];

            if (drop != null && drop != source)
            {
                Object.Destroy(drop);
            }
        }
    }

    private static void Create3DDrop(
        Vector3 position,
        string dropName,
        Color color,
        string dropId)
    {
        GameObject drop = new GameObject(dropName);
        drop.transform.position = position + Vector3.up * 1.2f;

        // 钥匙造型（程序化网格）
        KeyDropModel.Build(drop.transform, color, 2.0f);

        // 拾取触发范围
        SphereCollider collider = drop.AddComponent<SphereCollider>();
        collider.radius = 0.7f;
        collider.isTrigger = true;
        collider.center = new Vector3(0f, 0f, 0.1f);

        // 缓慢自转，容易被注意到
        drop.AddComponent<DropSpinner>();

        AttachPickup(drop, dropId);
    }

    private static void Create2DDrop(
        Vector3 position,
        string dropName,
        Color color,
        string dropId)
    {
        // 2D 世界在 Z=200 平面，掉落物放到该平面让 2D 玩家能检测到
        GameObject drop = new GameObject(dropName);
        drop.transform.position = new Vector3(position.x, position.y + 1.2f, 200f);
        drop.transform.localScale = Vector3.one * 1.2f;

        SpriteRenderer renderer = drop.AddComponent<SpriteRenderer>();
        renderer.sprite = GetCircleSprite();
        renderer.color = color;
        renderer.sortingOrder = 20;

        CircleCollider2D collider = drop.AddComponent<CircleCollider2D>();
        collider.radius = 0.6f;
        collider.isTrigger = true;

        AttachPickup(drop, dropId);
    }

    private static void AttachPickup(GameObject drop, string dropId)
    {
        drop.AddComponent<PickupItem>();

        GuardDropLink link = drop.AddComponent<GuardDropLink>();
        link.dropId = dropId;

        if (!activeDrops.TryGetValue(dropId, out List<GameObject> drops))
        {
            drops = new List<GameObject>();
            activeDrops.Add(dropId, drops);
        }

        drops.Add(drop);
    }

    /// <summary>
    /// 运行时生成一个白色圆形 Sprite，避免依赖场景里的图片资源。
    /// </summary>
    private static Sprite GetCircleSprite()
    {
        if (circleSprite != null)
        {
            return circleSprite;
        }

        const int size = 32;
        Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
        texture.filterMode = FilterMode.Bilinear;

        Vector2 center = new Vector2((size - 1) * 0.5f, (size - 1) * 0.5f);
        float radius = size * 0.5f - 1f;

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float distance = Vector2.Distance(new Vector2(x, y), center);
                float alpha = distance <= radius ? 1f : 0f;
                texture.SetPixel(x, y, new Color(1f, 1f, 1f, alpha));
            }
        }

        texture.Apply();
        circleSprite = Sprite.Create(
            texture,
            new Rect(0f, 0f, size, size),
            new Vector2(0.5f, 0.5f),
            size);

        return circleSprite;
    }

    private static void ColorRenderer(Renderer renderer, Color color)
    {
        if (renderer == null)
        {
            return;
        }

        Material material = renderer.material;

        if (material.HasProperty("_BaseColor"))
        {
            material.SetColor("_BaseColor", color);
        }

        if (material.HasProperty("_Color"))
        {
            material.SetColor("_Color", color);
        }
    }
}
