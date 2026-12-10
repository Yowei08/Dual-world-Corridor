// MirrorSliderMechanism.cs
// 跨墙聚光棱镜（按设计规则重做）：
//   棱镜本体沿 X 轴滑动（摇手轮，每次前进一格），激光沿 Z 轴（朝水晶一侧）发射；
//   棱镜滑到与接收水晶同 X 时，激光直射水晶 → 导通。
//   判定范围做得比较宽（|ΔX| <= alignTolerance），但不是无限大。
//   导通只认 2D（策划案要求切 2D 让阳光束直射水晶）。
//   导通后开 2.03 的出口门（碎片二改成常驻显示，与棱镜无关了）。

using UnityEngine;
using UnityEngine.Events;

public class MirrorSliderMechanism : CanBeUseBehaviour
{
    [Header("规则")]
    [Tooltip("每次摇手轮，棱镜沿 X 移动多少")]
    public float stepX = 2.5f;
    [Tooltip("激光命中水晶的判定范围（|ΔX|）")]
    public float alignTolerance = 2.5f;
    [Tooltip("对准后需要保持多久才算导通")]
    public float holdTime = 0.25f;
    [Tooltip("必须在 2D 才能导通")]
    public bool requirePastToSolve = true;

    [Header("引用")]
    [Tooltip("棱镜本体（沿 X 滑动）")]
    public Transform slider;
    [Tooltip("轨道（用于计算活动范围；留空则 ±8m）")]
    public Transform rail;
    [Tooltip("接收水晶")]
    public Transform receiver;
    public Transform player;
    public LineRenderer beam;

    [Header("表现")]
    public float interactRadius = 6f;
    public float beamLength = 24f;
    public Color alignedColor = new Color(0.98f, 0.83f, 0.35f);
    public Color idleColor = new Color(0.55f, 0.58f, 0.62f, 0.7f);

    [Header("事件")]
    public UnityEvent onAligned;
    public UnityEvent onLost;
    public UnityEvent onSolved;

    public bool IsAligned { get; private set; }
    public bool IsSolved { get; private set; }

    private float minX, maxX;
    private float holdClock;
    private float lastHintTime;

    private void Awake()
    {
        if (onAligned == null) onAligned = new UnityEvent();
        if (onLost == null) onLost = new UnityEvent();
        if (onSolved == null) onSolved = new UnityEvent();

        if (slider == null) Debug.LogError("[Mirror] slider 没接", this);
        if (receiver == null) Debug.LogError("[Mirror] receiver 没接", this);

        if (rail != null)
        {
            Collider c = rail.GetComponent<Collider>();
            if (c != null)
            {
                minX = c.bounds.min.x + 0.5f;
                maxX = c.bounds.max.x - 0.5f;
            }
        }

        // 轨道没有碰撞体时的兜底：活动范围必须覆盖"起点"和"水晶"，否则永远够不到
        float home = slider != null ? slider.position.x : 0f;
        float crystalX = receiver != null ? receiver.position.x : home;
        float lo = Mathf.Min(home, crystalX);
        float hi = Mathf.Max(home, crystalX);
        float margin = 4f;

        float fallbackMin = lo - margin;
        float fallbackMax = hi + margin;

        if (maxX <= minX)   // rail 没有 collider 或算出来是空的
        {
            minX = fallbackMin;
            maxX = fallbackMax;
        }
        else
        {
            // 有 collider 也要保证能到水晶
            minX = Mathf.Min(minX, fallbackMin);
            maxX = Mathf.Max(maxX, fallbackMax);
        }

        if (beam != null)
        {
            beam.useWorldSpace = true;
            beam.positionCount = 2;
        }
        else EnsureBeam();
    }

    private void EnsureBeam()
    {
        GameObject go = new GameObject("Prism_Beam");
        go.transform.SetParent(transform, false);
        beam = go.AddComponent<LineRenderer>();
        beam.useWorldSpace = true;
        beam.positionCount = 2;
        beam.widthMultiplier = 0.14f;
        beam.numCapVertices = 2;
        Shader shader = Shader.Find("Sprites/Default");
        if (shader == null) shader = Shader.Find("Unlit/Color");
        if (shader != null)
        {
            Material m = new Material(shader);
            m.color = idleColor;
            beam.material = m;
        }
        beam.startColor = idleColor;
        beam.endColor = idleColor;
        beam.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        beam.receiveShadows = false;
    }

    private void Update()
    {
        if (slider == null || receiver == null) return;

        bool in3D = DimensionState.ActiveIn(DimensionMode.Present3D);

        if (MechanismInput.InteractDown)
        {
            if (in3D && CanOperate()) StepAlongX();
            else if (in3D) Hint("离手轮有点远，走近一点再按 E");
            else Hint("手轮只能在 3D 摇（按 Q 切回去）");
        }

        UpdateAlignment();
    }

    /// <summary>摇一格：棱镜沿 X 前进，超出轨道就回卷到起点。</summary>
    public void StepAlongX()
    {
        float x = slider.position.x + stepX;
        if (x > maxX) x = minX;
        slider.position = new Vector3(x, slider.position.y, slider.position.z);

        Debug.Log("[Mirror] 棱镜移到 x=" + x.ToString("F2")
            + "（水晶 x=" + receiver.position.x.ToString("F2")
            + "，命中范围 ±" + alignTolerance + " m）");
    }

    private bool CanOperate()
    {
        if (player == null) return false;
        Vector3 center = slider != null ? slider.position : transform.position;
        return (player.position - center).sqrMagnitude <= interactRadius * interactRadius;
    }

    private void UpdateAlignment()
    {
        float dx = Mathf.Abs(slider.position.x - receiver.position.x);
        float dy = Mathf.Abs(slider.position.y - receiver.position.y);
        bool now = dx <= alignTolerance && dy <= alignTolerance;

        // 光束方向：朝水晶所在的 Z 侧
        Vector3 origin = slider.position;
        float zSign = Mathf.Sign(receiver.position.z - origin.z);
        if (Mathf.Abs(zSign) < 0.01f) zSign = 1f;
        Vector3 dir = new Vector3(0f, 0f, zSign);

        if (beam != null)
        {
            Vector3 end = now ? receiver.position : origin + dir * beamLength;
            beam.SetPosition(0, origin);
            beam.SetPosition(1, end);
            Color c = now ? alignedColor : idleColor;
            beam.startColor = c;
            beam.endColor = c;
        }

        if (now != IsAligned)
        {
            IsAligned = now;
            if (now) { if (onAligned != null) onAligned.Invoke(); }
            else { if (onLost != null) onLost.Invoke(); }
        }

        if (IsSolved) return;

        if (IsAligned)
        {
            bool ready = !requirePastToSolve || DimensionState.Is2D;
            if (ready)
            {
                holdClock += Time.deltaTime;
                if (holdClock >= holdTime)
                {
                    IsSolved = true;
                    Debug.Log("[Mirror] 激光直射接收棱镜，导通（棱镜 x=" + slider.position.x.ToString("F2") + "）");
                    if (onSolved != null) onSolved.Invoke();
                }
            }
            else holdClock = 0f;
        }
        else holdClock = 0f;
    }

    private void Hint(string message)
    {
        if (Time.time - lastHintTime < 2f) return;
        lastHintTime = Time.time;
        Debug.Log("[Mirror] " + message);
    }

    // ---------------- 交互提示（CanBeUse）----------------
    // 导通之后不再提示：这台的摇轮在 Act1 只需要解一次。

    public override bool CanUse { get { return !IsSolved; } }

    public override float UseRange { get { return interactRadius; } }

    public override Vector3 UseAnchor
    {
        get { return slider != null ? slider.position + Vector3.up * 0.6f : transform.position; }
    }

    /// <summary>交互点在 3D 棱镜上（本组件挂在根节点），量棱镜本身。</summary>
    public override float DistanceTo(Vector3 worldPoint)
    {
        return slider == null ? float.MaxValue : Vector3.Distance(worldPoint, slider.position);
    }
}
