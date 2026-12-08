// PastEchoMechanism.cs
// 过去残影（对应策划案 5.2-3 / 交接表 2.05）
//
// 谜题链：2D 踩住 A 踏板 -> 右键留下 15s 残影替自己踩着 -> 切回 3D 踩 B -> 门开
// 关键不是「生成一个特效」，而是「生成一个有重量、会被维度过滤的分身」：
// 残影挂 MechanismWeight(activeIn = Past2D)，切到 3D 时它自动不算重量，A 踏板随之松开。

using UnityEngine;
using UnityEngine.Events;

public class PastEchoMechanism : MonoBehaviour
{
    [Header("规则")]
    [Tooltip("残影只能在 2D 生成")]
    public DimensionMode spawnIn = DimensionMode.Past2D;
    public float echoLife = 15f;
    [Tooltip("需要先拾取碎片二【刻度之心】才能用残影。默认开启 —— 缺省必须是「没解锁就用不了」，避免提前解锁")]
    public bool requiresUnlock = true;

    [Header("引用")]
    public Transform player;
    [Tooltip("2D 玩家（残影在 2D 生成，必须填）")]
    public Transform player2D;
    public MechanismPlate plate2D;
    public MechanismPlate plate3D;
    public MechanismGate gate;

    [Header("表现")]
    [Tooltip("残影颜色（SpriteRenderer 染色）：默认纯蓝半透明")]
    public Color echoColor = new Color(0f, 0f, 1f, 0.55f);
    [Tooltip("留空则用 SpriteRenderer 直接染色（推荐）；填了材质则整块换成该材质")]
    public Material echoMaterial;
    [Tooltip("残影用的 Idle 帧下标（取 2D 玩家 PlayerVisualSprite2D.idleFrames）")]
    public int idleFrameIndex = 0;

    [Header("调试")]
    [Tooltip("每秒打印一次 aHeld / bHeld / 维度状态")]
    public bool debugState = false;

    [Header("事件")]
    public UnityEvent onEchoSpawned;
    public UnityEvent onGateSolved;

    public bool HasEcho { get { return echo != null; } }
    public float RemainingLife { get { return echo == null ? 0f : Mathf.Max(0f, dieAt - Time.time); } }

    private GameObject echo;
    private float dieAt;
    private bool echoHoldingA;
    private float lastDebugTime;

    /// <summary>残影是否正替本体踩着 A 板（跨维度维持）。</summary>
    public bool IsHoldingPlateA { get { return echoHoldingA; } }

    /// <summary>本帧"开门条件 A"是否成立（残影或本体在 A 板上）。</summary>
    public bool AHeld { get; private set; }

    /// <summary>本帧"开门条件 B"是否成立（本体在 B 板上）。</summary>
    public bool BHeld { get; private set; }

    private void Awake()
    {
        if (onEchoSpawned == null) onEchoSpawned = new UnityEvent();
        if (onGateSolved == null) onGateSolved = new UnityEvent();

        if (player == null) Debug.LogError("[PastEcho] player 没接", this);
        if (plate2D == null) Debug.LogError("[PastEcho] plate2D 没接", this);
        if (plate3D == null) Debug.LogError("[PastEcho] plate3D 没接", this);
    }

    private void Update()
    {
        bool canSpawn = DimensionState.ActiveIn(spawnIn) && !DimensionState.Busy && echo == null
                        && (!requiresUnlock || AbilityState.Echo);

        if (MechanismInput.EchoDown)
        {
            if (canSpawn) Spawn();
            // ★ 冷却优先判断 ★
            //   残影还在场上 = 技能在转 CD（残影存在期间不能再召唤）。
            //   这一条排在最前面：2D 里冷却中再按右键，先告诉玩家"还在冷却"，
            //   而不是答非所问地提示"残影只能在 2D 留下"。
            //   3D 下只写日志、不弹窗（见 Hint）。
            else if (echo != null) Hint("技能还在冷却（" + Mathf.CeilToInt(RemainingLife) + "s）");
            else if (requiresUnlock && !AbilityState.Echo) Hint("还没有【刻度之心】，先去忙棱镜那边的碎片");
            else if (!DimensionState.ActiveIn(spawnIn)) Hint("残影只能在 2D 留下（先按 Q 切到 2D）");
        }

        if (echo != null && Time.time >= dieAt)
        {
            Despawn();
        }

        // 双开判定：A 被"残影或玩家"踩着，且 B 被玩家踩着。
        // A 板 activeIn = Past2D，切回 3D 后 plate2D.IsPressed 一定是 false，
        // 所以用 echoHoldingA 记住"残影替本体踩着 A"。
        // 再加一层"按位置判定"兜底：万一踏板触发没进事件，也能开门。
        bool aHeld = echoHoldingA
                     || (plate2D != null && plate2D.IsPressed)
                     || (echo != null && PlayerOnPlate(plate2D));   // A 只通过残影在 3D 维持
        bool bHeld = PlayerOnPlate(plate3D) || (plate3D != null && plate3D.IsPressed);

        AHeld = aHeld;
        BHeld = bHeld;

        if (gate != null && aHeld && bHeld && !gate.IsOpen)
        {
            gate.Open();
            if (onGateSolved != null) onGateSolved.Invoke();
        }

        if (debugState && Time.time - lastDebugTime > 1f && (aHeld || bHeld || echo != null))
        {
            lastDebugTime = Time.time;
            Debug.Log("[PastEcho] 2D=" + DimensionState.Is2D
                + " echoHoldingA=" + echoHoldingA
                + " aHeld=" + aHeld + " bHeld=" + bHeld
                + " gateOpen=" + (gate != null && gate.IsOpen));
        }
    }

    /// <summary>玩家是否站在某块踏板的包围盒里（按脚底位置算）。</summary>
    private bool PlayerOnPlate(MechanismPlate plate)
    {
        Transform who = (DimensionState.Is2D && player2D != null) ? player2D : player;
        if (plate == null || who == null) return false;

        Collider c = plate.GetComponent<Collider>();
        if (c == null) return false;

        return c.bounds.Contains(who.position);
    }

    /// <summary>
    /// 在玩家当前位置生成残影（也可被按钮/事件调用）。
    ///
    /// ★ 解锁门放在这里，而不是只放在 Update 的输入判定里 ★
    ///   Spawn() 是 public 的，任何脚本/UI 按钮/UnityEvent 直接调它都能绕过键盘那层判定；
    ///   解锁条件必须由生成函数自己守，否则就是"提前解锁"的口子。
    /// </summary>
    public GameObject Spawn()
    {
        if (requiresUnlock && !AbilityState.Echo)
        {
            Hint("还没有【刻度之心】，先去忙棱镜那边的碎片");
            return null;
        }

        if (echo != null) Despawn();

        // 残影在 2D 生成，所以人要从 Player2D 取位置
        Transform who = (DimensionState.Is2D && player2D != null) ? player2D : player;
        if (who == null) return null;

        // ★ 残影实体：不再是胶囊体，而是"2D 玩家 Idle 图的蓝色半透明剪影" ★
        echo = new GameObject("PastEcho_Clone");
        echo.transform.position = who.position + Vector3.up * 0.05f;

        // 先建外观（DimensionCover 在 Awake 里缓存 Renderer，必须最后加）
        BuildVisual(echo.transform, who);

        // 有碰撞、有重量，但只在 2D 算数（踏板认的是 3D 触发器 + Rigidbody）
        Rigidbody body = echo.AddComponent<Rigidbody>();
        body.isKinematic = true;
        body.useGravity = false;

        CapsuleCollider cap = echo.AddComponent<CapsuleCollider>();
        cap.radius = 0.4f;
        cap.height = 1.6f;
        cap.center = new Vector3(0f, 0.8f, 0f);

        MechanismWeight w = echo.AddComponent<MechanismWeight>();
        w.weight = 1f;
        w.activeIn = DimensionMode.Past2D;

        // 残影自己只在 2D 可见（必须在视觉体建好之后加）
        DimensionCover cover = echo.AddComponent<DimensionCover>();
        cover.existsIn = DimensionMode.Past2D;
        cover.toggleRenderers = true;

        dieAt = Time.time + echoLife;

        // 立刻结算一次踏板，并记住"残影是否踩在 A 上"（跨维度维持靠这个标记）
        echoHoldingA = false;
        if (plate2D != null)
        {
            Collider plateCol = plate2D.GetComponent<Collider>();
            if (plateCol != null)
            {
                echoHoldingA = plateCol.bounds.Contains(echo.transform.position);
                if (!echoHoldingA) Debug.Log("[PastEcho] 残影没踩在 A 板上：先站到 A 板上再按右键");
            }
            plate2D.Refresh();
        }

        if (onEchoSpawned != null) onEchoSpawned.Invoke();
        return echo;
    }

    /// <summary>
    /// 残影外观：取 2D 玩家身上 PlayerVisualSprite2D 的 Idle 帧原图，
    /// 用 SpriteRenderer + 纯蓝半透明染色，画一个"定在原地的自己"。
    /// 位置 / 朝向 / 排序全部照抄玩家本体（只换颜色），这样残影和本体完全同尺寸同站位。
    /// </summary>
    private void BuildVisual(Transform root, Transform who)
    {
        PlayerVisualSprite2D vis = who.GetComponentInChildren<PlayerVisualSprite2D>(true);
        SpriteRenderer src = vis != null && vis.spriteRenderer != null
            ? vis.spriteRenderer
            : who.GetComponentInChildren<SpriteRenderer>(true);

        Sprite sprite = null;
        if (vis != null && vis.idleFrames != null && vis.idleFrames.Length > 0)
        {
            sprite = vis.idleFrames[Mathf.Clamp(idleFrameIndex, 0, vis.idleFrames.Length - 1)];
        }
        if (sprite == null && src != null) sprite = src.sprite;

        if (sprite == null)
        {
            Debug.LogWarning("[PastEcho] 找不到 2D 玩家的 Idle 图（idleFrames 为空），残影会没有外观");
        }

        GameObject visual = new GameObject("Visual");
        visual.transform.SetParent(root, false);

        SpriteRenderer sr = visual.AddComponent<SpriteRenderer>();
        sr.sprite = sprite;
        sr.color = echoColor;                       // 纯蓝半透明
        if (echoMaterial != null) sr.sharedMaterial = echoMaterial;

        if (src != null)
        {
            sr.sortingLayerID = src.sortingLayerID;
            sr.sortingOrder = src.sortingOrder - 1; // 压在玩家本体下面，别把人盖住
            sr.flipX = src.flipX;

            visual.transform.position = src.transform.position;
            visual.transform.rotation = src.transform.rotation;
            visual.transform.localScale = src.transform.lossyScale;
        }
        else
        {
            visual.transform.localPosition = new Vector3(0f, 0.1f, -0.15f);
        }
    }

    public void Despawn()
    {
        if (echo != null) Destroy(echo);
        echo = null;
        echoHoldingA = false;

        // 残影消失后踏板要能松开
        if (plate2D != null) plate2D.Refresh();
    }

    private float lastHintTime;

    /// <summary>
    /// 给玩家看的提示：写日志 + 在【残影可用的维度（2D）】弹一条屏幕提示。
    /// 以前这里只有 Debug.Log —— 玩家在游戏里完全看不到"为什么按了没反应"，
    /// 冷却中按右键就变成"按了没动静"。现在走和拾取碎片同一套弹窗（PickupToast）。
    ///
    /// ★ 3D 世界不弹窗 ★
    ///   3D 下右键不是在放残影技能，弹"技能还在冷却"会把玩家往错的方向引；
    ///   那边只留日志，屏幕保持干净。
    /// 2 秒节流：按住/连点时不会刷屏。
    /// </summary>
    private void Hint(string message)
    {
        if (Time.time - lastHintTime < 2f) return;
        lastHintTime = Time.time;

        Debug.Log("[PastEcho] " + message);

        if (DimensionState.ActiveIn(spawnIn)) PickupToast.Show(message);
    }
}
