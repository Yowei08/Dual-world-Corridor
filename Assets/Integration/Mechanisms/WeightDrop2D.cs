// WeightDrop2D.cs
// 2D 世界的配重下落（独立实现，不依赖 3D 同步）
//
// 背景：3D 砍断链条后，2D 世界里对应的配重也应该掉下来落到 2D 压力板上。
// 之前的做法是把 3D 的下落量镜像过来，一旦某个环节（起始高度/父子层级/绑定）出错就不动。
// 这里改成自我驱动：只要监听到"链子被砍了"，就自己往下落，落到指定高度停住。

using UnityEngine;
using UnityEngine.Events;

public class WeightDrop2D : MonoBehaviour
{
    [Header("触发")]
    [Tooltip("3D 砍链组件：它 IsCut 变 true 时开始下落")]
    public ChainWeightMechanism source;
    [Tooltip("也可以用外部事件触发（留空则只看 source）")]
    public UnityEvent extraTrigger;

    [Header("下落")]
    [Tooltip("落到的世界 Y（一般是 2D 板面 + 自身半高）")]
    public float stopY;
    [Tooltip("下落速度（米/秒）")]
    public float speed = 7f;
    [Tooltip("砍断后延迟多久开始落")]
    public float delay = 0.15f;
    [Tooltip("落到位后是否保留碰撞/继续静止")]
    public bool keepStatic = true;

    [Header("调试")]
    public bool debugLog = true;

    public bool IsDropping { get; private set; }
    public bool HasLanded { get; private set; }

    private float startY;
    private float timer;
    private bool started;

    private void Start()
    {
        startY = transform.position.y;
        if (stopY >= startY) stopY = startY - 4f;   // 兜底：至少落 4 m
    }

    public void TriggerDrop()
    {
        if (started) return;
        started = true;
        timer = 0f;
        IsDropping = true;

        if (debugLog)
        {
            Debug.Log("[WeightDrop2D] " + name + " 开始下落：从 y=" + startY.ToString("F2")
                + " 落到 y=" + stopY.ToString("F2"));
        }
    }

    private void Update()
    {
        if (!started)
        {
            bool bySource = source != null && source.IsCut;
            if (bySource) TriggerDrop();
            return;
        }

        if (!IsDropping) return;

        timer += Time.deltaTime;
        if (timer < delay) return;

        Vector3 p = transform.position;
        float next = Mathf.MoveTowards(p.y, stopY, speed * Time.deltaTime);
        transform.position = new Vector3(p.x, next, p.z);

        if (Mathf.Abs(next - stopY) <= 0.001f)
        {
            IsDropping = false;
            HasLanded = true;
            if (debugLog) Debug.Log("[WeightDrop2D] " + name + " 已落到 y=" + stopY.ToString("F2"));
        }
    }
}
