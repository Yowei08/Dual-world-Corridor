// LaserCoverMechanism.cs
// 异面掩体潜行（对应策划案 5.3-1 / 交接表 3.01）
//
// 判定来自射线：机械眼来回扫，射线第一个命中的东西决定结果。
//   - 先打到掩体 -> 安全（掩体是 DimensionCover，按维度开关碰撞）
//   - 先打到玩家 -> 命中，交给 onPlayerHit（扣血/重置）
// 所以「躲在柱子后面」不是 if 判断出来的，是物理学出来的。

using UnityEngine;
using UnityEngine.Events;

public class LaserCoverMechanism : MonoBehaviour
{
    [Header("规则")]
    [Tooltip("激光只在 3D 现实里存在")]
    public DimensionMode beamIn = DimensionMode.Present3D;
    [Tooltip("左右扫描幅度（度）")]
    public float sweepDegrees = 35f;
    [Tooltip("一个完整来回的秒数")]
    public float period = 5f;
    public float beamLength = 22f;
    [Tooltip("命中后的冷却，避免一帧扣好几格血")]
    public float hitCooldown = 1.2f;

    [Header("引用")]
    public Transform eye;
    public Transform player;
    public LineRenderer beam;
    public LayerMask blockMask = ~0;

    [Header("表现")]
    public Color safeColor = new Color(0.95f, 0.25f, 0.25f, 0.75f);
    public Color hitColor = new Color(1f, 0.1f, 0.1f, 1f);
    [Tooltip("扫掠范围扇面（预警区，半透明红）")]
    public Color fanColor = new Color(1f, 0.15f, 0.15f, 0.16f);
    public bool showFan = true;

    [Header("命中反馈")]
    [Tooltip("被扫到时沿光束反方向击退的距离（米）")]
    public float knockback = 3f;
    [Tooltip("击退后的无敌时间，避免同一束光连击")]
    public float invulnerableTime = 1f;
    [Tooltip("可选：击退失败时的兜底回位点")]
    public Transform respawnPoint;

    [Header("重置")]
    [Tooltip("命中后直接把玩家送回本关起点（respawnPoint），不再只击退")]
    public bool respawnToCheckpointOnHit = false;
    [Tooltip("2D 玩家（回退时一起挪，保持两个世界一致）")]
    public Transform player2D;

    [Header("事件")]
    public UnityEvent onPlayerHit;
    public UnityEvent onPlayerSafe;

    public bool PlayerInBeam { get; private set; }

    private float nextHitTime;
    private float invulnerableUntil;
    private bool wasInBeam;
    private GameObject fan;
    private bool fanBuilt;

    private void Start()
    {
        if (showFan) BuildFan();
    }

    /// <summary>
    /// 扫掠扇面：从眼到地面的半透明扇形（±sweepDegrees），让玩家一眼看清危险区。
    /// 光束线在其中来回扫；扇面只是预警显示，判定仍是光束线。
    /// </summary>
    private void BuildFan()
    {
        if (eye == null || fanBuilt) return;
        fanBuilt = true;

        fan = new GameObject("Laser_Fan");
        fan.transform.SetParent(null, false);   // 挂场景根：Mesh 顶点是世界坐标，不能继承 rig 的旋转
        MeshFilter mf = fan.AddComponent<MeshFilter>();
        MeshRenderer mr = fan.AddComponent<MeshRenderer>();
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        mr.receiveShadows = false;

        Shader shader = Shader.Find("Sprites/Default");
        if (shader != null)
        {
            Material m = new Material(shader);
            Color c = fanColor;
            c.a = Mathf.Max(fanColor.a, 0.25f);   // 太淡看不见
            m.color = c;
            mr.material = m;
        }

        Physics.SyncTransforms();

        Vector3 apex = eye.position;
        Vector3 baseDir = eye.parent != null ? eye.parent.forward : eye.forward;
        baseDir.y = 0f;
        if (baseDir.sqrMagnitude < 0.001f) baseDir = Vector3.forward;
        baseDir.Normalize();

        int steps = 20;
        Vector3[] verts = new Vector3[steps + 1];
        verts[0] = apex;
        int[] tris = new int[steps * 3];

        int groundMask = LayerMask.GetMask("Ground");   // 弧底贴地面（避开遮光盒/墙）

        for (int i = 0; i <= steps; i++)
        {
            float a = Mathf.Lerp(-sweepDegrees, sweepDegrees, (float)i / steps);
            Vector3 d = Quaternion.AngleAxis(a, Vector3.up) * baseDir;
            Vector3 p = apex + d * beamLength;

            RaycastHit h;
            if (Physics.Raycast(p + Vector3.up * 5f, Vector3.down, out h, 120f, groundMask, QueryTriggerInteraction.Ignore))
            {
                p = h.point + Vector3.up * 0.05f;
            }
            else
            {
                p = new Vector3(p.x, apex.y, p.z);
            }
            verts[i + 1] = p;
        }

        for (int i = 0; i < steps; i++)
        {
            tris[i * 3] = 0;
            tris[i * 3 + 1] = i + 1;
            tris[i * 3 + 2] = i + 2;
        }

        Mesh mesh = new Mesh();
        mesh.vertices = verts;
        mesh.triangles = tris;
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        mf.sharedMesh = mesh;
    }

    private void Awake()
    {
        if (onPlayerHit == null) onPlayerHit = new UnityEvent();
        if (onPlayerSafe == null) onPlayerSafe = new UnityEvent();

        if (eye == null) Debug.LogError("[LaserCover] eye 没接", this);

        if (beam != null)
        {
            beam.useWorldSpace = true;
            beam.positionCount = 2;
        }
        else EnsureBeam();
    }

    /// <summary>没有现成 LineRenderer 时自建一条红色扫描光束（不依赖材质资源）。</summary>
    private void EnsureBeam()
    {
        GameObject go = new GameObject("Laser_Beam");
        go.transform.SetParent(transform, false);
        beam = go.AddComponent<LineRenderer>();
        beam.useWorldSpace = true;
        beam.positionCount = 2;
        beam.widthMultiplier = 0.15f;
        beam.numCapVertices = 2;
        Shader shader = Shader.Find("Sprites/Default");
        if (shader == null) shader = Shader.Find("Unlit/Color");
        if (shader != null)
        {
            Material m = new Material(shader);
            m.color = safeColor;
            beam.material = m;
        }
        beam.startColor = safeColor;
        beam.endColor = safeColor;
        beam.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        beam.receiveShadows = false;
    }

    private void Update()
    {
        bool active = DimensionState.ActiveIn(beamIn);

        if (beam != null) beam.enabled = active;

        if (!active)
        {
            SetInBeam(false);
            return;
        }

        if (eye != null)
        {
            float phase = period > 0.01f ? (Time.time / period) * Mathf.PI * 2f : 0f;
            float yaw = Mathf.Sin(phase) * sweepDegrees;
            eye.localRotation = Quaternion.Euler(0f, yaw, 0f);
        }

        Sweep();
    }

    private void Sweep()
    {
        if (eye == null || player == null) return;

        Vector3 origin = eye.position;
        Vector3 baseDir = eye.parent != null ? eye.parent.forward : eye.forward;
        baseDir.y = 0f;
        if (baseDir.sqrMagnitude < 0.001f) baseDir = Vector3.forward;
        baseDir.Normalize();

        // ── 判定：整个扇面都是危险区（策划口径）──
        // 玩家在扇形夹角内 + 射程内，且眼到玩家连线没被掩体/墙挡住 → 被扫中
        Vector3 toPlayer = player.position - origin;
        float dist = toPlayer.magnitude;

        bool inFan = false;
        if (dist > 0.2f && dist <= beamLength)
        {
            float angle = Vector3.SignedAngle(baseDir, toPlayer, Vector3.up);
            inFan = Mathf.Abs(angle) <= sweepDegrees;
        }

        bool hitPlayer = false;
        if (inFan)
        {
            Vector3 dirTo = toPlayer.normalized;
            RaycastHit blockHit;
            if (Physics.Raycast(origin, dirTo, out blockHit, dist, blockMask, QueryTriggerInteraction.Ignore))
            {
                // 先打到别的东西（柱子遮光盒/墙）= 玩家在阴影里，安全
                hitPlayer = IsPlayer(blockHit.collider.transform);
            }
            else
            {
                hitPlayer = true;
            }
        }

        // ── 表现：亮线在扇面内来回扫（装饰，判定不依赖它）──
        if (eye != null)
        {
            float phase = period > 0.01f ? (Time.time / period) * Mathf.PI * 2f : 0f;
            float yaw = Mathf.Sin(phase) * sweepDegrees;
            eye.localRotation = Quaternion.Euler(0f, yaw, 0f);

            Vector3 lineEnd = origin + eye.forward * beamLength;
            RaycastHit lineHit;
            if (Physics.Raycast(origin, eye.forward, out lineHit, beamLength, blockMask, QueryTriggerInteraction.Ignore))
            {
                lineEnd = lineHit.point;
            }

            if (beam != null)
            {
                beam.SetPosition(0, origin);
                beam.SetPosition(1, lineEnd);
                Color c = hitPlayer ? hitColor : safeColor;
                beam.startColor = c;
                beam.endColor = c;
            }
        }

        SetInBeam(hitPlayer);

        if (hitPlayer && Time.time >= nextHitTime)
        {
            ApplyHit(baseDir);
            Debug.Log("[LaserCover] 玩家在扇形危险区内被扫中");
        }
    }

    /// <summary>被扫到：沿光束反方向把玩家击退（展厅里的"伤害"替代）。</summary>
    private void ApplyHit(Vector3 beamDirection)
    {
        nextHitTime = Time.time + Mathf.Max(0.2f, invulnerableTime);
        invulnerableUntil = Time.time + Mathf.Max(0.2f, invulnerableTime);

        if (player != null)
        {
            CharacterController cc = player.GetComponent<CharacterController>();

            Vector3 dir = -beamDirection;
            dir.y = 0f;
            if (dir.sqrMagnitude < 0.0001f) dir = Vector3.back;
            dir.Normalize();

            if (cc != null) cc.enabled = false;

            Vector3 target = player.position + dir * knockback;
            target.y = Mathf.Max(target.y, 0.05f);

            if (respawnToCheckpointOnHit && respawnPoint != null)
            {
                // 策划要求：扫到人 = 回退到本关起点
                target = respawnPoint.position;
                Debug.Log("[LaserCover] 被扫中 → 玩家回退到本关起点 " + target.ToString("F1"));
            }
            else if (knockback <= 0f && respawnPoint != null) target = respawnPoint.position;

            player.position = target;

            // 回退时把 2D 玩家也挪过去，两个世界的 X 保持一致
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
}
