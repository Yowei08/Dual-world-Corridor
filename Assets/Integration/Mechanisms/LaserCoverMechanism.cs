// LaserCoverMechanism.cs
// 异面掩体潜行（对应策划案 5.3-1 / 交接表 3.01）
//
// 玩法（策划口径）：
//   - 激光眼把光打到地面，形成一块【左右扫动的地面光斑】（扇形面，会移动）
//   - 玩家站在光斑照亮的地面里 = 被扫中 → 回退到本关起点
//   - 柱子会挡住光：光斑打到柱子就截断，柱子后面没有红色 → 躲那儿安全
//
// 关键：光斑不是"整块平移"，而是每帧逐根射线重新算长度（被柱子截断），
// 所以柱子后面是真的没有投影，不是盖一块深色。
//
// 判定（顶视图几何）：
//   1) 玩家在当前光斑夹角内（相对当前扫描角 ±bandHalfAngle）
//   2) 眼→玩家连线没有被柱子占地挡住（被挡 = 柱影里 = 安全）

using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

public class LaserCoverMechanism : MonoBehaviour
{
    [Header("规则")]
    [Tooltip("激光只在 3D 现实里存在")]
    public DimensionMode beamIn = DimensionMode.Present3D;
    [Tooltip("左右扫描幅度（度）")]
    public float sweepDegrees = 20f;
    [Tooltip("一个完整来回的秒数")]
    public float period = 5f;
    [Tooltip("地面光斑半角宽度（度）")]
    public float bandHalfAngle = 8f;
    [Tooltip("射程")]
    public float beamLength = 24f;
    [Tooltip("命中冷却")]
    public float hitCooldown = 1.2f;
    [Tooltip("光斑采样精度（越大越平滑，越费）")]
    public int bandSamples = 16;

    [Header("引用")]
    public Transform eye;
    public Transform player;
    [Tooltip("2D 玩家（回退时一起挪）")]
    public Transform player2D;
    public LayerMask blockMask = ~0;

    [Header("表现")]
    public Color bandColor = new Color(1f, 0.16f, 0.16f, 0.38f);
    public bool showBand = true;
    [Tooltip("旧的细激光线（已废），默认关掉")]
    public bool showBeamLine = false;

    [Header("命中反馈")]
    public float knockback = 3f;
    public float invulnerableTime = 1f;
    public Transform respawnPoint;
    [Tooltip("命中后直接把玩家送回本关起点")]
    public bool respawnToCheckpointOnHit = false;

    [Header("事件")]
    public UnityEvent onPlayerHit;
    public UnityEvent onPlayerSafe;

    public bool PlayerInBeam { get; private set; }
    public float CurrentYaw { get; private set; }

    private GameObject bandGo;
    private Mesh bandMesh;
    private bool built;
    private Rect[] shadowRects;

    private float nextHitTime;
    private float invulnerableUntil;
    private bool wasInBeam;

    /// <summary>登记掩体柱的世界 XZ 占地（判定柱影 + 光斑截断都用它）。</summary>
    public void SetShadowRects(Rect[] rects) { shadowRects = rects; }

    private void Awake()
    {
        if (onPlayerHit == null) onPlayerHit = new UnityEvent();
        if (onPlayerSafe == null) onPlayerSafe = new UnityEvent();

        if (eye == null) Debug.LogError("[LaserCover] eye 没接", this);
    }

    private void Start()
    {
        if (showBand) BuildBandObject();
    }

    private void Update()
    {
        bool active = DimensionState.ActiveIn(beamIn);

        if (bandGo != null && bandGo.activeSelf != active) bandGo.SetActive(active);

        if (!active)
        {
            SetInBeam(false);
            return;
        }

        float phase = period > 0.01f ? (Time.time / period) * Mathf.PI * 2f : 0f;
        CurrentYaw = Mathf.Sin(phase) * sweepDegrees;

        if (bandGo != null) RebuildBand();

        Sweep();
    }

    // ---------------- 地面光斑（每帧被柱子截断） ----------------

    private void BuildBandObject()
    {
        if (built || eye == null) return;
        built = true;

        bandGo = new GameObject("Laser_GroundBand");
        MeshFilter mf = bandGo.AddComponent<MeshFilter>();
        bandMesh = new Mesh();
        bandMesh.MarkDynamic();
        mf.sharedMesh = bandMesh;

        MeshRenderer mr = bandGo.AddComponent<MeshRenderer>();
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        mr.receiveShadows = false;

        Shader shader = Shader.Find("Sprites/Default");
        if (shader != null)
        {
            Material m = new Material(shader);
            m.color = bandColor;
            mr.material = m;
        }

        if (!showBeamLine)
        {
            foreach (LineRenderer lr in GetComponentsInChildren<LineRenderer>(true)) lr.enabled = false;
        }
    }

    /// <summary>按当前扫描角重建光斑：每条采样射线都被柱子截断，柱后无光。</summary>
    private void RebuildBand()
    {
        if (eye == null) return;

        Vector3 origin = eye.position;
        Vector3 baseDir = BaseDir();

        int steps = Mathf.Max(4, bandSamples);
        Vector2 eye2 = new Vector2(origin.x, origin.z);

        List<Vector3> verts = new List<Vector3>(steps + 2);
        List<int> tris = new List<int>(steps * 3);
        int groundMask = LayerMask.GetMask("Ground");

        verts.Add(origin);   // 0 = 光源

        for (int i = 0; i <= steps; i++)
        {
            float offset = Mathf.Lerp(-bandHalfAngle, bandHalfAngle, (float)i / steps);
            float a = CurrentYaw + offset;

            Vector3 dir3 = Quaternion.AngleAxis(a, Vector3.up) * baseDir;
            Vector2 dir2 = new Vector2(dir3.x, dir3.z).normalized;

            // 这条射线在顶视图上能被照多远（被柱子截断）
            float reach = beamLength;
            if (shadowRects != null)
            {
                foreach (Rect r in shadowRects)
                {
                    float t = RayRectDistance(eye2, dir2, r, beamLength);
                    if (t >= 0f && t < reach) reach = t;
                }
            }

            Vector3 wp = origin + dir3 * reach;

            // 贴地
            RaycastHit h;
            if (Physics.Raycast(wp + Vector3.up * 6f, Vector3.down, out h, 160f, groundMask, QueryTriggerInteraction.Ignore))
            {
                wp = h.point + Vector3.up * 0.05f;
            }

            verts.Add(wp);
        }

        for (int i = 0; i < steps; i++)
        {
            tris.Add(0);
            tris.Add(i + 1);
            tris.Add(i + 2);
        }

        bandMesh.Clear();
        bandMesh.SetVertices(verts);
        bandMesh.SetTriangles(tris, 0);
        bandMesh.RecalculateNormals();
        bandMesh.RecalculateBounds();
    }

    /// <summary>2D 射线与矩形最近交点距离（无交返回 -1）。</summary>
    private static float RayRectDistance(Vector2 o, Vector2 d, Rect r, float maxDist)
    {
        float tmin = 0f;
        float tmax = maxDist;

        for (int axis = 0; axis < 2; axis++)
        {
            float oo = axis == 0 ? o.x : o.y;
            float dd = axis == 0 ? d.x : d.y;
            float mn = axis == 0 ? r.xMin : r.yMin;
            float mx = axis == 0 ? r.xMax : r.yMax;

            if (Mathf.Abs(dd) < 1e-6f)
            {
                if (oo < mn || oo > mx) return -1f;   // 平行且在板外
                continue;
            }

            float t1 = (mn - oo) / dd;
            float t2 = (mx - oo) / dd;
            if (t1 > t2) { float tmp = t1; t1 = t2; t2 = tmp; }

            tmin = Mathf.Max(tmin, t1);
            tmax = Mathf.Min(tmax, t2);

            if (tmin > tmax) return -1f;
        }

        return tmin;
    }

    // ---------------- 判定 ----------------

    private void Sweep()
    {
        if (eye == null || player == null) return;

        Vector3 origin = eye.position;
        Vector3 baseDir = BaseDir();

        Vector3 toPlayer = player.position - origin;
        float dist = toPlayer.magnitude;

        bool inBand = false;
        if (dist > 0.2f && dist <= beamLength)
        {
            float angle = Vector3.SignedAngle(baseDir, toPlayer, Vector3.up);
            inBand = Mathf.Abs(Mathf.DeltaAngle(angle, CurrentYaw)) <= bandHalfAngle;
        }

        bool hitPlayer = false;
        if (inBand)
        {
            Vector2 e2 = new Vector2(origin.x, origin.z);
            Vector2 p2 = new Vector2(player.position.x, player.position.z);

            bool shadowed = false;
            if (shadowRects != null)
            {
                foreach (Rect r in shadowRects)
                {
                    if (SegmentHitsRect(e2, p2, r)) { shadowed = true; break; }
                }
            }
            hitPlayer = !shadowed;
        }

        SetInBeam(hitPlayer);

        if (hitPlayer && Time.time >= nextHitTime)
        {
            ApplyHit(baseDir);
            Debug.Log("[LaserCover] 玩家站在地面光斑里被扫中（光斑角 " + CurrentYaw.ToString("F1") + "°）");
        }
    }

    private Vector3 BaseDir()
    {
        Vector3 d = eye.parent != null ? eye.parent.forward : eye.forward;
        d.y = 0f;
        if (d.sqrMagnitude < 0.001f) d = Vector3.forward;
        return d.normalized;
    }

    // ---------------- 命中 ----------------

    private void ApplyHit(Vector3 beamDirection)
    {
        nextHitTime = Time.time + Mathf.Max(0.2f, invulnerableTime);
        invulnerableUntil = Time.time + Mathf.Max(0.2f, invulnerableTime);

        if (player != null)
        {
            CharacterController cc = player.GetComponent<CharacterController>();

            Vector3 target;

            if (respawnToCheckpointOnHit && respawnPoint != null)
            {
                target = respawnPoint.position;
                Debug.Log("[LaserCover] 被扫中 → 玩家回退到本关起点 " + target.ToString("F1"));
            }
            else
            {
                Vector3 dir = -beamDirection;
                dir.y = 0f;
                if (dir.sqrMagnitude < 0.0001f) dir = Vector3.back;
                dir.Normalize();

                target = player.position + dir * knockback;
                target.y = Mathf.Max(target.y, 0.05f);

                if (knockback <= 0f && respawnPoint != null) target = respawnPoint.position;
            }

            if (cc != null) cc.enabled = false;
            player.position = target;

            if (player2D != null)
            {
                player2D.position = new Vector3(target.x, target.y, 200f);
            }

            if (cc != null) cc.enabled = true;
        }

        if (onPlayerHit != null) onPlayerHit.Invoke();
    }

    public bool IsInvulnerable { get { return Time.time < invulnerableUntil; } }

    private void SetInBeam(bool value)
    {
        if (value == wasInBeam) return;
        wasInBeam = value;
        PlayerInBeam = value;

        if (!value && onPlayerSafe != null) onPlayerSafe.Invoke();
    }

    private bool IsPlayer(Transform t)
    {
        if (player == null || t == null) return false;
        return t == player || t.IsChildOf(player);
    }

    // ---------------- 顶视图几何 ----------------

    private static bool SegmentHitsRect(Vector2 a, Vector2 b, Rect r)
    {
        if (r.Contains(a) || r.Contains(b)) return true;

        Vector2 c1 = new Vector2(r.xMin, r.yMin);
        Vector2 c2 = new Vector2(r.xMax, r.yMin);
        Vector2 c3 = new Vector2(r.xMax, r.yMax);
        Vector2 c4 = new Vector2(r.xMin, r.yMax);
        return SegSeg(a, b, c1, c2) || SegSeg(a, b, c2, c3)
            || SegSeg(a, b, c3, c4) || SegSeg(a, b, c4, c1);
    }

    private static bool SegSeg(Vector2 p1, Vector2 p2, Vector2 p3, Vector2 p4)
    {
        Vector2 d1 = p2 - p1;
        Vector2 d2 = p4 - p3;
        float denom = d1.x * d2.y - d1.y * d2.x;
        if (Mathf.Abs(denom) < 1e-6f) return false;

        Vector2 diff = p3 - p1;
        float t = (diff.x * d2.y - diff.y * d2.x) / denom;
        float u = (diff.x * d1.y - diff.y * d1.x) / denom;
        return t >= 0f && t <= 1f && u >= 0f && u <= 1f;
    }
}
