// LaserCoverMechanism.cs
// 异面掩体潜行（对应策划案 5.3-1 / 交接表 3.01）
//
// 玩法（策划定稿）：
//   - 激光眼在地面打出【左右扫动的红色光斑】，站进红色 = 被扫中 → 回退到本关起点
//   - 每根柱子背离机械眼的一侧有一个【方形安全区】（绿色地面块），
//     站在安全区里绝对不会被扫到
// 判定特意做成"区域判定"，不做实时遮挡计算，避免边界抖动。
//
// 表现（红外扫描清晰化）：
//   ① 贴地扇形   —— 范围提示，半透明红，逐点贴合地面（多层台阶也不会翘到半空）
//   ② 扫描锋面   —— 外弧一条亮线，"扫描推进到哪了"最容易读
//   ③ 投射光束   —— 从机械眼连到地面的锥形光柱，暗背景更有体积感
//   判定仍只用 CurrentYaw / bandHalfAngle / beamLength / dangerZone，表现不影响玩法。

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
    [Tooltip("贴地扫描扇形的颜色（半透明红，范围提示）")]
    public Color bandColor = new Color(1f, 0.16f, 0.16f, 0.38f);
    public Color safeColor = new Color(0.2f, 1f, 0.45f, 0.55f);
    public bool showBand = true;
    [Tooltip("旧的细激光线（已废）")]
    public bool showBeamLine = false;

    [Header("红外扫描（清晰化）")]
    [Tooltip("扫描锋面弧线颜色：扫描推进到哪就看这条线")]
    public Color scanFrontColor = new Color(1f, 0.45f, 0.18f, 0.95f);
    [Tooltip("从机械眼连到地面的投射光束颜色（加法混合，暗背景才发光）")]
    public Color scanBeamColor = new Color(1.5f, 0.18f, 0.10f, 0.5f);
    [Tooltip("画投射光束")]
    public bool showScanBeam = true;
    [Tooltip("锋面弧线宽度（米）")]
    public float scanFrontWidth = 0.24f;
    [Tooltip("锋面亮度脉动幅度（0 = 不脉动）")]
    public float pulseAmount = 0.18f;
    [Tooltip("脉动频率（次/秒）")]
    public float pulseSpeed = 2.6f;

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
    private Material bandMat;

    private LineRenderer scanFront;
    private Material frontMat;

    private GameObject beamGo;
    private Mesh beamMesh;
    private Material beamMat;

    private GameObject safeRoot;
    private bool built;

    // 每帧重建网格用的缓存（避免 GC）
    private readonly List<Vector3> _verts = new List<Vector3>(64);
    private readonly List<int> _tris = new List<int>(128);
    private readonly List<Color> _cols = new List<Color>(64);
    private readonly List<Vector3> _line = new List<Vector3>(64);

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
        if (scanFront != null && scanFront.gameObject.activeSelf != active) scanFront.gameObject.SetActive(active);
        if (beamGo != null && beamGo.activeSelf != active) beamGo.SetActive(active);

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

        // 先把场景里原有的线记下来：后面按 showBeamLine 关掉，不能连新锋面一起关
        LineRenderer[] legacyLines = GetComponentsInChildren<LineRenderer>(true);

        // ① 贴地扫描扇形（范围）
        bandGo = new GameObject("Laser_GroundBand");
        MeshFilter mf = bandGo.AddComponent<MeshFilter>();
        bandMesh = new Mesh();
        bandMesh.MarkDynamic();
        mf.sharedMesh = bandMesh;
        AddRenderer(bandGo, bandColor, false, out bandMat);

        // ② 扫描锋面（贴地外弧一条亮线）
        GameObject frontGo = new GameObject("Laser_ScanFront");
        scanFront = frontGo.AddComponent<LineRenderer>();
        scanFront.useWorldSpace = true;
        scanFront.loop = false;
        scanFront.numCapVertices = 2;
        scanFront.numCornerVertices = 4;
        scanFront.textureMode = LineTextureMode.Stretch;
        scanFront.startWidth = scanFrontWidth;
        scanFront.endWidth = scanFrontWidth;
        scanFront.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        scanFront.receiveShadows = false;
        frontMat = CreateFxMaterial(scanFrontColor, false);
        if (frontMat != null) scanFront.material = frontMat;

        // ③ 投射光束（眼 → 地面，暗背景发光）
        if (showScanBeam)
        {
            beamGo = new GameObject("Laser_ScanBeam");
            MeshFilter bmf = beamGo.AddComponent<MeshFilter>();
            beamMesh = new Mesh();
            beamMesh.MarkDynamic();
            bmf.sharedMesh = beamMesh;
            AddRenderer(beamGo, scanBeamColor, true, out beamMat);
        }

        // 安全区绿色地面块
        BuildSafeZoneVisuals();

        if (!showBeamLine)
        {
            foreach (LineRenderer lr in legacyLines)
            {
                if (lr != null && lr != scanFront) lr.enabled = false;
            }
        }
    }

    private void AddRenderer(GameObject go, Color color, bool additive, out Material mat)
    {
        MeshRenderer mr = go.AddComponent<MeshRenderer>();
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        mr.receiveShadows = false;

        mat = CreateFxMaterial(color, additive);
        if (mat != null) mr.material = mat;
    }

    /// <summary>
    /// 特效材质：优先用手绘风 HDR 特效 shader；找不到退回 Sprites/Default。
    /// 贴地层一律半透明混合 —— 这块场地是亮白地面，加法混合会被冲成白线，红色就没了。
    /// </summary>
    private static Material CreateFxMaterial(Color color, bool additive)
    {
        Shader shader = Shader.Find("DualWorld/VFX/HandDrawn");

        if (shader != null)
        {
            Material m = new Material(shader);
            m.SetColor("_Color", color);
            m.SetFloat("_Intensity", 1f);
            m.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", (float)(additive ? UnityEngine.Rendering.BlendMode.One : UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha));
            m.renderQueue = 3000;
            return m;
        }

        Shader fallback = Shader.Find("Sprites/Default");
        if (fallback == null) return null;

        Material fm = new Material(fallback);
        fm.color = color;
        return fm;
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

    /// <summary>
    /// 红外扫描的三层表现（全部贴地，随扫描角左右扫）：
    ///   ① 扇形：逐点贴各自的地面（这块场地是多层台阶，眼睛下方 15m、房间 19m 都有地面），
    ///           打空的点沿用上一个成功高度 —— 否则会翘到眼睛高度、变成一张斜的穿墙面。
    ///   ② 锋面：外弧一条亮线，扫描推进到哪一眼就看出来。
    ///   ③ 光束：眼 → 地面的锥形光柱。
    /// </summary>
    private void RebuildBand()
    {
        if (eye == null || bandMesh == null) return;

        Vector3 origin = eye.position;
        Vector3 baseDir = BaseDir();
        int steps = Mathf.Max(6, bandSamples);

        float carryY = SampleGroundY(origin, baseDir, beamLength * 0.6f);

        // ① 贴地扇形
        _verts.Clear();
        _tris.Clear();
        _cols.Clear();

        _verts.Add(new Vector3(origin.x, carryY + 0.06f, origin.z));
        _cols.Add(Color.white);

        for (int i = 0; i <= steps; i++)
        {
            float a = CurrentYaw + Mathf.Lerp(-bandHalfAngle, bandHalfAngle, (float)i / steps);
            Vector3 dir3 = Quaternion.AngleAxis(a, Vector3.up) * baseDir;
            Vector3 p = origin + dir3 * beamLength;

            carryY = GroundYAt(p, carryY);
            _verts.Add(new Vector3(p.x, carryY + 0.05f, p.z));
            _cols.Add(Color.white);
        }

        for (int i = 0; i < steps; i++)
        {
            _tris.Add(0); _tris.Add(i + 1); _tris.Add(i + 2);
        }

        bandMesh.Clear();
        bandMesh.SetVertices(_verts);
        bandMesh.SetTriangles(_tris, 0);
        // ★ 顶点色必须给 ★ 手绘特效 shader 会乘 IN.color，缺这个通道时 D3D 传的是 (0,0,0,0)，
        //   整块扇形会画成全透明 —— 看起来就是"光斑根本没画出来"。
        bandMesh.SetColors(_cols);
        bandMesh.RecalculateBounds();

        // ② 锋面弧线（同样逐点贴地）
        if (scanFront != null)
        {
            float frontY = SampleGroundY(origin, baseDir, beamLength * 0.6f);

            _line.Clear();
            for (int i = 0; i <= steps; i++)
            {
                float a = CurrentYaw + Mathf.Lerp(-bandHalfAngle, bandHalfAngle, (float)i / steps);
                Vector3 dir3 = Quaternion.AngleAxis(a, Vector3.up) * baseDir;
                Vector3 p = origin + dir3 * beamLength;

                frontY = GroundYAt(p, frontY);
                _line.Add(new Vector3(p.x, frontY + 0.09f, p.z));
            }

            scanFront.positionCount = _line.Count;
            scanFront.SetPositions(_line.ToArray());
            scanFront.startWidth = scanFrontWidth;
            scanFront.endWidth = scanFrontWidth;
        }

        // ③ 投射光束
        if (beamGo != null && beamMesh != null)
        {
            Vector3 fwd = Quaternion.AngleAxis(CurrentYaw, Vector3.up) * baseDir;
            Vector3 right = Vector3.Cross(Vector3.up, fwd).normalized;
            float farW = Mathf.Tan(Mathf.Max(0.5f, bandHalfAngle) * Mathf.Deg2Rad) * beamLength;

            Vector3 nearL = origin - right * 0.12f;
            Vector3 nearR = origin + right * 0.12f;
            Vector3 farC = origin + fwd * beamLength;
            float farY = GroundYAt(farC, carryY);
            Vector3 farL = new Vector3(farC.x, farY, farC.z) - right * farW;
            Vector3 farR = new Vector3(farC.x, farY, farC.z) + right * farW;

            _verts.Clear();
            _tris.Clear();
            _cols.Clear();
            _verts.Add(nearL); _verts.Add(nearR); _verts.Add(farR); _verts.Add(farL);
            _cols.Add(Color.white); _cols.Add(Color.white); _cols.Add(Color.white); _cols.Add(Color.white);
            _tris.Add(0); _tris.Add(1); _tris.Add(2);
            _tris.Add(0); _tris.Add(2); _tris.Add(3);

            beamMesh.Clear();
            beamMesh.SetVertices(_verts);
            beamMesh.SetTriangles(_tris, 0);
            beamMesh.SetColors(_cols);
            beamMesh.RecalculateBounds();

            beamGo.SetActive(true);
        }

        // 亮度脉动（只改材质颜色，不动几何）
        float pulse = 1f + (pulseAmount > 0f ? Mathf.Sin(Time.time * pulseSpeed) * pulseAmount : 0f);
        Tint(bandMat, bandColor, 1f);
        Tint(frontMat, scanFrontColor, pulse);

        bandGo.SetActive(true);
        if (scanFront != null) scanFront.gameObject.SetActive(true);
    }

    /// <summary>材质着色：兼容 HDR 特效 shader 与 Sprites/Default（都吃 _Color）。</summary>
    private static void Tint(Material mat, Color c, float pulse)
    {
        if (mat == null) return;

        Color cc = c;
        cc.a *= pulse;

        if (mat.HasProperty("_Color")) mat.SetColor("_Color", cc);
        if (mat.HasProperty("_Intensity")) mat.SetFloat("_Intensity", Mathf.Max(0.01f, pulse));
    }

    /// <summary>
    /// 采样扫描中线上的地面高度：沿线取几个点，返回第一个打中的高度；
    /// 全打空才退回"眼睛往下 5 米"，保证永远有一个可用的水平面（不会翘到眼睛那一层）。
    /// </summary>
    private float SampleGroundY(Vector3 origin, Vector3 baseDir, float distance)
    {
        int groundMask = LayerMask.GetMask("Ground");
        if (groundMask == 0) return origin.y - 5f;

        float d = Mathf.Max(1f, distance);

        for (int i = 0; i < 5; i++)
        {
            Vector3 p = origin + baseDir * (d * (0.45f + 0.14f * i));
            RaycastHit h;
            if (Physics.Raycast(p + Vector3.up * 6f, Vector3.down, out h, 160f, groundMask, QueryTriggerInteraction.Ignore))
            {
                return h.point.y;
            }
        }

        return origin.y - 5f;
    }

    /// <summary>单点贴地：打中就用命中高度，打空沿用 fallbackY（上一个好点的高度）。</summary>
    private float GroundYAt(Vector3 p, float fallbackY)
    {
        int groundMask = LayerMask.GetMask("Ground");
        if (groundMask == 0) return fallbackY;

        RaycastHit h;
        if (Physics.Raycast(p + Vector3.up * 6f, Vector3.down, out h, 160f, groundMask, QueryTriggerInteraction.Ignore))
        {
            return h.point.y;
        }
        return fallbackY;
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
