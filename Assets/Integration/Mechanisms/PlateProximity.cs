// PlateProximity.cs
// 压力板兜底判定：不依赖触发器注册/重量接口，直接按"有没有玩家/残影站在板上"判断。
// 触发器链路（OnTriggerEnter + IMechanismWeight）在跨维度、残影、瞬移时容易漏事件，
// 这里用位置判定兜一层，保证"踩上去一定算被踩"。

using UnityEngine;
using System.Collections.Generic;

public static class PlateProximity
{
    private const float HeightAbove = 2.2f;   // 板面上方多少米内算站着
    private const float StepXY = 0.15f;       // 边界容差
    // All plate types share one broad-phase snapshot per frame. Keep inactive
    // 2D/3D objects: some puzzles deliberately sample the opposite world.
    private const float CellWidth = 8f;
    private static readonly Dictionary<int,List<Transform>> cells = new Dictionary<int,List<Transform>>();
    private static readonly Stack<List<Transform>> pool = new Stack<List<Transform>>();
    private static int indexedFrame = -1;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetIndex()
    {
        cells.Clear();
        pool.Clear();
        indexedFrame = -1;
    }

    internal static IEnumerable<Transform> Near(float minX, float maxX)
    {
        if (indexedFrame != Time.frameCount)
        {
            indexedFrame = Time.frameCount;
            foreach (var bucket in cells.Values) { bucket.Clear(); pool.Push(bucket); }
            cells.Clear();
            foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                int key = Mathf.FloorToInt(t.position.x / CellWidth);
                if (!cells.TryGetValue(key, out var bucket))
                {
                    bucket = pool.Count > 0 ? pool.Pop() : new List<Transform>();
                    cells.Add(key, bucket);
                }
                bucket.Add(t);
            }
        }

        int last = Mathf.FloorToInt(maxX / CellWidth);
        for (int key = Mathf.FloorToInt(minX / CellWidth); key <= last; key++)
            if (cells.TryGetValue(key, out var bucket))
                foreach (var t in bucket)
                    if (t) yield return t;
    }

    /// <summary>板上是否有玩家 / 残影</summary>
    public static bool Occupied(MechanismPlate plate)
    {
        if (plate == null) return false;

        Bounds area;
        if (!TryGetArea(plate, out area)) return false;

        foreach (var t in Near(area.min.x - StepXY, area.max.x + StepXY))
        {
            Vector3 p = t.position;
            bool inX = p.x >= area.min.x - StepXY && p.x <= area.max.x + StepXY;
            bool inZ = p.z >= area.min.z - StepXY && p.z <= area.max.z + StepXY;
            bool inY = p.y >= area.min.y - HeightAbove && p.y <= area.max.y + HeightAbove;

            if (inX && inZ && inY && !t.IsChildOf(plate.transform) && IsBody(t)) return true;
        }

        return false;
    }

    private static bool TryGetArea(MechanismPlate plate, out Bounds area)
    {
        area = new Bounds(plate.transform.position, new Vector3(2.5f, 0.5f, 2.5f));

        Collider c3 = plate.GetComponent<Collider>();
        if (c3 != null) { area = c3.bounds; return true; }

        Collider2D c2 = plate.GetComponent<Collider2D>();
        if (c2 != null)
        {
            area = c2.bounds;
            area.Expand(new Vector3(0f, 0f, 2f));
            return true;
        }

        Renderer rd = plate.GetComponent<Renderer>();
        if (rd != null) { area = rd.bounds; return true; }

        return false;
    }

    /// <summary>玩家 / 残影 / 分身：按组件名与标签识别，避免依赖具体类型</summary>
    private static bool IsBody(Transform t)
    {
        // 机关本体、机关生成器、美术占位一律不算（它们常驻在板位上，会造成永久误判）
        string go = t.name;
        if (go.StartsWith("Mech_")) return false;
        if (go.StartsWith("A2_") || go.StartsWith("A3_")) return false;
        if (go.Contains("Mechanism")) return false;

        if (go.Contains("Player") || go.Contains("Clone")) return true;
        if (t.gameObject.CompareTag("Player")) return true;

        foreach (var c in t.GetComponents<Component>())
        {
            if (c == null) continue;
            string n = c.GetType().Name;

            if (n.Contains("Player")) return true;
            if (n.Contains("Clone")) return true;
            if (n.Contains("Echo") && !n.Contains("Mechanism") && !n.Contains("Spawner")) return true;
        }

        return false;
    }
}
