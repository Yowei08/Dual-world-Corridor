// GroundTier.cs —— 「脚下地面 / 站没站在这层平台上」的共用判定
// 交互类组件（拉杆等）统一走这里，避免各写一套导致口径不一致。
//
// ★ 为什么不从"玩家身上往下打射线"：★
//   射线起点一旦抬高（比如 root + 0.6），玩家在下层平台往上跳、跳到 root≈平台面附近时，
//   射线起点已经在平台面之上，第一条命中就是平台顶部 —— 于是"跳在空中"被误判成"站在平台上"。
//   本项目玩家 2D 碰撞体是根节点上的 CircleCollider2D（半径 0.5），脚底 = bounds.min.y，
//   直接量包围盒底面没有这个问题。
//
// ★ 怎么算"踩实"：★
//   从脚底往上抬 0.12m 再往下打一条 0.4m 的短射线，打得到地面才算站在地上；
//   腾空时脚下没有任何东西，自然打不到。

using UnityEngine;

public static class GroundTier
{
    /// <summary>2D 世界（过去）的 z 平面：本项目 2D 物体都在 z≈200，3D 在 z≈0</summary>
    public const float World2DZ = 100f;

    /// <summary>
    /// 玩家脚底高度：按碰撞体形状直接算（不读 bounds —— 传送/瞬移的当帧 bounds 可能还没刷新，
    /// 会读到根节点高度，导致"站在平台上"也被判成腾空）。
    /// </summary>
    public static bool TryFeetY(Transform who, out float feetY)
    {
        feetY = 0f;

        if (who == null)
        {
            return false;
        }

        Collider2D c2 = who.GetComponent<Collider2D>();

        if (c2 == null)
        {
            c2 = who.GetComponentInChildren<Collider2D>(true);
        }

        if (c2 != null)
        {
            return TryFeetY2D(c2, out feetY);
        }

        // 3D 玩家根上常常同时有 CharacterController 和别的 Collider（本项目 Player3D 是
        // SphereCollider + CharacterController），GetComponent<Collider>() 会先拿到球体，
        // 算出来的脚底就偏了。这里显式优先 CharacterController ——
        // 工程里 PlayerProbe3D.GroundCheck 也是按 controller.center + capsuleHeight/2 算的。
        CharacterController cc = who.GetComponent<CharacterController>();

        if (cc == null)
        {
            cc = who.GetComponentInChildren<CharacterController>(true);
        }

        if (cc != null)
        {
            Transform ct = cc.transform;
            float ccScaleY = Mathf.Abs(ct.lossyScale.y);
            if (ccScaleY < 0.0001f) ccScaleY = 1f;

            feetY = ct.position.y + (cc.center.y - cc.height * 0.5f) * ccScaleY;
            return true;
        }

        Collider c3 = who.GetComponent<Collider>();

        if (c3 == null)
        {
            c3 = who.GetComponentInChildren<Collider>(true);
        }

        if (c3 != null)
        {
            return TryFeetY3D(c3, out feetY);
        }

        return false;
    }

    private static bool TryFeetY2D(Collider2D col, out float feetY)
    {
        feetY = 0f;

        Transform ct = col.transform;
        float scaleY = Mathf.Abs(ct.lossyScale.y);
        if (scaleY < 0.0001f) scaleY = 1f;

        float offsetY = 0f;
        float halfHeight = 0f;

        CircleCollider2D circle = col as CircleCollider2D;
        BoxCollider2D box = col as BoxCollider2D;
        CapsuleCollider2D capsule = col as CapsuleCollider2D;

        if (circle != null)
        {
            offsetY = circle.offset.y;
            halfHeight = circle.radius;
        }
        else if (box != null)
        {
            offsetY = box.offset.y;
            halfHeight = box.size.y * 0.5f;
        }
        else if (capsule != null)
        {
            offsetY = capsule.offset.y;
            halfHeight = capsule.size.y * 0.5f;
        }
        else
        {
            feetY = col.bounds.min.y;      // 其它形状只能退回包围盒
            return true;
        }

        feetY = ct.position.y + (offsetY - halfHeight) * scaleY;
        return true;
    }

    private static bool TryFeetY3D(Collider col, out float feetY)
    {
        feetY = 0f;

        Transform ct = col.transform;
        float scaleY = Mathf.Abs(ct.lossyScale.y);
        if (scaleY < 0.0001f) scaleY = 1f;

        CharacterController cc = col as CharacterController;
        if (cc != null)
        {
            feetY = ct.position.y + (cc.center.y - cc.height * 0.5f) * scaleY;
            return true;
        }

        CapsuleCollider capsule = col as CapsuleCollider;
        if (capsule != null)
        {
            feetY = ct.position.y + (capsule.center.y - capsule.height * 0.5f) * scaleY;
            return true;
        }

        BoxCollider box = col as BoxCollider;
        if (box != null)
        {
            feetY = ct.position.y + (box.center.y - box.size.y * 0.5f) * scaleY;
            return true;
        }

        SphereCollider sphere = col as SphereCollider;
        if (sphere != null)
        {
            feetY = ct.position.y + (sphere.center.y - sphere.radius) * scaleY;
            return true;
        }

        feetY = col.bounds.min.y;
        return true;
    }

    /// <summary>往下找 2D 地面（跳过 ignoreRoot 子树，避免打到自己）</summary>
    public static bool TryFloor2D(Vector2 from, float maxDrop, Transform ignoreRoot, out float floorY)
    {
        floorY = 0f;

        RaycastHit2D[] hits = Physics2D.RaycastAll(from, Vector2.down, maxDrop);

        for (int i = 0; i < hits.Length; i++)
        {
            Collider2D col = hits[i].collider;

            if (col == null) continue;
            if (IsUnder(col.transform, ignoreRoot)) continue;

            floorY = hits[i].point.y;
            return true;
        }

        return false;
    }

    /// <summary>往下找 3D 地面（跳过 ignoreRoot 子树）</summary>
    public static bool TryFloor3D(Vector3 from, float maxDrop, Transform ignoreRoot, out float floorY)
    {
        floorY = 0f;

        RaycastHit[] hits = Physics.RaycastAll(from, Vector3.down, maxDrop);

        for (int i = 0; i < hits.Length; i++)
        {
            Collider col = hits[i].collider;

            if (col == null) continue;
            if (IsUnder(col.transform, ignoreRoot)) continue;

            floorY = hits[i].point.y;
            return true;
        }

        return false;
    }

    /// <summary>
    /// 玩家现在踩在什么高度上（腾空时返回 false）。
    /// 按玩家所在平面自动选 2D / 3D 物理。
    /// </summary>
    public static bool StandingSurface(Transform who, out float surfaceY)
    {
        surfaceY = 0f;

        if (who == null) return false;

        float feetY;

        if (!TryFeetY(who, out feetY))
        {
            // 没有碰撞体可量，退化成"根节点下方 0.5m 处"（本项目玩家碰撞体半径就是 0.5）
            feetY = who.position.y - 0.5f;
        }

        Vector3 p = who.position;

        if (p.z >= World2DZ)
        {
            return TryFloor2D(new Vector2(p.x, feetY + 0.12f), 0.4f, who, out surfaceY);
        }

        return TryFloor3D(new Vector3(p.x, feetY + 0.12f, p.z), 0.4f, who, out surfaceY);
    }

    /// <summary>玩家是不是"踩在高度为 tierY 的那层平台上"</summary>
    public static bool IsStandingOn(Transform who, float tierY, float tolerance)
    {
        float surfaceY;

        if (!StandingSurface(who, out surfaceY))
        {
            return false;   // 腾空
        }

        return Mathf.Abs(surfaceY - tierY) <= Mathf.Max(0.05f, tolerance);
    }

    private static bool IsUnder(Transform t, Transform root)
    {
        return root != null && (t == root || t.IsChildOf(root));
    }
}
