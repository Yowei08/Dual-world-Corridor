// LaserCoverMechanism.cs
// 异面掩体潜行（对应策划案 5.3-1 / 交接表 3.01）
//
// 玩法（策划定稿）：
//   - 激光眼在地面打出【左右扫动的红色光斑】，站进红色 = 被扫中 → 回退到本关起点
//   - 每根柱子背离机械眼的一侧有一个【方形安全区】（绿色地面块），
//     站在安全区里绝对不会被扫到
// 判定特意做成"区域判定"，不做实时遮挡计算，避免边界抖动。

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
    [Tooltip("光斑采样精度")]
    public int bandSamples = 16;

    [Header("引用")]
    public Transform eye;
    public Transform player;
    [Tooltip("2D 玩家（回退时一起挪）")]
    public Transform player2D;
    public LayerMask blockMask = ~0;

    [Header("表现")]
    public Color bandColor = new Color(1f, 0.16f, 0.16f, 0.38f);
    public Color safeColor = new Color(0.2f, 1f, 0.45f, 0.55f);
    public bool showBand = true;
    [Tooltip("旧的细激光线（已废）")]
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
    public bool PlayerInSafeZone { get; private set; }
    public float CurrentYaw { get; private set; }

    private GameObject bandGo;
    private Mesh bandMesh;
    private GameObject safeRoot;
    private bool built;

    /// <summary>安全区（世界 XZ 矩形）。必须是 public 才会被场景序列化！</summary>
    public Rect[] safeZones;
    [Tooltip("整段走廊的矩形危险区（XZ）。有值时用矩形判定，不再用夹角，防止贴墙绕过")]
    public Rect dangerZone;

    private float nextHitTime;
    private float invulnerableUntil;
    private bool wasInBeam;

    public void SetSafeZones(Rect[] zones) { safeZones = zones; }

    private void Awake()
    {
        if (onPlayerHit == null) onPlayerHit = new UnityEvent();
        if (onPlayerSafe == null) onPlayerSafe = new UnityEvent();

        if (eye == null) Debug.LogError("[LaserCover] eye 没接", this);
    }

    private void Start()
    {
        if (showBand) BuildVisuals();

        Debug.Log("[LaserCover] 安全区 " + (safeZones == null ? 0 : safeZones.Length) + " 个"
            + (safeZones != null && safeZones.Length > 0 ? "，第一个中心 (" + safeZones[0].center.x.ToString("F1") + ", " + safeZones[0].center.y.ToString("F1") + ")" : "（没读到数据！）"));
    }

    private void Update()
    {
        bool active = DimensionState.ActiveIn(beamIn);

        if (bandGo != null && bandGo.activeSelf != active) bandGo.SetActive(active);
        if (safeRoot != null && safeRoot.activeSelf != active) safeRoot.SetActive(active);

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

    // ---------------- 判定 ----------------

    private void Sweep()
    {
        if (eye == null || player == null) return;

        Vector3 origin = eye.position;
        Vector3 baseDir = BaseDir();

        Vector3 toPlayer = player.position - origin;
        float dist = toPlayer.magnitude;

        Vector2 p2 = new Vector2(player.position.x, player.position.z);

        // ① 安全区：站进去直接安全
        PlayerInSafeZone = InAnySafeZone(p2);
        if (PlayerInSafeZone)
        {
            SetInBeam(false);
            return;
        }

        // ② 是否在光斑夹角内
        bool inBand = false;

        // ① 扇形光斑判定（原有规则）
        if (dist > 0.2f && dist <= beamLength)
        {
            float angle = Vector3.SignedAngle(baseDir, toPlayer, Vector3.up);
            inBand = Mathf.Abs(Mathf.DeltaAngle(angle, CurrentYaw)) <= bandHalfAngle;
        }

        // ② 机械眼一侧的条带永远算危险（防止贴着机械眼那侧绕过光斑直接跳关）
        if (!inBand && dangerZone.width > 0.1f && dangerZone.height > 0.1f)
        {
            inBand = dangerZone.Contains(new Vector2(player.position.x, player.position.z));
        }

        SetInBeam(inBand);

        if (inBand && Time.time >= nextHitTime)
        {
            ApplyHit(baseDir);
            Debug.Log("[LaserCover] 玩家站在红色光斑里被扫中（光斑角 " + CurrentYaw.ToString("F1") + "°）");
        }
    }

    private bool InAnySafeZone(Vector2 p)
    {
        if (safeZones == null) return false;
        foreach (Rect r in safeZones)
        {
            if (r.Contains(p)) return true;
        }
        return false;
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

        // 光斑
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

        // 安全区绿色地面块
        BuildSafeZoneVisuals();

        if (!showBeamLine)
        {
            foreach (LineRenderer lr in GetComponentsInChildren<LineRenderer>(true)) lr.enabled = false;
        }
    }

    private void BuildSafeZoneVisuals()
    {
        if (safeZones == null || safeZones.Length == 0) return;

        safeRoot = new GameObject("Laser_SafeZones");
        int groundMask = LayerMask.GetMask("Ground");

        List<Vector3> verts = new List<Vector3>();
        List<int> tris = new List<int>();

        foreach (Rect r in safeZones)
        {
            Vector2[] corners =
            {
                new Vector2(r.xMin, r.yMin), new Vector2(r.xMax, r.yMin),
                new Vector2(r.xMax, r.yMax), new Vector2(r.xMin, r.yMax),
            };

            int baseIdx = verts.Count;
            foreach (Vector2 c in corners)
            {
                float y = 0f;
                RaycastHit h;
                if (Physics.Raycast(new Vector3(c.x, 60f, c.y), Vector3.down, out h, 200f, groundMask, QueryTriggerInteraction.Ignore))
                {
                    y = h.point.y + 0.07f;
                }
                verts.Add(new Vector3(c.x, y, c.y));
            }

            tris.Add(baseIdx); tris.Add(baseIdx + 1); tris.Add(baseIdx + 2);
            tris.Add(baseIdx); tris.Add(baseIdx + 2); tris.Add(baseIdx + 3);
        }

        Mesh mesh = new Mesh();
        mesh.vertices = verts.ToArray();
        mesh.triangles = tris.ToArray();
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();

        MeshFilter mf = safeRoot.AddComponent<MeshFilter>();
        mf.sharedMesh = mesh;
        MeshRenderer mr = safeRoot.AddComponent<MeshRenderer>();
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        mr.receiveShadows = false;
        Shader shader = Shader.Find("Sprites/Default");
        if (shader != null)
        {
            Material m = new Material(shader);
            m.color = safeColor;
            mr.material = m;
        }
    }

    /// <summary>红色地面光斑：随扫描角左右移动的扇形。</summary>
    private void RebuildBand()
    {
        if (eye == null) return;

        Vector3 origin = eye.position;
        Vector3 baseDir = BaseDir();
        int steps = Mathf.Max(4, bandSamples);
        int groundMask = LayerMask.GetMask("Ground");

        List<Vector3> verts = new List<Vector3>(steps + 2);
        List<int> tris = new List<int>(steps * 3);
        verts.Add(origin);

        for (int i = 0; i <= steps; i++)
        {
            float a = CurrentYaw + Mathf.Lerp(-bandHalfAngle, bandHalfAngle, (float)i / steps);
            Vector3 dir3 = Quaternion.AngleAxis(a, Vector3.up) * baseDir;
            Vector3 wp = origin + dir3 * beamLength;

            RaycastHit h;
            if (Physics.Raycast(wp + Vector3.up * 6f, Vector3.down, out h, 160f, groundMask, QueryTriggerInteraction.Ignore))
            {
                wp = h.point + Vector3.up * 0.05f;
            }
            verts.Add(wp);
        }

        for (int i = 0; i < steps; i++)
        {
            tris.Add(0); tris.Add(i + 1); tris.Add(i + 2);
        }

        bandMesh.Clear();
        bandMesh.SetVertices(verts);
        bandMesh.SetTriangles(tris, 0);
        bandMesh.RecalculateNormals();
        bandMesh.RecalculateBounds();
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
}
