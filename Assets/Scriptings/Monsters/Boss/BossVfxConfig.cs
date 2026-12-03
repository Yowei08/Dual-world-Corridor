using UnityEngine;

/// <summary>
/// Boss 攻击特效配置：3 个技能 × 3D/2D 两套 prefab，集中放成一个资源
/// BossAttack 在攻击实际发动时按世界取用；资源路径：Assets/Resources/BossVfxConfig.asset
/// </summary>
[CreateAssetMenu(fileName = "BossVfxConfig", menuName = "Yowei/Boss VFX Config")]
public class BossVfxConfig : ScriptableObject
{
    [Header("攻击1：侧面激光")]
    public GameObject attack1Vfx3D;
    public GameObject attack1Vfx2D;

    [Header("攻击2：中场爆炸")]
    public GameObject attack2Vfx3D;
    public GameObject attack2Vfx2D;

    [Header("攻击3：电激光")]
    public GameObject attack3Vfx3D;
    public GameObject attack3Vfx2D;

    [Header("开关")]
    [Tooltip("是否还显示原来的红色判定框（有特效后一般关掉）")]
    public bool showJudgeBox = false;

    [Tooltip("是否还显示原来的红色预警框（前摇提示）")]
    public bool showWarningBox = true;

    [Tooltip("特效整体缩放")]
    public float vfxScale = 1f;

    private static BossVfxConfig instance;
    private static bool loaded;

    /// <summary>取配置；没有配置返回 null（脚本退回原来的方块表现）</summary>
    public static BossVfxConfig Get()
    {
        if (!loaded)
        {
            loaded = true;
            instance = Resources.Load<BossVfxConfig>("BossVfxConfig");
        }

        return instance;
    }

    /// <summary>按技能（1/2/3）和世界（true=3D）取对应特效</summary>
    public GameObject GetVfx(int skill, bool is3D)
    {
        switch (skill)
        {
            case 1:
                return is3D ? attack1Vfx3D : attack1Vfx2D;
            case 2:
                return is3D ? attack2Vfx3D : attack2Vfx2D;
            case 3:
                return is3D ? attack3Vfx3D : attack3Vfx2D;
            default:
                return null;
        }
    }
}