// MechanismPlate2D.cs
// 2D 世界里的压力板（对应白模 Weight_Pressure_Plate 等 2D 板）
//
// 用途：切断三维的重物后，重物在二维的投影落到这块板上才算过关。
// 判定纯几何：重物投影是否落在板面范围内，且高度已经落到板面。
// 不依赖 Physics2D，避免触发器层次/缩放问题。

using UnityEngine;
using UnityEngine.Events;

public class MechanismPlate2D : MonoBehaviour
{
    [Header("判定")]
    [Tooltip("板面高度（世界 Y）")]
    public float surfaceY;
    [Tooltip("板的横向半宽（世界 X）")]
    public float halfWidth = 1.5f;
    [Tooltip("高度容差")]
    public float tolerance = 0.25f;
    [Tooltip("是否要求玩家处在 2D 世界才算压下（策划：必须切 2D 确认）")]
    public bool require2D = true;

    [Header("引用")]
    [Tooltip("要判定落在板上的物体（重物的 2D 投影）")]
    public Transform weight;

    [Header("表现")]
    public Color idleColor = new Color(0.75f, 0.7f, 0.5f);
    public Color pressedColor = new Color(0.35f, 1f, 0.55f);
    [Tooltip("可选：板面渲染器，压下时变色")]
    public Renderer plateVisual;

    [Header("事件")]
    public UnityEvent onPressed;
    public UnityEvent onReleased;

    public bool IsPressed { get; private set; }
    public string label = "2D 压力板";

    private float lastHintTime;
    private float weightHalfHeight = 1f;

    private void Start()
    {
        if (surfaceY == 0f && transform.position.y != 0f) surfaceY = transform.position.y;
        MeasureWeight();

        Paint(idleColor);
    }

    private void Update()
    {
        bool down = false;

        if (weight != null)
        {
            float dx = Mathf.Abs(weight.position.x - transform.position.x);
            float weightBottom = weight.position.y - weightHalfHeight;
            bool onPlate = dx <= halfWidth && weightBottom <= surfaceY + tolerance;
            bool in2D = !require2D || DimensionState.Is2D;
            down = onPlate && in2D;

            if (onPlate && !in2D && Time.time - lastHintTime > 3f)
            {
                lastHintTime = Time.time;
                Debug.Log("[Plate2D] " + label + " 重物已落位，切到 2D 才算确认通过");
            }
        }

        if (down == IsPressed) return;

        IsPressed = down;
        Paint(down ? pressedColor : idleColor);

        if (down)
        {
            Debug.Log("[Plate2D] " + label + " 被压下（重物投影落到二维板上）");
            if (onPressed != null) onPressed.Invoke();
        }
        else
        {
            if (onReleased != null) onReleased.Invoke();
        }
    }

/// <summary>量出重物投影的半高（只用启用的渲染器，避免占位网格过大）。</summary>
    private void MeasureWeight()
    {
        if (weight == null) return;

        Bounds b = new Bounds(weight.position, Vector3.zero);
        bool first = true;
        foreach (Renderer r in weight.GetComponentsInChildren<Renderer>(true))
        {
            if (!r.enabled) continue;
            if (first) { b = r.bounds; first = false; }
            else b.Encapsulate(r.bounds);
        }

        if (!first) weightHalfHeight = Mathf.Max(0.2f, b.extents.y);
    }
    private void Paint(Color c)
    {
        if (plateVisual == null) return;
        if (plateVisual.material != null) plateVisual.material.color = c;
    }
}