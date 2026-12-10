// DimensionState.cs
// 维度状态门面：本分支只有 Yowei 的 WorldSwitchManage，所以直接读它。
// 机关一律通过这里查状态，不自己维护 bool is2D。

public static class DimensionState
{
    /// <summary>当前是否 2D（过去）世界。WorldSwitchManage 的口径：nowWorld=false 表示 2D。</summary>
    public static bool Is2D
    {
        get { return !WorldSwitchManage.Instance.nowWorld; }
    }

    /// <summary>切换过渡期（本分支是瞬切，恒 false）。</summary>
    public static bool Busy
    {
        get { return false; }
    }

    /// <summary>某个机关此刻是否生效（Both 永远生效）。</summary>
    public static bool ActiveIn(DimensionMode mode)
    {
        if (mode == DimensionMode.Both) return true;
        return (mode == DimensionMode.Past2D) == Is2D;
    }

    public static DimensionMode Current
    {
        get { return Is2D ? DimensionMode.Past2D : DimensionMode.Present3D; }
    }
}
