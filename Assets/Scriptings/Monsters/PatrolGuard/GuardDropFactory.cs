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

    // ============================================================ 红色血包

    private static readonly Color HealthPackColor = new Color(0.88f, 0.10f, 0.12f, 1f);
    private static readonly Color CrossColor = new Color(0.98f, 0.98f, 0.98f, 1f);

    /// <summary>
    /// 小怪 / 盾巡卫死亡时掉一个红色血包（拾取回 1 点血）。
    ///
    /// 注意：血包**不挂 GuardDropLink**，也就不进 GuardDropFactory.Collect 的计数 ——
    /// 否则 GateOpensOnShieldDrop（盾巡卫掉落被拾取就开门）会把血包当成钥匙掉落。
    /// 位置在 2D 平面（z &gt; 100）时生成 2D 圆形版本，3D 时生成药箱模型，两边都能被拾取。
    /// </summary>
    public static GameObject SpawnHealthPack(Vector3 position, string ownerId)
    {
        return position.z > 100f
            ? Create2DHealthPack(position, ownerId)
            : Create3DHealthPack(position, ownerId);
    }

    private static GameObject Create3DHealthPack(Vector3 position, string ownerId)
    {
        GameObject pack = new GameObject("HealthPack_" + ownerId);
        pack.transform.position = position + Vector3.up * 1.1f;

        // 红色药箱
        GameObject body = GameObject.CreatePrimitive(PrimitiveType.Cube);
        body.name = "Body";
        body.transform.SetParent(pack.transform, false);
        body.transform.localScale = new Vector3(0.55f, 0.42f, 0.5f);
        Object.Destroy(body.GetComponent<Collider>());
        ColorRenderer(body.GetComponent<Renderer>(), HealthPackColor);

        // 白色十字（正反面各一个，旋转时也认得出是血包）
        AddCrossBar(pack.transform, new Vector3(0.30f, 0.09f, 0.02f), new Vector3(0f, 0f, -0.26f));
        AddCrossBar(pack.transform, new Vector3(0.09f, 0.30f, 0.02f), new Vector3(0f, 0f, -0.26f));
        AddCrossBar(pack.transform, new Vector3(0.30f, 0.09f, 0.02f), new Vector3(0f, 0f, 0.26f));
        AddCrossBar(pack.transform, new Vector3(0.09f, 0.30f, 0.02f), new Vector3(0f, 0f, 0.26f));

        SphereCollider collider = pack.AddComponent<SphereCollider>();
        collider.radius = 0.7f;
        collider.isTrigger = true;
        collider.center = new Vector3(0f, 0f, 0.1f);

        pack.AddComponent<DropSpinner>();

        AttachHealthPack(pack);
        return pack;
    }

    private static GameObject Create2DHealthPack(Vector3 position, string ownerId)
    {
        GameObject pack = new GameObject("HealthPack2D_" + ownerId);
        pack.transform.position = new Vector3(position.x, position.y + 1.2f, 200f);
        pack.transform.localScale = Vector3.one * 1.2f;

        SpriteRenderer renderer = pack.AddComponent<SpriteRenderer>();
        renderer.sprite = GetCircleSprite();
        renderer.color = HealthPackColor;
        renderer.sortingOrder = 20;

        // 显式指定 sprite 材质：不依赖 SpriteRenderer 的隐式默认材质（打包后同样可能取不到）
        Shader spriteShader = Shader.Find("Sprites/Default");
        if (spriteShader != null)
        {
            renderer.sharedMaterial = new Material(spriteShader);
        }

        CircleCollider2D collider = pack.AddComponent<CircleCollider2D>();
        collider.radius = 0.6f;
        collider.isTrigger = true;

        AttachHealthPack(pack);
        return pack;
    }

    private static void AddCrossBar(Transform parent, Vector3 size, Vector3 localPos)
    {
        GameObject bar = GameObject.CreatePrimitive(PrimitiveType.Cube);
        bar.name = "Cross";
        bar.transform.SetParent(parent, false);
        bar.transform.localPosition = localPos;
        bar.transform.localScale = size;
        Object.Destroy(bar.GetComponent<Collider>());
        ColorRenderer(bar.GetComponent<Renderer>(), CrossColor);
    }

    /// <summary>血包共用的挂接：PickupItem（按 E 拾取 + 走近出 E 提示）+ HealthPack（回血）。</summary>
    private static void AttachHealthPack(GameObject pack)
    {
        pack.AddComponent<PickupItem>();
        pack.AddComponent<HealthPack>();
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

    /// <summary>
    /// 给运行时生成的渲染体上色。
    ///
    /// ★ 不要依赖 GameObject.CreatePrimitive 自带的默认材质 ★
    ///   那个默认材质在打包版里可能取不到（或被剥离成空 shader），
    ///   渲染体会**一个像素都不画** —— 表现就是"血包有交互、但看不见"。
    ///
    /// 做法：复制 Resources/DropMaterial 模板（URP Lit + 自发光）。
    ///   模板是 Resources 资产 → 必然进包，且它开着 _EMISSION → 该变体也不会被剥离；
    ///   万一模板缺失，再从 shader 现建一个兜底。
    /// </summary>
    private static Material dropTemplate;
    private static bool dropTemplateLoaded;

    private static void ColorRenderer(Renderer renderer, Color color)
    {
        if (renderer == null)
        {
            return;
        }

        if (!dropTemplateLoaded)
        {
            dropTemplateLoaded = true;
            dropTemplate = Resources.Load<Material>("DropMaterial");
        }

        Material material = null;

        if (dropTemplate != null)
        {
            material = new Material(dropTemplate);
        }
        else
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");

            if (shader == null)
            {
                shader = Shader.Find("Unlit/Color");
            }

            if (shader == null)
            {
                Debug.LogWarning("[GuardDropFactory] 找不到可用 shader，掉落物会不可见");
                return;
            }

            material = new Material(shader);
            if (material.HasProperty("_EmissionColor"))
            {
                material.EnableKeyword("_EMISSION");
                material.SetColor("_EmissionColor", color * 0.35f);
                material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            }
        }

        material.name = "DropMat";

        if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", color);
        if (material.HasProperty("_Color")) material.SetColor("_Color", color);
        if (material.HasProperty("_EmissionColor")) material.SetColor("_EmissionColor", color * 0.35f);

        renderer.sharedMaterial = material;
    }
}
