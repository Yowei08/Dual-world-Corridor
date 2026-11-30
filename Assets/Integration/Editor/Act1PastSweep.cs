// Act1PastSweep.cs
// 沿 2D 世界（屏幕平面 X/Y）逐米扫描：地面碰撞体名字、高度、是否有 Wall 层阻挡。
// 用来定位"2D 也走不过去"的具体断点。
// 批处理：-executeMethod Act1PastSweep.RunBatch

using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class Act1PastSweep
{
    private const string ScenePath = "Assets/Scenes/Map1_Whitebox_Flow_v2_第一幕机关版.unity";

    [MenuItem("Tools/机关 v2/6. 2D 平面扫描", false, 6)]
    public static void RunMenu() { Run(); }

    public static void RunBatch() { Run(); }

    public static void Run()
    {
        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        Physics2D.SyncTransforms();

        LayerMask ground = LayerMask.GetMask("Ground");
        LayerMask wall = LayerMask.GetMask("Wall");

        StringBuilder sb = new StringBuilder();
        sb.AppendLine("===== 2D 平面扫描（y 从 12 往下打）=====");

        string prevName = null;
        float prevY = float.NaN;

        for (float x = 145f; x <= 235f; x += 1f)
        {
            RaycastHit2D hit = Physics2D.Raycast(new Vector2(x, 12f), Vector2.down, 30f, ground);
            bool wallHit = Physics2D.OverlapBox(new Vector2(x, 4.9f), new Vector2(0.8f, 1.6f), 0f, wall) != null;

            string name = hit.collider != null ? hit.collider.name : "空";
            float y = hit.collider != null ? hit.point.y : float.NaN;

            bool changed = name != prevName || (float.IsNaN(y) != float.IsNaN(prevY)) || (!float.IsNaN(y) && !float.IsNaN(prevY) && Mathf.Abs(y - prevY) > 0.3f);

            if (changed)
            {
                sb.AppendLine(string.Format("  x={0,6:F0}  地面={1,-26} y={2}  {3}",
                    x, name, float.IsNaN(y) ? " -- " : y.ToString("F2"), wallHit ? "⚠Wall" : ""));
            }
            else if (wallHit)
            {
                sb.AppendLine(string.Format("  x={0,6:F0}  ⚠ Wall 层阻挡（地面={1}）", x, name));
            }

            prevName = name;
            prevY = y;
        }

        Debug.Log(sb.ToString());
    }
}
