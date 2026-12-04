using UnityEngine;

/// <summary>
/// Boss 护盾特效配置（新增文件，不改动任何已有脚本）
/// 三色护盾 × 3D/2D 各一套，放成资源免去在场景里拖引用
/// 资源路径：Assets/Resources/BossProtectConfig.asset
/// </summary>
[CreateAssetMenu(fileName = "BossProtectConfig", menuName = "Yowei/Boss Protect Config")]
public class BossProtectConfig : ScriptableObject
{
    [Header("血量 3 · 绿色护盾")]
    public GameObject green3D;
    public GameObject green2D;

    [Header("血量 2 · 黄色护盾")]
    public GameObject yellow3D;
    public GameObject yellow2D;

    [Header("血量 1 · 红色护盾")]
    public GameObject red3D;
    public GameObject red2D;

    [Header("摆放")]
    [Tooltip("护盾中心相对 boss 位置的垂直偏移")]
    public float heightOffset = 8f;

    [Tooltip("护盾整体缩放（美术按直径 20 制作）")]
    public float scale = 1f;

    private static BossProtectConfig instance;
    private static bool loaded;

    /// <summary>取配置；没有配置返回 null（Boss 就不会生成护盾，不会报错）</summary>
    public static BossProtectConfig Get()
    {
        if (!loaded)
        {
            loaded = true;
            instance = Resources.Load<BossProtectConfig>("BossProtectConfig");
        }

        return instance;
    }

    /// <summary>按血量（1/2/3）和世界（true=3D）取对应护盾</summary>
    public GameObject GetShield(int health, bool is3D)
    {
        switch (health)
        {
            case 3:
                return is3D ? green3D : green2D;
            case 2:
                return is3D ? yellow3D : yellow2D;
            default:
                return is3D ? red3D : red2D;
        }
    }
}