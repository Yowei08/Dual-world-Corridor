// LaserCoverMechanism.cs
// 异面掩体潜行（对应策划案 5.3-1 / 交接表 3.01）
//
// 玩法（策划口径）：
//   - 激光眼把光打到地面，形成一块【左右扫动的地面光斑】（扇形，会动）
//   - 玩家站在光斑照亮的地面里 = 被扫中 → 回退到本关起点
//   - 柱子挡住光，光斑经过柱子时地面出现【柱影】，躲进柱影安全
// 判定完全由【地面投影】决定，不再有细激光线。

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
    [Tooltip("地面光斑半角宽度（度）——光斑是扇形面，会左右移动")]
    public float bandHalfAngle = 8f;
    [Tooltip("射程")]
    public float beamLength = 24f;
    [Tooltip("命中冷却")]
    public float hitCooldown = 1.2f;

    [Header("引用")]
    public Transform eye;
    public Transform player;
    [Tooltip("2D 玩家（回退时一起挪）")]
    public Transform player2D;
    public LayerMask blockMask = ~0;

    [Header("表现")]
    public Color bandColor = new Color(1f, 0.15f, 0.15f, 0.34f);
    public Color shadowColor = new Color(0.03f, 0f, 0f, 0.85f);
    public bool showBand = true;
    [Tooltip("旧的细激光线（已改为只看地面投影），默认关掉")]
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

    private GameObject bandPivot;
    private GameObject shadowRoot;
    private bool built;
    private Rect[] shadowRects;

    private float nextHitTime;
    private float invulnerableUntil;
    private bool wasInBeam;

    /// <summary>登记掩体柱的 XZ 占地（世界尺寸，判定柱影用）。</summary>
    public void SetShadowRects(Rect[] rects) { shadowRects = rects; }

    private void Awake()
    {
        if (onPlayerHit == null) onPlayerHit = new UnityEvent();
        if (onPlayerSafe == null) onPlayerSafe = new UnityEvent();

        if (eye == null) Debug.LogError("[LaserCover] eye 没接", this);
    }

    private void Start()
    {
        if (showBand) BuildVisuals();
    }

    private void Update()
    {
        bool active = DimensionState.ActiveIn(beamIn);

        if (bandPivot != null && bandPivot.activeSelf != active) bandPivot.SetActive(active);
        if (shadowRoot != null && shadowRoot.activeSelf != active) shadowRoot.SetActive(active);

        if (!active)
        {
            SetInBeam(false);
            return;
        }

        float phase = period > 0.01f ? (Time.time / period) * Mathf.PI * 2f : 0f;
        CurrentYaw = Mathf.Sin(phase) * sweepDegrees;

        if (bandPivot != null)
        {
            bandPivot.transform.rotation = Quaternion.Euler(0f, CurrentYaw, 0f);
        }

        Sweep();
    }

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

    // ---------------- 可视化 ----------------

    private void BuildVisuals()
    {
        if (built || eye == null) return;
        built = true;

        Physics.SyncTransforms();
        int groundMask = LayerMask.GetMask("Ground");
        Vector3 origin = eye.position;
        Vector3 baseDir = BaseDir();

        // ── 1) 地面光斑：挂在只绕 Y 旋转的枢轴上，随扫描角左右移动 ──
        bandPivot = new GameObject("Laser_GroundBand");
        bandPivot.transform.position = origin;

        int steps = 14;
        Vector3[] verts = new Vector3[steps + 2];
        int[] tris = new int[steps * 3];
        verts[0] = Vector3.zero;

        for (int i = 0; i <= steps; i++)
        {
            float a = Mathf.Lerp(-bandHalfAngle, bandHalfAngle, (float)i / steps);
            Vector3 d = Quaternion.AngleAxis(a, Vector3.up) * baseDir;
            Vector3 wp = origin + d * beamLength;

            RaycastHit h;
            if (Physics.Raycast(wp + Vector3.up * 6f, Vector3.down, out h, 140f, groundMask, QueryTriggerInteraction.Ignore))
            {
                wp = h.point + Vector3.up * 0.05f;
            }
            verts[i + 1] = bandPivot.transform.InverseTransformPoint(wp);
        }

        for (int i = 0; i < steps; i++)
        {
            tris[i * 3] = 0;
            tris[i * 3 + 1] = i + 1;
            tris[i * 3 + 2] = i + 2;
        }

        Mesh bandMesh = new Mesh();
        bandMesh.vertices = verts;
        bandMesh.triangles = tris;
        bandMesh.RecalculateNormals();
        bandMesh.RecalculateBounds();

        MeshFilter mf = bandPivot.AddComponent<MeshFilter>();
        mf.sharedMesh = bandMesh;
        MeshRenderer mr = bandPivot.AddComponent<MeshRenderer>();
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        mr.receiveShadows = false;
        Shader shader = Shader.Find("Sprites/Default");
        if (shader != null)
        {
            Material m = new Material(shader);
            m.color = bandColor;
            mr.material = m;
        }

        // ── 2) 柱影（静态，压在光斑上面）──
        BuildShadows(origin, groundMask);

        // ── 3) 旧细线默认关闭 ──
        if (!showBeamLine)
        {
            foreach (LineRenderer lr in GetComponentsInChildren<LineRenderer>(true)) lr.enabled = false;
        }
    }

    private void BuildShadows(Vector3 origin, int groundMask)
    {
        if (shadowRects == null || shadowRects.Length == 0) return;

        shadowRoot = new GameObject("Laser_GroundShadows");
        List<Vector3> sVerts = new List<Vector3>();
        List<int> sTris = new List<int>();

        Vector2 e2 = new Vector2(origin.x, origin.z);

        foreach (Rect r in shadowRects)
        {
            Vector2[] corners =
            {
                new Vector2(r.xMin, r.yMin), new Vector2(r.xMax, r.yMin),
                new Vector2(r.xMax, r.yMax), new Vector2(r.xMin, r.yMax),
            };

            float minA = float.MaxValue, maxA = float.MinValue;
            Vector2 s1 = corners[0], s2 = corners[2];
            foreach (Vector2 c in corners)
            {
                float ang = Mathf.Atan2(c.y - e2.y, c.x - e2.x);
                if (ang < minA) { minA = ang; s1 = c; }
                if (ang > maxA) { maxA = ang; s2 = c; }
            }

            float L = beamLength * 1.6f;
            Vector2 d1 = (s1 - e2).normalized;
            Vector2 d2 = (s2 - e2).normalized;
            Vector2 f1 = s1 + d1 * L;
            Vector2 f2 = s2 + d2 * L;

            Vector2[] poly = { s1, s2, f2, f1 };
            int baseIdx = sVerts.Count;

            foreach (Vector2 q2 in poly)
            {
                Vector3 q = new Vector3(q2.x, 0f, q2.y);
                RaycastHit h;
                if (Physics.Raycast(new Vector3(q.x, origin.y + 10f, q.z), Vector3.down, out h, 140f, groundMask, QueryTriggerInteraction.Ignore))
                {
                    q.y = h.point.y + 0.09f;
                }
                sVerts.Add(q);
            }

            sTris.Add(baseIdx); sTris.Add(baseIdx + 1); sTris.Add(baseIdx + 2);
            sTris.Add(baseIdx); sTris.Add(baseIdx + 2); sTris.Add(baseIdx + 3);
        }

        if (sVerts.Count == 0) return;

        Mesh smesh = new Mesh();
        smesh.vertices = sVerts.ToArray();
        smesh.triangles = sTris.ToArray();
        smesh.RecalculateNormals();
        smesh.RecalculateBounds();

        MeshFilter smf = shadowRoot.AddComponent<MeshFilter>();
        smf.sharedMesh = smesh;
        MeshRenderer smr = shadowRoot.AddComponent<MeshRenderer>();
        smr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        smr.receiveShadows = false;
        Shader sshader = Shader.Find("Sprites/Default");
        if (sshader != null)
        {
            Material sm = new Material(sshader);
            sm.color = shadowColor;
            smr.material = sm;
        }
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
