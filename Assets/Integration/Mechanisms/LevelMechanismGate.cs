// LevelMechanismGate.cs —— 本关总门：齿轮 + 棱镜 + 压力板 三项全通才开门
// 压力板逻辑（按策划）：
//   2D 板被残影/玩家踩着    → 视为 3D 的 A 板被压住
//   玩家踩 3D 的 C 板
//   A 与 C 同时为真         → 压力板条件成立
// 全部用位置判定（不依赖 OnTrigger 事件），避免触发体漏事件。

using UnityEngine;

[DefaultExecutionOrder(600)]
public class LevelMechanismGate : MonoBehaviour
{
    [Header("齿轮")]
    public LevelGearLever gearLever;

    [Header("棱镜")]
    [Tooltip("旧口径：读棱镜门是否已开。新实现请改用 prismSwitchRef")]
    public MechanismGate prismGate;

    [Tooltip("棱镜开关（PrismSliderSwitch）：填了就按它的锁存 Solved 判定，优先于 prismGate")]
    public PrismSliderSwitch prismSwitchRef;

    [Header("压力板（用 Transform 直接判定）")]
    [Tooltip("2D 那块（残影踩）")]
    public Transform plate2D;

    [Tooltip("3D 的 A 板（由 2D 板带动）")]
    public Transform plate3D_A;

    [Tooltip("3D 的 C 板（玩家自己踩）")]
    public Transform plate3D_C;

    [Header("总门")]
    public MechanismGate masterGate;

    [Tooltip("三项全齐后启用的表现（如塌墙）")]
    public MonoBehaviour revealWhenDone;

    public bool logState = true;

    // 判定高度：板面之上多少米内算站在板上
    public float standHeight = 2.5f;
    public float edgeTolerance = 0.4f;

    [Header("压力板判定范围")]
    [Tooltip("2D 板半径（只比 X/Y，2D 平面放宽一点）")]
    public float plateRadius2D = 3.5f;

    [Tooltip("3D 板半径（X/Z）：必须真的站上去，别放太大")]
    public float plateRadius3D = 1.8f;

    [Tooltip("2D 板高度容差")]
    public float plateHeight2D = 4.0f;

    [Tooltip("3D 板高度容差")]
    public float plateHeight3D = 2.5f;

    private float logTimer;

    public bool GearDone { get { return gearLever != null && (gearLever.Activated || gearLever.IsSpinning); } }

    /// <summary>
    /// 棱镜条件。优先读棱镜开关自己的锁存 Solved（新实现 PrismSliderSwitch）；
    /// 没填 prismSwitchRef 时才退回"棱镜门是否已开"的旧口径。
    /// 上一版把 Act3 的棱镜条件接成 Act1 的 Gate_203_Prism，于是 Act1 的棱镜一解开，
    /// Act3 的棱镜灯也跟着亮了——判据错位，不是表现问题。
    /// </summary>
    public bool PrismDone
    {
        get
        {
            if (prismSwitchRef != null) return prismSwitchRef.Solved;
            return prismGate != null && prismGate.IsOpen;
        }
    }

    private PrismSliderSwitch ResolvePrismSwitch()
    {
        if (prismSwitchResolved) return prismSwitch;
        prismSwitchResolved = true;

        prismSwitch = prismSwitchRef;
        if (prismSwitch == null && prismGate != null)
            prismSwitch = prismGate.GetComponentInParent<PrismSliderSwitch>();

        return prismSwitch;
    }

    /// <summary>
    /// 棱镜"实时对齐"状态（不锁存）。棱镜按设计只在 2D 世界能命中，
    /// 所以 3D 下这里一直是 false，这是正常表现。
    /// </summary>
    public bool PrismAligned
    {
        get
        {
            PrismSliderSwitch sw = ResolvePrismSwitch();
            if (sw == null) return false;
            return sw.IsAligned;
        }
    }

    /// <summary>
    /// 棱镜格子的指示灯：机关完成（锁存，2D 激活后永久成立）或当前正对准，两者满足其一就亮。
    /// 机关没完成、也没对准时必须灭——这是"灯跟着机关走"的唯一口径。
    /// </summary>
    public bool PrismLit
    {
        get { return PrismDone || PrismAligned; }
    }

    private PrismSliderSwitch prismSwitch;
    private bool prismSwitchResolved;

    /// <summary>2D 板被踩 → 视为 A 板被踩；然后 A 与 C 同时成立才算过</summary>
    public bool PlateDone { get { return (OnPlate(plate2D) || OnPlate(plate3D_A)) && OnPlate(plate3D_C); } }

    public bool AllDone { get { return GearDone && PrismDone && PlateDone; } }

    private void Update()
    {
        if (masterGate == null) return;

        if (AllDone)
        {
            if (revealWhenDone != null && !revealWhenDone.enabled) revealWhenDone.enabled = true;
            if (!masterGate.IsOpen) masterGate.Open();
        }
        else if (masterGate.IsOpen)
        {
            masterGate.Close();
        }

        if (logState && Time.time - logTimer > 1f)
        {
            logTimer = Time.time;
            if (GearDone || PrismDone || OnPlate(plate2D) || OnPlate(plate3D_A) || OnPlate(plate3D_C))
                Debug.Log("[LevelGate] 齿轮=" + GearDone + " 棱镜=" + PrismDone
                          + " 压力板(A=" + (OnPlate(plate2D) || OnPlate(plate3D_A)) + " C=" + OnPlate(plate3D_C) + ")"
                          + " → 门=" + masterGate.IsOpen);
        }
    }

    /// <summary>
    /// 板是否有人踩着：直接用"到板中心的距离"判定，不用碰撞体。
    /// 2D 板只比 X/Y；3D 板比 XYZ。半径放宽到 3.5 米，保证残影/玩家踩上去一定算数。
    /// </summary>
    private bool OnPlate(Transform plate)
    {
        if (plate == null) return false;

        bool is2DPlate = plate.position.z > 100f;
        float r = is2DPlate ? plateRadius2D : plateRadius3D;
        float h = is2DPlate ? plateHeight2D : plateHeight3D;

        Vector3 center = plate.position;
        foreach (var t in PlateProximity.Near(center.x-r,center.x+r))
        {
            Vector3 d = t.position - center;

            if (Mathf.Abs(d.x) > r) continue;
            if (Mathf.Abs(d.y) > h) continue;
            if (!is2DPlate && Mathf.Abs(d.z) > r) continue;

            if (!t.IsChildOf(plate) && IsBody(t)) return true;
        }
        return false;
    }

    /// <summary>当前站在 2D 板 / A 板 / C 板上的原始信息（调试用）</summary>
    public string DebugPlates()
    {
        return "2D=" + OnPlate(plate2D) + " A=" + OnPlate(plate3D_A) + " C=" + OnPlate(plate3D_C);
    }
    private static Bounds AreaOf(Transform plate)
    {
        Collider c3 = plate.GetComponent<Collider>();
        if (c3 != null) return c3.bounds;

        Collider2D c2 = plate.GetComponent<Collider2D>();
        if (c2 != null)
        {
            Bounds b = c2.bounds;
            b.Expand(new Vector3(0f, 0f, 2f));
            return b;
        }

        Renderer rd = plate.GetComponent<Renderer>();
        if (rd == null) rd = plate.GetComponentInChildren<Renderer>();
        if (rd != null) return rd.bounds;

        return new Bounds(plate.position, new Vector3(2.5f, 0.5f, 2.5f));
    }

    private static bool IsBody(Transform t)
    {
        string go = t.name;

        if (go.StartsWith("Mech_")) return false;
        if (go.Contains("Mechanism")) return false;
        if (go.Contains("Point")) return false;
        if (go.Contains("SavePoint") || go.Contains("Checkpoint")) return false;
        if (go.Contains("Plate") || go.Contains("Gate") || go.Contains("Gear") || go.Contains("Prism")) return false;

        if (go.StartsWith("Player")) return true;
        if (go.StartsWith("PastEcho")) return true;

        foreach (var c in t.GetComponents<Component>())
        {
            if (c == null) continue;
            string n = c.GetType().Name;
            if (n == "PlayerController2D" || n == "PlayerController3D" || n == "PlayerHealth") return true;
        }

        return false;
    }
}
