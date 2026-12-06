// LevelGearLever.cs —— 本关独立的拉杆控制齿轮（不走 GearPairMechanism / MechanismLever）
// 用法：挂在拉杆物体上，填两个 2D 齿轮 + 把手枢轴。
// 行为：玩家靠近按 E → 开关切换；开启时两个齿轮持续转动、把手扳到角度；关闭时相反。
// 对外只暴露 Activated 一个布尔量，供总门判定。

using System.Collections.Generic;
using UnityEngine;

[DefaultExecutionOrder(300)]
public class LevelGearLever : MonoBehaviour
{
    [Header("齿轮（2D 世界里的圆盘）")]
    public Transform gearA;
    public Transform gearB;
    public float gearSpeed = 90f;        // 度/秒
    public float gearSpeedB = -90f;      // 反向啮合

    [Header("把手")]
    public Transform handle;             // 扳动时旋转的枢轴
    public float pulledAngle = 35f;
    public float handleSpeed = 8f;

    [Header("交互")]
    public Transform player2D;
    public float interactRadius = 4.5f;
    public bool startOn = false;

    [Header("调试")]
    public bool logState = true;

    public bool Activated { get; private set; }

    /// <summary>2D 齿轮是否真的在转（角度有变化）</summary>
    public bool IsSpinning { get; private set; }

    private float lastGearAngle;

    private Quaternion handleHome;
    private bool homed;
    private float logTimer;

    private void Awake()
    {
        Activated = startOn;
        if (gearA == null || gearB == null) AutoFindGears();
        if (player2D == null)
        {
            var p = GameObject.Find("Player2D");
            if (p != null) player2D = p.transform;
        }
        if (handle != null) { handleHome = handle.localRotation; homed = true; }
    }

    private void AutoFindGears()
    {
        List<Transform> found = new List<Transform>();
        foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (t == null) continue;
            if (!t.name.Contains("Gear2D")) continue;
            found.Add(t);
        }
        foreach (var t in found)
        {
            if (gearA == null) { gearA = t; continue; }
            if (gearB == null) { gearB = t; continue; }
        }
    }

    /// <summary>
    /// 纯自转：只转"带网格渲染器的那个物体"自己的本地 Z 轴。
    /// 这样旋转轴就是网格自身的轴心，不涉及父物体、也不涉及任何世界中心点。
    /// </summary>
    private void Spin(Transform gear, float degPerSec)
    {
        if (gear == null) return;

        // 找到真正带网格的物体（可能是自己，也可能是子物体）
        Renderer rd = gear.GetComponent<Renderer>();
        Transform target = rd != null ? gear : null;
        if (target == null)
        {
            rd = gear.GetComponentInChildren<Renderer>();
            if (rd != null) target = rd.transform;
        }
        if (target == null) target = gear;

        target.Rotate(0f, 0f, degPerSec * Time.deltaTime, Space.Self);
    }
    private void Update()
    {
        // 把手补位
        if (!homed && handle != null) { handleHome = handle.localRotation; homed = true; }

        // 交互：靠近按 E
        if (player2D != null && handle != null)
        {
            float d = Vector3.Distance(
                new Vector3(player2D.position.x, player2D.position.y, 0f),
                new Vector3(handle.position.x, handle.position.y, 0f));

            // 一次性开关：扳动后就锁定，不能再扳回去
            if (!Activated && d <= interactRadius && MechanismInput.InteractDown)
            {
                Activated = true;
                if (logState) Debug.Log("[GearLever] 扳动开启 → 已锁定，无法关闭");
            }
        }

        // 齿轮自转
        if (Activated)
        {
            Spin(gearA, gearSpeed);
            Spin(gearB, gearSpeedB);
        }

        // 是否真的在转（供指示灯/总门读取）
        if (gearA != null)
        {
            float a = gearA.localEulerAngles.z;
            IsSpinning = Mathf.Abs(Mathf.DeltaAngle(a, lastGearAngle)) > 0.01f;
            lastGearAngle = a;
        }

        // 把手动画
        if (handle != null && homed)
        {
            Quaternion target = Activated
                ? handleHome * Quaternion.Euler(0f, 0f, pulledAngle)
                : handleHome;   // 一旦 Activated 就永远是扳下姿态
            handle.localRotation = Quaternion.Slerp(handle.localRotation, target, 1f - Mathf.Exp(-handleSpeed * Time.deltaTime));
        }

        if (logState && Time.time - logTimer > 2f)
        {
            logTimer = Time.time;
            if (Activated) Debug.Log("[GearLever] Activated=True（2D 齿轮在转）");
        }
    }
}
