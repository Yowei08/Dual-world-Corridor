// Act1FloorProfile.cs
// 沿走廊扫一遍地面高度，找出"落差超过跳跃能力"的位置。
// 菜单：Tools / 机关 v2 / 8. 第一幕地面高度扫描
// 批处理：-executeMethod Act1FloorProfile.RunBatch

using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class Act1FloorProfile
{
    private const string DstPath = "Assets/Scenes/Map1_Whitebox_Flow_v2_第一幕机关版.unity";

    [MenuItem("Tools/机关 v2/8. 第一幕地面高度扫描", false, 8)]
    public static void RunMenu() { Run(); }

    public static void RunBatch() { Run(); }

    public static void Run()
    {
        Scene scene = EditorSceneManager.OpenScene(DstPath, OpenSceneMode.Single);
        Physics.SyncTransforms();

        StringBuilder sb = new StringBuilder();
        sb.AppendLine("===== 第一幕地面高度扫描（3D，Z=-6..+6）=====");

        const float from = 130f, to = 240f, step = 1f;
        float jumpH = 1.6f;

        foreach (float z in new[] { 0f, -4f, 4f, -8f, 8f })
        {
            sb.AppendLine("--- Z = " + z + " ---");
            float prevY = float.NaN;
            float prevX = float.NaN;
            string prevName = "";
            StringBuilder line = new StringBuilder();

            for (float x = from; x <= to; x += step)
            {
                RaycastHit hit;
                float y = float.NaN;
                string name = "";
                if (Physics.Raycast(new Vector3(x, 40f, z), Vector3.down, out hit, 120f, ~0, QueryTriggerInteraction.Ignore))
                {
                    y = hit.point.y;
                    name = hit.collider.name;
                }

                if (float.IsNaN(y)) { prevY = float.NaN; prevX = x; continue; }

                if (!float.IsNaN(prevY))
                {
                    float d = y - prevY;
                    if (Mathf.Abs(d) > 0.6f)
                    {
                        line.Append(string.Format("\n   x={0:F0}→{1:F0} 落差 {2:+0.00;-0.00} m（y {3:F2}→{4:F2}）  {5} → {6}",
                            prevX, x, d, prevY, y, prevName, name));
                    }
                }

                prevY = y;
                prevX = x;
                prevName = name;
            }

            sb.AppendLine(line.Length > 0 ? line.ToString() : "   整段平坦");
        }

        Debug.Log(sb.ToString());
    }
}
