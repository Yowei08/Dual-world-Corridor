// WallFallToPose.cs —— 墙被 3D 齿轮（开关）触发后，倒向指定的"参考姿态"
// 用法：挂在要倒的墙上，targetPose 指向参考墙（另一个已经倒下的墙），
//       3D 开关让齿轮转起来 → 这堵墙平滑倒过去，最后与参考姿态完全一致。

using UnityEngine;

public class WallFallToPose : MonoBehaviour
{
    [Header("联动")]
    [Tooltip("对应齿轮机关（留空自动找最近的）")]
    public GearPairMechanism gearMechanism;

    [Header("目标姿态")]
    [Tooltip("倒塌后的参考姿态（另一个墙）")]
    public Transform targetPose;
    [Tooltip("只取旋转、不取位置（墙原地倒）")]
    public bool rotationOnly = true;

    [Header("动画")]
    public float fallTime = 0.8f;
    [Tooltip("落地后是否隐藏参考墙")]
    public bool hideReference = true;

    private bool falling;
    private bool done;
    private float t;
    private Vector3 fromPos;
    private Quaternion fromRot;
    private Vector3 toPos;
    private Quaternion toRot;
    private int lastTickFrame = -1;

    private void Awake()
    {
        // 静态批处理会让 Transform 旋转不生效（只有碰撞会动），这里统一解除
        Unfreeze(gameObject);
        if (gearMechanism == null) gearMechanism = FindNearestGear();

        if (targetPose != null)
        {
            toPos = targetPose.position;
            toRot = targetPose.rotation;
        }
    }

    /// <summary>全局 ticker 兜底；Update 也调它，同帧只跑一次</summary>
    public void Tick()
    {
        if (lastTickFrame == Time.frameCount) return;
        lastTickFrame = Time.frameCount;

        if (done) return;

        // 齿轮机关自己的 Update 在本工程里不一定被驱动，
        // 借助本组件（确认在跑的 Update）把机关也推一下，保证开关一拨齿轮就转。
        if (gearMechanism != null) gearMechanism.Tick();

        // 触发条件：3D 齿轮转起来
        if (!falling)
        {
            if (gearMechanism != null && gearMechanism.spinning3D) StartFall();
            return;
        }

        t += Time.deltaTime;

        float k = Mathf.Clamp01(t / Mathf.Max(0.01f, fallTime));
        float e = k * k * (3f - 2f * k);       // SmoothStep：起得慢、中间快、落地轻

        transform.rotation = Quaternion.Slerp(fromRot, toRot, e);

        if (!rotationOnly) transform.position = Vector3.Lerp(fromPos, toPos, e);

        if (k >= 1f) Finish();
    }

    private void Update() { Tick(); }

    private void StartFall()
    {
        falling = true;
        t = 0f;
        fromPos = transform.position;
        fromRot = transform.rotation;

        if (targetPose != null)
        {
            toPos = targetPose.position;
            toRot = targetPose.rotation;
        }
        else
        {
            // 没接参考：原地向前倒 85°
            toRot = fromRot * Quaternion.Euler(0f, 0f, 85f);
        }

        Debug.Log("[Wall] 3D 开关启动 → 开始倒塌: " + name + " → " + (targetPose != null ? targetPose.name : "原地前倒"));
    }

    private void Finish()
    {
        done = true;
        falling = false;

        transform.rotation = toRot;
        if (!rotationOnly) transform.position = toPos;

        if (hideReference && targetPose != null)
        {
            foreach (Renderer r in targetPose.GetComponentsInChildren<Renderer>(true)) r.enabled = false;
            targetPose.gameObject.SetActive(false);
        }

        Debug.Log("[Wall] 倒塌完成（与参考姿态一致）: " + name);
    }

    private static void Unfreeze(GameObject go)
    {
        if (go == null) return;

        go.isStatic = false;

        foreach (Transform child in go.transform) Unfreeze(child.gameObject);
    }

    private GearPairMechanism FindNearestGear()
    {
        GearPairMechanism best = null;
        float bestD = float.MaxValue;

        foreach (GearPairMechanism g in Object.FindObjectsByType<GearPairMechanism>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (g == null) continue;

            float d = Vector3.Distance(g.transform.position, transform.position);
            if (d < bestD) { bestD = d; best = g; }
        }

        return best;
    }

    /// <summary>调试：立刻倒下</summary>
    public void ForceFall() { if (!falling && !done) StartFall(); }
}