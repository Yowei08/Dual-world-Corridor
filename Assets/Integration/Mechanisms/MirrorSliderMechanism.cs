// MirrorSliderMechanism.cs
// 跨墙聚光棱镜（按策划案 5.2-2 重做）：
//   3D 摇手轮（按 E）→ 聚光镜沿竖轨逐档下降 → 调到与右墙水晶同高
//   → 切 2D 侧视，阳光束直射水晶 → 导通
// 关键判定：|镜子Y - 水晶Y| <= 容差，且必须处于 2D 才算导通。
// 调到最低档后回卷到顶档，玩家永远能继续调。

using UnityEngine;
using UnityEngine.Events;

public class MirrorSliderMechanism : MonoBehaviour
{
    [Header("规则")]
    [Tooltip("每次按 E，镜子下降多少（策划案：调至中档）")]
    public float stepY = 0.5f;
    [Tooltip("与水晶同高的容差")]
    public float alignTolerance = 0.3f;
    [Tooltip("对准后需要保持多久才算导通")]
    public float holdTime = 0.25f;
    [Tooltip("必须在 2D 才能导通（3D 里只做提示）")]
    public bool requirePastToSolve = true;

    [Header("引用")]
    [Tooltip("会上下滑动的聚光镜（沿 Y 动）")]
    public Transform slider;
    [Tooltip("竖轨（用于算最高/最低档；留空则用 slider 的初始位置 ±2m）")]
    public Transform rail;
    [Tooltip("接收水晶（右墙）")]
    public Transform receiver;
    [Tooltip("手轮视觉")]
    public Transform wheelVisual;
    public Transform player;
    public LineRenderer beam;

    [Header("表现")]
    public float interactRadius = 5f;
    public float beamLength = 20f;
    public Color alignedColor = new Color(0.98f, 0.83f, 0.35f);
    public Color idleColor = new Color(0.55f, 0.58f, 0.62f, 0.7f);

    [Header("事件")]
    public UnityEvent onAligned;
    public UnityEvent onLost;
    public UnityEvent onSolved;

    public bool IsAligned { get; private set; }
    public bool IsSolved { get; private set; }

    private float maxY;
    private float minY;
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
                maxY = c.bounds.max.y - 0.3f;
                minY = c.bounds.min.y + 0.3f;
            }
            else
            {
                maxY = rail.position.y + 2f;
                minY = rail.position.y - 2f;
            }
        }
        else
        {
            float home = slider != null ? slider.position.y : 0f;
            maxY = home + 2f;
            minY = home - 2f;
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
        GameObject go = new GameObject("Mirror_Beam");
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
            if (in3D && CanOperate()) StepDown();
            else if (in3D) Hint("离手轮有点远，走近一点再按 E");
            else Hint("手轮只能在 3D 摇（按 Q 切回去）");
        }

        UpdateAlignment();
    }

    /// <summary>摇一格手轮：镜子沿竖轨降一档，掉到底就回卷到顶。</summary>
    public void StepDown()
    {
        float y = slider.position.y - stepY;
        if (y < minY) y = maxY;
        slider.position = new Vector3(slider.position.x, y, slider.position.z);

        if (wheelVisual != null) wheelVisual.Rotate(Vector3.forward, -60f, Space.Self);

        Debug.Log("[Mirror] 聚光镜降到 y=" + y.ToString("F2")
            + "（水晶 y=" + receiver.position.y.ToString("F2") + "，容差 ±" + alignTolerance + "）");
    }

    private bool CanOperate()
    {
        if (player == null) return false;
        Vector3 center = wheelVisual != null ? wheelVisual.position
                        : (slider != null ? slider.position : transform.position);
        return (player.position - center).sqrMagnitude <= interactRadius * interactRadius;
    }

    private void UpdateAlignment()
    {
        float dy = Mathf.Abs(slider.position.y - receiver.position.y);
        bool now = dy <= alignTolerance;

        Vector3 origin = slider.position;
        Vector3 toReceiver = receiver.position - origin;

        if (beam != null)
        {
            Vector3 dir = toReceiver.normalized;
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
                    Debug.Log("[Mirror] 阳光束直射水晶，导通（镜子 y=" + slider.position.y.ToString("F2") + "）");
                    if (onSolved != null) onSolved.Invoke();
                }
            }
            else
            {
                holdClock = 0f;
            }
        }
        else holdClock = 0f;
    }

    private void Hint(string message)
    {
        if (Time.time - lastHintTime < 2f) return;
        lastHintTime = Time.time;
        Debug.Log("[Mirror] " + message);
    }
}
