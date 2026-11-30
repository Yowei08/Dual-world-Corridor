// MechanismTypes.cs
// 机关脚本自己的基础类型：本分支没有川的 ChronoMosaic，所以这里自带一份最小定义。
// 注意：如果以后合并川的分支（他也有 DimensionMode），需要删掉这份，避免重复定义。

/// <summary>机关在哪个维度生效。</summary>
public enum DimensionMode
{
    Present3D = 0,   // 只在 3D 生效
    Past2D = 1,      // 只在 2D 生效
    Both = 2         // 两边都生效
}
