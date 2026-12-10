// ChainWeightMechanism.cs
// 跨墙砍链砸配重（对应策划案 5.2-1 / 交接表 2.01）
//
// 谜题链：2D 只能观察对位 -> 切回 3D -> 站到断链点挥刃 -> 配重落下 -> 压板 -> 开门
// 判定全部来自几何与物理，不写「按 E 就断链」这种开关。

using UnityEngine;
using UnityEngine.Events;

public class ChainWeightMechanism : MonoBehaviour, GetHit
{
    [Header("规则")]
    [Tooltip("只有在这个维度才砍得断（策划要求：2D 检修台只能看，砍链只放 3D）")]
    public DimensionMode cuttableIn = DimensionMode.Present3D;

    [Header("引用")]
    public Rigidbody weight;
    public Transform plateTop;
    public MechanismPlate plate;
    [Tooltip("重物在 2D 世界的投影（切 2D 时落到 2D 压力板上）")]
    public Transform weight2D;
    [Tooltip("2D 压力板：只有它被压下才算过关")]
    public MechanismPlate2D plate2D;
    public Transform chainVisual;
    [Tooltip("额外需要一起隐藏的表现物件（例如 A2_3D_Cuttable_Chain_01 这类可见链环）")]
    public Transform[] extraVisuals;

    [Header("表现")]
    public float landTolerance = 0.4f;
    [Tooltip("落地后压板仍未判定时的兜底延时（秒）")]
    public float forceSolveDelay = 1f;

    [Header("事件")]
    public UnityEvent onCut;
    public UnityEvent onLanded;
    public UnityEvent onSolved;

    public bool IsCut { get; private set; }
    public bool HasLanded { get; private set; }
    public bool IsSolved { get; private set; }

    private FixedJoint joint;

    private void Awake()
    {
        // AddComponent 创建的组件不会自动实例化 UnityEvent 字段
        if (onCut == null) onCut = new UnityEvent();
        if (onLanded == null) onLanded = new UnityEvent();
        if (onSolved == null) onSolved = new UnityEvent();

        if (weight != null)
        {
            joint = weight.GetComponent<FixedJoint>();
            if (joint == null)
            {
                // 没有关节时把配重先托住，避免开局就掉
                weight.isKinematic = true;
                weight.useGravity = false;
            }
        }

        if (weight == null) Debug.LogError("[ChainWeight] weight 没接", this);
        if (plateTop == null) Debug.LogError("[ChainWeight] plateTop 没接", this);

        // 记录起始高度：2D 投影按同一下落量跟随
        if (weight != null) weightStartY = weight.position.y;
        if (weight2D != null)
        {
            weight2DStartY = weight2D.position.y;
            Renderer[] rs2 = weight2D.GetComponentsInChildren<Renderer>(true);
            if (rs2.Length > 0)
            {
                Bounds b2 = rs2[0].bounds;
                for (int k = 1; k < rs2.Length; k++) b2.Encapsulate(rs2[k].bounds);
                weight2DHalfHeight = Mathf.Max(0.2f, b2.extents.y);
            }
        }
    }

    /// <summary>被玩家的挥砍命中（本分支的 PlayerAttack 走 GetHit.TakeDamage）。</summary>
    public void TakeDamage(int damage)
    {
        if (IsCut) return;

        if (!DimensionState.ActiveIn(cuttableIn))
        {
            // 2D 里砍不动：这是策划要求的“只能观察”反馈
            Debug.Log("[ChainWeight] 当前维度砍不断这条链，去 3D 的检修台。");
            return;
        }

        Cut();
    }

    /// <summary>GetHit 接口要求的死亡处理：链子没有血量，直接忽略。</summary>
    public void Die() { }

    /// <summary>断链（也可被按钮/调试直接调用）。</summary>
    public void Cut()
    {
        MechanismSounds.PlayChainCut();
        if (IsCut) return;
        IsCut = true;

        if (joint != null)
        {
            Destroy(joint);
            joint = null;
        }

        if (chainVisual != null) chainVisual.gameObject.SetActive(false);

        // 链环 / 下垂段：一起消失，避免砍断后还挂着半截链子
        if (extraVisuals != null)
        {
            foreach (Transform t in extraVisuals)
            {
                if (t != null) t.gameObject.SetActive(false);
            }
        }

        if (weight != null)
        {
            weight.isKinematic = false;
            weight.useGravity = true;
            weight.WakeUp();
        }

        if (onCut != null) onCut.Invoke();
    }

    private Collider weightCollider;
    private float weightStartY;
    private float weight2DStartY;
    private float weight2DHalfHeight = 1f;
    private float landedTime = -1f;
    private float dbgTimer;
    private float last2DHint;
    private float dbg2D;
    private int dbg2DLog;
    private float stillTimer;

    private void Update()
    {
        // 每帧把 3D 重物的下落量同步到 2D 投影（落点由 2D 压力板决定）
        MirrorWeightTo2D();

        // 0) 过关判定：2D 压力板被压下才算（没接 2D 板时才退回 3D 板）
        bool solvedByPlate = plate2D != null ? plate2D.IsPressed : (plate != null && plate.IsPressed);
        if (!IsSolved && solvedByPlate)
        {
            Solve();
            return;
        }

        if (!IsCut || weight == null) return;

        if (weightCollider == null) weightCollider = weight.GetComponentInChildren<Collider>();
        float bottom = weightCollider != null ? weightCollider.bounds.min.y : weight.position.y;
        float threshold = PlateSurfaceY() + landTolerance;

        // 1) 落地检测
        if (!HasLanded)
        {
            if (bottom <= threshold)
            {
                Land(bottom, threshold, "底边触面");
            }
            else
            {
                // 兜底：速度接近 0 且持续 1 秒，也视为已落地
                float speed = weight.linearVelocity.magnitude;
                stillTimer = speed < 0.05f ? stillTimer + Time.deltaTime : 0f;
                if (stillTimer >= 1f) Land(bottom, threshold, "静止 1s 兜底");

                dbgTimer += Time.deltaTime;
                if (dbgTimer >= 1f)
                {
                    dbgTimer = 0f;
                    Debug.Log(string.Format(
                        "[ChainWeight] 下落中 pos={0} 底边={1:F2} 阈值={2:F2} 速度={3:F2} 底面物体={4}",
                        weight.position.ToString("F2"), bottom, threshold, speed, HitNameBelow()));
                }
            }
        }

        // 2) 落地后：有 2D 板时必须等玩家切 2D 确认；没接 2D 板才用"已落地"兜底
        if (!IsSolved && HasLanded)
        {
            if (plate2D != null)
            {
                if (Time.time - last2DHint > 4f)
                {
                    last2DHint = Time.time;
                    Debug.Log("[ChainWeight] 配重已落到承接面，切到 2D 让投影压住二维压力板才能开门");
                }
            }
            else
            {
                if (landedTime < 0f) landedTime = Time.time;
                if (Time.time - landedTime >= forceSolveDelay)
                {
                    Debug.LogWarning("[ChainWeight] 已落地，兜底触发开门（没有接 2D 压力板）");
                    Solve();
                }
            }
        }
    }

    /// <summary>把 3D 重物的下落量同步到 2D 投影，落点在 2D 板面停住。</summary>
    private void MirrorWeightTo2D()
    {
        if (weight == null || weight2D == null) return;

        dbg2D += Time.deltaTime;
        if (dbg2D >= 0.5f)
        {
            dbg2D = 0f;
            Debug.Log("[ChainWeight2D] cut=" + IsCut + " 3D底=" + (weightCollider != null && weightCollider.enabled ? weightCollider.bounds.min.y.ToString("F2") : "n/a")
                + " start3D=" + weightStartY.ToString("F2") + " start2D=" + weight2DStartY.ToString("F2")
                + " 2D现在y=" + weight2D.position.y.ToString("F2") + " 半高=" + weight2DHalfHeight.ToString("F2")
                + " 板面y=" + (plate2D != null ? plate2D.surfaceY.ToString("F2") : "null"));
        }

        float targetY = weight2DStartY - (weightStartY - weight.position.y);
        if (plate2D != null) targetY = Mathf.Max(targetY, plate2D.surfaceY + weight2DHalfHeight);

        Vector3 p2 = weight2D.position;
        if (Mathf.Abs(p2.y - targetY) > 0.001f) weight2D.position = new Vector3(p2.x, targetY, p2.z);
    }

    private string HitNameBelow()
    {
        RaycastHit h;
        if (Physics.Raycast(weight.position, Vector3.down, out h, 30f, ~0, QueryTriggerInteraction.Ignore))
            return h.collider.name + "(y=" + h.point.y.ToString("F2") + ")";
        return "下方无碰撞体";
    }

    private void Solve()
    {
        IsSolved = true;
        if (onSolved != null) onSolved.Invoke();
    }

    /// <summary>平台顶面高度（优先用碰撞体上沿，避免把平台中心当顶面）。</summary>
    private float PlateSurfaceY()
    {
        Collider pc = plateTop.GetComponent<Collider>();
        if (pc != null) return pc.bounds.max.y;
        return plateTop.position.y;
    }

    /// <summary>落地：停住、贴到平台面上，保证一定落在压板触发区内。</summary>
    private void Land(float bottom, float threshold, string reason)
    {
        HasLanded = true;
        landedTime = Time.time;

        weight.linearVelocity = Vector3.zero;
        weight.angularVelocity = Vector3.zero;
        weight.isKinematic = true;

        if (weightCollider == null) weightCollider = weight.GetComponentInChildren<Collider>();
        if (weightCollider != null)
        {
            float halfH = weightCollider.bounds.extents.y;
            Vector3 p = weight.position;
            weight.position = new Vector3(p.x, PlateSurfaceY() + halfH + 0.05f, p.z);
        }

        Debug.Log(string.Format("[ChainWeight] 配重落地（{0}）底边 {1:F2} ≤ 阈值 {2:F2} → 贴到 y={3:F2}",
            reason, bottom, threshold, weight.position.y));

        if (onLanded != null) onLanded.Invoke();
    }

    private void OnDrawGizmosSelected()
    {
        if (plateTop != null)
        {
            Gizmos.color = new Color(0.95f, 0.72f, 0.25f, 0.6f);
            Gizmos.DrawWireCube(plateTop.position, new Vector3(1.6f, 0.2f, 1.6f));
        }
    }
}
