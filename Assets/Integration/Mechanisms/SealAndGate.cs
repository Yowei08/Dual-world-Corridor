// SealAndGate.cs
// 三封印聚合（对应第三展厅 3.03：树桥 / 拉杆齿轮 / 棱镜 → 天象厅巨门）
//
// 策划口径：
//   第一封印 = 浇水长出的树桥（刚经过）
//   第二封印 = 大厅里的拉杆 + 双墙齿轮咬合
//   第三封印 = 大厅里的聚光棱镜导通
//   三个都完成 → 通往第四场景的巨门打开
//
// 这里只做"与门"聚合，不改动任何已有机关组件：
//   每帧读三个机关的完成状态，第一次全绿时调用 gate.Open() 并打日志。

using UnityEngine;

public class SealAndGate : MonoBehaviour
{
    [Header("三个封印")]
    public GrowthBridgeMechanism seal1_bridge;
    public GearPairMechanism seal2_gears;
    public MirrorSliderMechanism seal3_prism;

    [Tooltip("队友的新棱镜（PrismSliderSwitch）；没接就自动在场景里找")]
    public PrismSliderSwitch seal3_switch;

    [Header("出口门")]
    public MechanismGate gate;

    [Header("调试")]
    public bool debugState = false;

    public bool Seal1Done { get; private set; }
    public bool Seal2Done { get; private set; }
    public bool Seal3Done { get; private set; }
    public bool AllDone { get; private set; }

    private bool last1, last2, last3;
    private float lastDebugTime;

    private void Update()
    {
        EnsureGate();
        bool s1 = seal1_bridge != null && seal1_bridge.IsGrown;
        bool s2 = seal2_gears != null && seal2_gears.Completed;
        bool s3 = seal3_prism != null ? seal3_prism.IsSolved : ReadSwitchSolved();

        Seal1Done = s1;
        Seal2Done = s2;
        Seal3Done = s3;

        if (s1 != last1)
        {
            last1 = s1;
            if (s1) Debug.Log("[Seal] 第一封印完成：树桥已长成");
        }
        if (s2 != last2)
        {
            last2 = s2;
            if (s2) Debug.Log("[Seal] 第二封印完成：双墙齿轮已咬合运转到位");
        }
        if (s3 != last3)
        {
            last3 = s3;
            if (s3) Debug.Log("[Seal] 第三封印完成：聚光棱镜已导通");
        }

        if (debugState && Time.time - lastDebugTime > 1f)
        {
            lastDebugTime = Time.time;
            Debug.Log("[Seal] 1=" + s1 + " 2=" + s2 + " 3=" + s3
                + " 门开=" + (gate != null && gate.IsOpen));
        }

        if (!AllDone && s1 && s2 && s3)
        {
            AllDone = true;
            Debug.Log("[Seal] 三个封印全部完成 → 天象厅巨门开启");

            if (gate != null && !gate.IsOpen) gate.Open();
        }
    }

    /// <summary>读队友 PrismSliderSwitch 的私有 solved 字段（不改他们的脚本）。</summary>
    private bool ReadSwitchSolved()
    {
        if (seal3_switch == null)
        {
            seal3_switch = Object.FindFirstObjectByType<PrismSliderSwitch>(FindObjectsInactive.Include);
            if (seal3_switch == null) return false;
        }

        System.Reflection.FieldInfo f = typeof(PrismSliderSwitch).GetField(
            "solved", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
        return f != null && (bool)f.GetValue(seal3_switch);
    }

    /// <summary>gate 没接时按名字自动找（队友重做场景后引用会丢）。</summary>
    private void EnsureGate()
    {
        if (gate != null) return;

        foreach (MechanismGate g in Object.FindObjectsByType<MechanismGate>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (g.name == "Gate_303_Seal") { gate = g; break; }
        }
    }
}
