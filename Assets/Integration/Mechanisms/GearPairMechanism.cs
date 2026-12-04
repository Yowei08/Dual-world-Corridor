// GearPairMechanism.cs
// 双墙齿轮（自写版，读 DimensionState）：
//   3D：用两轮真实距离判定 —— 白模相隔 44 m，转也不咬
//   2D：用 2D 副本的屏幕平面对离（X/Y）判定 —— 两个副本相距 5.9 m，半径自动取一半即相切
// 所以"3D 咬不上、切 2D 就咬上"是算出来的，不是特判。

using UnityEngine;
using UnityEngine.Events;

public class GearPairMechanism : MonoBehaviour
{
    [Header("引用（3D）")]
    public Transform driverGear;
    public Transform drivenGear;

    [Header("引用（2D 副本，可选）")]
    public Transform driver2D;
    public Transform driven2D;

    [Header("规则")]
    [Tooltip("2D 副本存在时，自动把半径设成副本间距的一半（保证 2D 投影恰好相切）")]
    public bool autoFitRadiusFrom2D = true;
    public float driverRadius = 1.65f;
    public float drivenRadius = 1.65f;

    [Header("旋转轴")]
    [Tooltip("从网格包围盒自动推断盘面法线（最薄的那个方向），齿轮才会在平面内转，而不是像陀螺")]
    public bool autoAxisFromBounds = true;
    [Tooltip("关掉自动推断时才用这个（世界轴）")]
    public Vector3 fallbackWorldAxis = Vector3.forward;

    public float toothGap = 0.15f;
    public float driverSpeed = 60f;
    public float requiredTurns = 1f;

    [Header("状态")]
    public bool driverRunning;

    [Header("事件")]
    public UnityEvent onMeshed;
    public UnityEvent onUnmeshed;
    public UnityEvent onCompleted;

    public bool IsMeshed { get; private set; }
    public bool Completed { get; private set; }
    public float LastDistance { get; private set; }
    public float GapError { get; private set; }
    public float DrivenDegrees { get; private set; }

    private void Awake()
    {
        if (onMeshed == null) onMeshed = new UnityEvent();
        if (onUnmeshed == null) onUnmeshed = new UnityEvent();
        if (onCompleted == null) onCompleted = new UnityEvent();

        if (driverGear == null) Debug.LogError("[Gear] driverGear 没接", this);
        if (drivenGear == null) Debug.LogError("[Gear] drivenGear 没接", this);

        if (autoFitRadiusFrom2D && driver2D != null && driven2D != null)
        {
            float sep = ScreenDistance(driver2D.position, driven2D.position);
            driverRadius = drivenRadius = Mathf.Max(0.2f, sep * 0.5f);
        }
    }

    private void Update()
    {
        bool is2D = DimensionState.Is2D;
        Transform d1 = (is2D && driver2D != null) ? driver2D : driverGear;
        Transform d2 = (is2D && driven2D != null) ? driven2D : drivenGear;
        if (d1 == null || d2 == null) return;

        LastDistance = is2D ? ScreenDistance(d1.position, d2.position) : Vector3.Distance(d1.position, d2.position);
        GapError = Mathf.Abs(LastDistance - (driverRadius + drivenRadius));

        bool now = driverRunning && GapError <= toothGap;
        if (now != IsMeshed)
        {
            IsMeshed = now;
            if (now) { if (onMeshed != null) onMeshed.Invoke(); }
            else { if (onUnmeshed != null) onUnmeshed.Invoke(); }
        }

        float dt = Time.deltaTime;
        Vector3 axis1 = AxisOf(d1);
        Vector3 axis2 = AxisOf(d2);

        if (driverRunning) Spin(d1, axis1, driverSpeed * dt);
        if (driverRunning && is2D && driver2D != null) Spin(driver2D, AxisOf(driver2D), driverSpeed * dt);

        if (!IsMeshed) return;

        float ratio = driverRadius / Mathf.Max(0.01f, drivenRadius);
        float drivenSpeed = -driverSpeed * ratio;
        Spin(d2, axis2, drivenSpeed * dt);
        if (is2D && driven2D != null) Spin(driven2D, AxisOf(driven2D), drivenSpeed * dt);
        DrivenDegrees += Mathf.Abs(drivenSpeed) * dt;

        if (!Completed && DrivenDegrees >= 360f * Mathf.Max(0.01f, requiredTurns))
        {
            Completed = true;
            if (onCompleted != null) onCompleted.Invoke();
        }
    }

    /// <summary>只转"轮盘"部分（Tooth/Outer_Rim/Hub），支架、立柱、横杆保持不动。</summary>
    private static void Spin(Transform gear, Vector3 worldAxis, float degrees)
    {
        if (gear == null || Mathf.Abs(degrees) < 0.0001f) return;

        int spun = 0;
        foreach (Transform child in gear)
        {
            if (!IsDiscPart(child.name)) continue;
            child.RotateAround(gear.position, worldAxis, degrees);
            spun++;
        }

        // 万一名字对不上（美术改了命名），退化成整体转，至少方向是对的
        if (spun == 0) gear.RotateAround(gear.position, worldAxis, degrees);
    }

    private static bool IsDiscPart(string name)
    {
        return name.StartsWith("Tooth") || name.StartsWith("Outer_Rim") || name.StartsWith("Hub")
            || name.StartsWith("Gear") || name.StartsWith("Rim");
    }

    /// <summary>齿轮盘面的法线 = 包围盒最薄的那个世界轴。</summary>
    private Vector3 AxisOf(Transform gear)
    {
        if (!autoAxisFromBounds) return fallbackWorldAxis.normalized;
        if (gear == null) return fallbackWorldAxis.normalized;

        Bounds b = new Bounds(gear.position, Vector3.zero);
        bool has = false;
        foreach (Renderer r in gear.GetComponentsInChildren<Renderer>())
        {
            if (!r.enabled) continue;
            if (!has) { b = r.bounds; has = true; }
            else b.Encapsulate(r.bounds);
        }
        if (!has) return fallbackWorldAxis.normalized;

        Vector3 s = b.size;
        if (s.x <= s.y && s.x <= s.z) return Vector3.right;
        if (s.y <= s.x && s.y <= s.z) return Vector3.up;
        return Vector3.forward;
    }

    /// <summary>2D 侧视：屏幕横轴是 X、纵轴是 Y（白模口径），Z 只是舞台偏移。</summary>
    private static float ScreenDistance(Vector3 a, Vector3 b)
    {
        return new Vector2(a.x - b.x, a.y - b.y).magnitude;
    }

    public void SetDriverRunning(bool running) { driverRunning = running; }
    public void ToggleDriver() { driverRunning = !driverRunning; MechanismSounds.PlayGearLever(); }
}
