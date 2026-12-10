// AbilityState.cs
// 全局能力开关：由碎片拾取解锁，机关按它决定"能不能用"。
// 目前两个：二段跳（碎片一）、过去残影（碎片二）。

public static class AbilityState
{
    /// <summary>二段跳：碎片一【共鸣之眼】</summary>
    public static bool DoubleJump;

    /// <summary>2D 右键留残影：碎片二【刻度之心】</summary>
    public static bool Echo;

    public static void ResetAll()
    {
        DoubleJump = false;
        Echo = false;
    }
}
