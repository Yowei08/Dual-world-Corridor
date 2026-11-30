// PrismRevealAudit.cs
// 查两件事：
//   1) 棱镜滑块（A2_3D_Prism_Slider_03）的父链缩放/位置 —— 解释"移动它为什么会消失"
//   2) Fragment_02（3D/2D）的祖先链激活状态 —— 解释"SetActive(true) 后为什么看不见"
// 批处理：-executeMethod PrismRevealAudit.RunBatch

using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class PrismRevealAudit
{
    private const string ScenePath = "Assets/Scenes/Map1_Whitebox_Flow_v2_第一幕机关版.unity";

    [MenuItem("Tools/机关 v2/1. 棱镜碎片生成体检", false, 1)]
    public static void RunMenu() { Run(); }

    public static void RunBatch() { Run(); }

    public static void Run()
    {
        Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        Physics.SyncTransforms();

        StringBuilder sb = new StringBuilder();
        sb.AppendLine("===== 棱镜/碎片生成体检 =====");

        Transform w2 = null;
        Transform frag3 = null, frag2 = null, slider = null, rail = null;
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            if (root.name == "2DWorld") w2 = root.transform;
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
            {
                if (t.name == "Fragment_02")
                {
                    bool in2D = w2 != null && t.IsChildOf(w2);
                    if (in2D && frag2 == null) frag2 = t;
                    if (!in2D && frag3 == null) frag3 = t;
                }
                if (t.name == "A2_3D_Prism_Slider_03" && slider == null) slider = t;
                if (t.name == "Prism_Rail" && rail == null) rail = t;
            }
        }

        sb.AppendLine("--- 棱镜滑块父链 ---");
        DumpChain(slider, sb);
        sb.AppendLine("--- Prism_Rail ---");
        DumpChain(rail, sb);
        sb.AppendLine("--- Fragment_02 [3D] 祖先链 ---");
        DumpChain(frag3, sb);
        sb.AppendLine("--- Fragment_02 [2D] 祖先链 ---");
        DumpChain(frag2, sb);

        Debug.Log(sb.ToString());
    }

    private static void DumpChain(Transform t, StringBuilder sb)
    {
        if (t == null) { sb.AppendLine("  找不到"); return; }

        Transform cur = t;
        int depth = 0;
        while (cur != null && depth < 12)
        {
            Renderer r = cur.GetComponent<Renderer>();
            sb.AppendLine(string.Format("  [{0}] {1,-36} world={2}  scale={3}  activeSelf={4}  activeInHierarchy={5}  renderer={6}",
                depth, cur.name, cur.position.ToString("F2"), cur.localScale.ToString("F2"),
                cur.gameObject.activeSelf, cur.gameObject.activeInHierarchy,
                r != null ? r.bounds.size.ToString("F1") : "—"));
            cur = cur.parent;
            depth++;
        }
    }
}
