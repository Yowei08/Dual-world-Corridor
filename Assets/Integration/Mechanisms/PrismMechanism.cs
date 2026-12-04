// PrismMechanism.cs
// 聚光棱镜（对应策划案 5.2-2 / 交接表 2.03）
//
// 谜题链：3D 摇手轮让棱镜转一个档位 -> 光束方向改变 -> 命中接受水晶 -> 解锁碎片 2
// 判定是算出来的：光束方向与「棱镜->水晶」向量的夹角 <= 容差。
// 2D 侧视时按 (Y, Z) 投影判定，所以 3D 打偏、2D 投影能对上的机关会自动成立。

using UnityEngine;
using UnityEngine.Events;

public class PrismMechanism : MonoBehaviour
{
    [Header("规则")]
    public DimensionMode operateIn = DimensionMode.Present3D;
    [Tooltip("每次按 E 转多少度")]
    public float stepAngle = 15f;
    [Tooltip("判定容差（度）")]
    public float alignTolerance = 6f;
    [Tooltip("对准后需要保持多久才算完成")]
    public float holdTime = 0.25f;
    public bool use2DProjection = true;
    [Tooltip("钩上后：只有在 2D 里对齐才算完成（策划案要求切 2D 让光束直射水晶）")]
    public bool requirePastToSolve = false;

    [Header("引用")]
    [Tooltip("棱镜的旋转枢轴，光束沿它的 forward 射出")]
    public Transform pivot;
    public Transform beamOrigin;
    public Transform receiver;
    public Transform wheelVisual;
    public Transform player;
    public LineRenderer beam;

    [Header("表现")]
    public float beamLength = 14f;
    public float interactRadius = 4.5f;
    public Color alignedColor = new Color(0.98f, 0.83f, 0.35f);
    public Color idleColor = new Color(0.55f, 0.58f, 0.62f, 0.7f);

    [Header("事件")]
    public UnityEvent onAligned;
    public UnityEvent onLost;
    public UnityEvent onSolved;

    public bool IsAligned { get; private set; }
    public bool IsSolved { get; private set; }

    private float holdClock;

    private void Awake()
    {
        if (onAligned == null) onAligned = new UnityEvent();
        if (onLost == null) onLost = new UnityEvent();
        if (onSolved == null) onSolved = new UnityEvent();

        if (pivot == null) Debug.LogError("[Prism] pivot 没接", this);
        if (receiver == null) Debug.LogError("[Prism] receiver 没接", this);
        if (beam != null)
        {
            beam.useWorldSpace = true;
            beam.positionCount = 2;
        }
        else
        {
            EnsureBeam();
        }
    }

    /// <summary>没有现成 LineRenderer 时自己造一条（白模里不用手动做材质）。</summary>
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
        bool operable = DimensionState.ActiveIn(operateIn) && !DimensionState.Busy;

        if (operable && MechanismInput.InteractDown)
        {
            if (CanOperate()) Rotate(stepAngle);
            else Hint("离手轮有点远，走近一点再按 E");
        }
        else if (!operable && MechanismInput.InteractDown)
        {
            Hint("聚光棱镜只能在 3D 操作（按 Q 切回去）");
        }

        UpdateBeam();
    }

    private float lastHintTime;

    private void Hint(string message)
    {
        if (Time.time - lastHintTime < 2f) return;
        lastHintTime = Time.time;
        Debug.Log("[Prism] " + message);
    }

    /// <summary>转一个档位（手轮）。绕 X 轴俯仰：2D 投影里角度差仍然可见。</summary>
    public void Rotate(float degrees)
    {
        MechanismSounds.PlayPrism();
        if (pivot == null) return;

        pivot.Rotate(Vector3.right, degrees, Space.Self);
        if (wheelVisual != null) wheelVisual.Rotate(Vector3.forward, degrees, Space.Self);
    }

    private bool CanOperate()
    {
        if (player == null) return false;

        // 注意：机关脚本常挂在"工位根物体"上，root 可能在世界原点。
        // 所以交互距离必须按棱镜/手轮的真实位置算，不能按 transform.position。
        Vector3 center = wheelVisual != null ? wheelVisual.position
                       : (pivot != null ? pivot.position : transform.position);

        return (player.position - center).sqrMagnitude <= interactRadius * interactRadius;
    }

    private void UpdateBeam()
    {
        if (pivot == null || receiver == null) return;

        Vector3 origin = beamOrigin != null ? beamOrigin.position : pivot.position;
        Vector3 direction = pivot.forward;
        Vector3 toReceiver = receiver.position - origin;

        bool aligned;
        if (use2DProjection && DimensionState.Is2D)
        {
            // 2D 侧视：X 被压缩，只看 (Y, Z)
            Vector3 flatDir = new Vector3(0f, direction.y, direction.z).normalized;
            Vector3 flatTo = new Vector3(0f, toReceiver.y, toReceiver.z).normalized;
            aligned = Vector3.Angle(flatDir, flatTo) <= alignTolerance;
        }
        else
        {
            aligned = Vector3.Angle(direction, toReceiver) <= alignTolerance;
        }

        if (beam != null)
        {
            Vector3 end = aligned ? receiver.position : origin + direction * beamLength;
            beam.SetPosition(0, origin);
            beam.SetPosition(1, end);
            beam.startColor = aligned ? alignedColor : idleColor;
            beam.endColor = aligned ? alignedColor : idleColor;
        }

        if (aligned != IsAligned)
        {
            IsAligned = aligned;
            if (aligned) { if (onAligned != null) onAligned.Invoke(); }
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
                    Debug.Log("[Prism] 光束对准接收水晶，导通");
                    if (onSolved != null) onSolved.Invoke();
                }
            }
            else
            {
                holdClock = 0f;
            }
        }
        else
        {
            holdClock = 0f;
        }
    }
}
