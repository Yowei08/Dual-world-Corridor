using System.Collections.Generic;
using UnityEngine;

/// <summary>提示键强制指定世界用的枚举；Auto = 按提示点位置自动判断。</summary>
public enum UseWorldMode
{
    Auto = 0,
    Present3D = 1,
    Past2D = 2,
    Both = 3
}

/// <summary>
/// CanBeUse 的默认实现 + 全局注册表。
///
/// 谁继承它谁就自动"被提示 HUD 看见"：
///   · OnEnable  → 注册
///   · OnDisable → 注销（物体被销毁/隐藏时也会走到这里，所以列表不会留脏引用）
///
/// 默认值：
///   · UseRange  → promptRange，填 0 时按包围盒自动推算（2~6 m）
///   · UseAnchor → 包围盒顶部中心；没有碰撞/渲染体时退回 transform.position + 1.2 m
///   · UseWorld  → Auto：提示点 z &gt; 100 视为 2D 世界，否则 3D
///
/// 子类一般只需要覆写 CanUse（比如"已扳下的单向开关不许再按"），另外用
/// UseHitRange / UseEnterable 之类各自原有的字段名把范围对上：
///     public override float UseRange { get { return interactRadius; } }
///     public override Vector3 UseAnchor { get { return handle != null ? handle.position : transform.position; } }
///     public override bool CanUse { get { return CanInteract; } }
/// </summary>
public abstract class CanBeUseBehaviour : MonoBehaviour, CanBeUse
{
    [Header("提示")]
    [Tooltip("玩家离多近才显示 E 提示（米）。填 0 = 按物体包围盒自动推算")]
    [SerializeField] protected float promptRange = 0f;

    [Tooltip("交互所属世界。Auto = 按提示点的 z 坐标判断（z > 100 视为 2D）")]
    [SerializeField] protected UseWorldMode promptWorld = UseWorldMode.Auto;

    // ---------------- 注册表 ----------------

    private static readonly List<CanBeUseBehaviour> registered = new List<CanBeUseBehaviour>();

    /// <summary>当前场景里所有活着的可交互体（提示 HUD 每帧扫这个，不做 FindObjectsOfType）。</summary>
    public static IReadOnlyList<CanBeUseBehaviour> Registered
    {
        get { return registered; }
    }

    protected virtual void OnEnable()
    {
        if (!registered.Contains(this)) registered.Add(this);
    }

    protected virtual void OnDisable()
    {
        registered.Remove(this);
    }

    /// <summary>调试/自检用：清掉空引用（被 Destroy 跳过了 OnDisable 的极端情况）。</summary>
    public static void Prune()
    {
        for (int i = registered.Count - 1; i >= 0; i--)
        {
            if (registered[i] == null) registered.RemoveAt(i);
        }
    }

    // ---------------- CanBeUse ----------------

    public virtual bool CanUse
    {
        get { return true; }
    }

    public virtual float UseRange
    {
        get { return promptRange > 0f ? promptRange : AutoRange(); }
    }

    /// <summary>
    /// 距离默认量"到碰撞体的最近点"：这样站在大物件边上、或者人已经在物体里面，都算得对。
    /// 交互点在子物体、且子物体不在本组件的碰撞体范围内时（例如挂在 3D 根节点上的 2D 拉杆），必须覆写。
    /// </summary>
    public virtual float DistanceTo(Vector3 worldPoint)
    {
        Collider c3 = GetComponentInChildren<Collider>(true);
        if (c3 != null && c3.enabled) return Vector3.Distance(worldPoint, c3.ClosestPoint(worldPoint));

        Collider2D c2 = GetComponentInChildren<Collider2D>(true);
        if (c2 != null && c2.enabled)
        {
            Vector2 a = new Vector2(worldPoint.x, worldPoint.y);
            return Vector2.Distance(a, c2.ClosestPoint(a));
        }

        return Vector3.Distance(worldPoint, UseAnchor);
    }

    public virtual Vector3 UseAnchor
    {
        get
        {
            Bounds b;
            if (TryGetBounds(out b)) return new Vector3(b.center.x, b.max.y + 0.25f, b.center.z);
            return transform.position + Vector3.up * 1.2f;
        }
    }

    public virtual DimensionMode UseWorld
    {
        get
        {
            switch (promptWorld)
            {
                case UseWorldMode.Present3D: return DimensionMode.Present3D;
                case UseWorldMode.Past2D: return DimensionMode.Past2D;
                case UseWorldMode.Both: return DimensionMode.Both;
                default: return UseAnchor.z > 100f ? DimensionMode.Past2D : DimensionMode.Present3D;
            }
        }
    }

    /// <summary>
    /// 当前世界是否允许操作这个交互体 —— 与提示 HUD 的世界过滤**完全同一口径**
    /// （UseWorld == 当前世界，或 Both）。
    ///
    /// 凡是自己读 E 输入的交互体（机关、拾取物）都必须先用它挡一下：
    /// 否则会出现"提示 HUD 因为世界不符不显示 E，但物体仍然响应 E"的情况
    /// —— 3D 拉杆在 2D 世界里被凭空扳动就是这么来的。
    /// </summary>
    protected bool WorldAllowsInput
    {
        get { return DimensionState.ActiveIn(UseWorld); }
    }

    // ---------------- 工具 ----------------

    /// <summary>包围盒：先找碰撞体，再找渲染体；都没有就返回 false。</summary>
    protected bool TryGetBounds(out Bounds bounds)
    {
        Collider c3 = GetComponentInChildren<Collider>(true);
        if (c3 != null) { bounds = c3.bounds; return true; }

        Collider2D c2 = GetComponentInChildren<Collider2D>(true);
        if (c2 != null) { bounds = c2.bounds; return true; }

        Renderer[] rs = GetComponentsInChildren<Renderer>(true);
        bool has = false;
        bounds = new Bounds(transform.position, Vector3.zero);
        for (int i = 0; i < rs.Length; i++)
        {
            if (rs[i] == null) continue;
            if (!has) { bounds = rs[i].bounds; has = true; }
            else bounds.Encapsulate(rs[i].bounds);
        }
        return has;
    }

    private float AutoRange()
    {
        Bounds b;
        if (!TryGetBounds(out b)) return 2.5f;

        // 用包围盒对角线估一个"走近"的距离：大物体给得大一点，小物件给 2 m 起步
        float d = b.size.magnitude * 0.6f;
        return Mathf.Clamp(d, 2f, 6f);
    }
}
