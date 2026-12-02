// RuntimeDiag.cs
// 临时诊断：Play 时把关键对象的运行期状态打到 Console，便于定位"看不见/不动"的问题。
// 定位完可以整个删掉，不影响任何机制逻辑。

using UnityEngine;

public class RuntimeDiag : MonoBehaviour
{
    public Transform fragment3D;
    public Transform beacon;
    public ChainWeightMechanism chain;
    public MechanismPlate2D plate2D;
    public Transform player;

    private float timer;
    private int logged;

    private void Start()
    {
        LogFragment("启动");
    }

    private void Update()
    {
        timer += Time.deltaTime;
        if (timer < 2f || logged > 12) return;
        timer = 0f;
        logged++;

        string fragDist = "?";
        if (fragment3D != null && player != null)
        {
            fragDist = Vector3.Distance(fragment3D.position, player.position).ToString("F1") + " m";
        }

        Debug.Log(string.Format(
            "[Diag] 玩家={0} 到碎片一={1} | 碎片一 pos={2} active={3} 渲染={4} | 光柱={5}" +
            " | 砍链 cut={6} 落地={7} 2D配重y={8} 板面y={9} 板压={10}",
            player != null ? player.position.ToString("F1") : "null",
            fragDist,
            fragment3D != null ? fragment3D.position.ToString("F1") : "null",
            fragment3D != null ? fragment3D.gameObject.activeInHierarchy.ToString() : "-",
            RenderInfo(fragment3D),
            beacon != null ? (beacon.gameObject.activeInHierarchy ? "可见" : "隐藏") : "无",
            chain != null ? chain.IsCut.ToString() : "-",
            chain != null ? chain.HasLanded.ToString() : "-",
            chain != null && chain.weight2D != null ? chain.weight2D.position.y.ToString("F2") : "null",
            plate2D != null ? plate2D.surfaceY.ToString("F2") : "null",
            plate2D != null ? plate2D.IsPressed.ToString() : "-"));
    }

    private void LogFragment(string when)
    {
        Debug.Log("[Diag] " + when + "：碎片一 pos="
            + (fragment3D != null ? fragment3D.position.ToString("F1") : "null")
            + " activeInHierarchy=" + (fragment3D != null ? fragment3D.gameObject.activeInHierarchy.ToString() : "-")
            + " 渲染=" + RenderInfo(fragment3D)
            + " | 光柱=" + (beacon != null ? beacon.name : "无"));
    }

    private static string RenderInfo(Transform t)
    {
        if (t == null) return "null";
        Renderer[] rs = t.GetComponentsInChildren<Renderer>(true);
        int on = 0;
        foreach (Renderer r in rs) if (r.enabled) on++;
        return on + "/" + rs.Length;
    }
}
