// LevelIndicator.cs —— 本关指示灯（场景常驻模型，不在运行时生成）
// 用法：在场景里摆好 6 个格子 + 2 块背板，把它们的 Renderer 拖进数组。
//   cells3D / cells2D 各 3 个，顺序 = 齿轮 / 棱镜 / 压力板
// 满足条件 → matOn；取消 → matOff。

using UnityEngine;

[DefaultExecutionOrder(700)]
public class LevelIndicator : MonoBehaviour
{
    [Header("数据源")]
    public LevelMechanismGate gateLogic;

    [Header("3D 格子（顺序：齿轮 / 棱镜 / 压力板）")]
    public Renderer[] cells3D = new Renderer[3];

    [Header("2D 格子（同上顺序）")]
    public Renderer[] cells2D = new Renderer[3];

    [Header("材质")]
    public Material matOn;
    public Material matOff;

    [Header("调试")]
    public bool logState = false;

    private void Update()
    {
        if (gateLogic == null) return;

        // 棱镜格子：机关完成即亮（2D 激活后锁存），正在对准时也亮。
        // 齿轮/压力板同理——灯只反映"对应机关是否完成/满足"。
        bool[] state = { gateLogic.GearDone, gateLogic.PrismLit, gateLogic.PlateDone };

        for (int i = 0; i < 3; i++)
        {
            Material m = state[i] ? matOn : matOff;
            if (m == null) continue;

            if (cells3D != null && i < cells3D.Length && cells3D[i] != null) cells3D[i].sharedMaterial = m;
            if (cells2D != null && i < cells2D.Length && cells2D[i] != null) cells2D[i].sharedMaterial = m;
        }
    }
}
