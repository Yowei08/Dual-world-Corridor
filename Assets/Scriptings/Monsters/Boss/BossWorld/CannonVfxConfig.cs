using UnityEngine;

/// <summary>
/// 加农炮攻击特效配置（新增文件，不改动任何已有脚本）
/// 圆环扩散特效的 prefab 与参数，放成资源免去在场景里拖引用
/// 资源路径：Assets/Resources/CannonVfxConfig.asset
/// </summary>
[CreateAssetMenu(fileName = "CannonVfxConfig", menuName = "Yowei/Cannon Vfx Config")]
public class CannonVfxConfig : ScriptableObject
{
    [Header("圆环向外扩散")]
    public GameObject ring3D;
    public GameObject ring2D;

    [Header("参数")]
    [Tooltip("特效存活时间（秒），到时自动销毁")]
    public float lifetime = 1.6f;

    [Tooltip("整体缩放")]
    public float scale = 1f;

    [Tooltip("相对加农炮位置的垂直偏移")]
    public float heightOffset = 0f;

    private static CannonVfxConfig instance;
    private static bool loaded;

    public static CannonVfxConfig Get()
    {
        if (!loaded)
        {
            loaded = true;
            instance = Resources.Load<CannonVfxConfig>("CannonVfxConfig");
        }

        return instance;
    }

    /// <summary>按世界取 3D / 2D 版圆环</summary>
    public GameObject GetRing(bool is3D)
    {
        return is3D ? ring3D : ring2D;
    }
}