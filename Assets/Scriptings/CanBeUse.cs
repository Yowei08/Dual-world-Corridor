using UnityEngine;

/// <summary>
/// 「可以按 E 交互」的统一契约。
///
/// 拉杆 / 齿轮开关 / 棱镜手轮 / 树苗浇水 / 手稿 / 可拾取物 …… 所有"玩家走近按 E"的东西都实现它，
/// 由 UsePromptHud 统一在物体旁边画出提示键（3D 冷色 / 2D 暖色，两套皮肤）。
///
/// 推荐写法（一行）：让脚本继承 <see cref="CanBeUseBehaviour"/>，它会自动注册进提示列表。
/// ⚠ 只实现接口、不继承基类的话，提示 HUD 找不到它 —— 注册是基类的 OnEnable 做的。
///
/// 交互逻辑本身（读 E、改状态、放音效）仍然写在各自脚本里，这个接口只回答三件事：
/// 现在能不能按、提示画在哪、多远算"走近"。
/// </summary>
public interface CanBeUse
{
    /// <summary>
    /// 此刻允许交互吗。为 false 时连提示都不显示。
    /// 例：单向齿轮开关扳下之后 CanUse = false —— 提示自然消失，和"交互已关闭"是同一个口径。
    /// </summary>
    bool CanUse { get; }

    /// <summary>
    /// 提示键挂在哪（世界坐标）。建议给把手 / 手轮 / 物体包围盒顶部，而不是根节点，
    /// 否则提示会掉进模型内部或者飘在半空。
    /// </summary>
    Vector3 UseAnchor { get; }

    /// <summary>玩家离多近才显示提示（米）。</summary>
    float UseRange { get; }

    /// <summary>
    /// 玩家到"这个可交互范围"的距离（米）。
    ///
    /// 不要拿 <see cref="UseAnchor"/> 当距离 —— 锚点是 UI 挂点（物体头顶），
    /// 拿它算距离会把"站在一个大物件旁边"误判成太远（实测：站在碎片旁边，量头顶就 2.7 m 超范围了）。
    /// 默认实现量到碰撞体最近点；交互点在子物体上的机关要覆写（量手轮/拉杆本身）。
    /// </summary>
    float DistanceTo(Vector3 worldPoint);

    /// <summary>这个交互属于哪个世界。HUD 只在对应世界显示它，并换用那个世界的皮肤。</summary>
    DimensionMode UseWorld { get; }
}
