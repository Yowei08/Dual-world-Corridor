// MonsterDeathRegistry.cs —— 双世界怪物死亡登记
// 3D 怪死亡时登记它的平面位置；2D 对应实体（可能在另一个场景/未激活）在启用时自检并自毁，
// 这样即使 2D 世界当时没加载，切过去时也不会出现"3D 已死、2D 还在"的残留。

using System.Collections.Generic;
using UnityEngine;

public static class MonsterDeathRegistry
{
    // 记录：死亡怪物的世界 X/Z（用 X 判断，够区分同一关卡里的不同怪）
    private static readonly List<Vector2> dead = new List<Vector2>();

    public static void Mark(Vector3 worldPos)
    {
        dead.Add(new Vector2(worldPos.x, worldPos.z));
    }

    public static void Mark(Vector3 worldPos, float x)
    {
        dead.Add(new Vector2(x, worldPos.z));
    }

    /// <summary>这个世界坐标附近是否有已死亡的怪</summary>
    public static bool IsDeadAt(Vector3 worldPos, float tolerance = 1.5f)
    {
        for (int i = 0; i < dead.Count; i++)
        {
            if (Mathf.Abs(dead[i].x - worldPos.x) <= tolerance) return true;
        }

        return false;
    }

    public static void Clear() { dead.Clear(); }
}
