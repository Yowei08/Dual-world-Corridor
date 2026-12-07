// BuildMaterialAudit.cs —— 打包版材质自检（只在 Player 里跑，编辑器里静默）
//
// 为什么需要它：
//   "编辑器正常、打包后材质不对"只有两种可能 —— shader 被剥离，或材质/贴图在包里取不到。
//   静态看工程看不出来（编辑器里 shader 总能 Find 到），所以在 Player 里跑一次审计最直接。
//
// 行为：
//   · 每次场景加载后 1.5 秒（等物体都生成/激活完）扫一遍所有 Renderer
//   · 记录：材质为 null、shader 为 null、shader 是内置错误 shader、以及关键物体的材质明细
//   · 结果写两份：
//       1) Player.log（Debug.Log / LogWarning）
//       2) Application.persistentDataPath/material_audit.txt（好直接把文件发出来）
//
// 只读不写场景，不改变任何表现；出问题才报 warning，正常情况下只有一条汇总 log。

using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class BuildMaterialAudit
{
    private const string ReportFile = "material_audit.txt";
    private const string ErrorShader = "Hidden/InternalErrorShader";

    // 这些关键字说明玩家可能在意的对象（命中就单独列出来）
    private static readonly string[] FocusKeywords =
    {
        "Tree_Deck", "Tree_Ramp", "Bridge", "HealthPack", "Beacon", "Slash", "Fragment"
    };

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
#if !UNITY_EDITOR
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
        Run(SceneManager.GetActiveScene().name);
#endif
    }

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        Run(scene.name);
    }

    private static void Run(string sceneName)
    {
        // 等物体在 Start/Awake 里生成完、桥这类"之后才激活"的也到位
        GameObject host = new GameObject("BuildMaterialAudit");
        Object.DontDestroyOnLoad(host);
        host.AddComponent<AuditRunner>().Begin(sceneName);
    }

    private class AuditRunner : MonoBehaviour
    {
        private string sceneName;

        public void Begin(string scene)
        {
            sceneName = scene;
            Invoke(nameof(Audit), 1.5f);
        }

        private void Audit()
        {
            Renderer[] renderers = Object.FindObjectsByType<Renderer>(FindObjectsInactive.Include, FindObjectsSortMode.None);

            int badMaterial = 0;
            int badShader = 0;
            int errorShader = 0;
            int total = 0;

            StringBuilder focus = new StringBuilder();
            HashSet<string> seen = new HashSet<string>();

            for (int i = 0; i < renderers.Length; i++)
            {
                Renderer r = renderers[i];

                if (r == null) continue;

                total++;

                Material[] mats = r.sharedMaterials;
                bool focusHit = IsFocus(r.name);

                if (mats == null || mats.Length == 0)
                {
                    badMaterial++;
                    if (focusHit) focus.Append("  [无材质] ").Append(Path(r)).Append('\n');
                    continue;
                }

                for (int k = 0; k < mats.Length; k++)
                {
                    Material m = mats[k];

                    if (m == null)
                    {
                        badMaterial++;
                        if (focusHit) focus.Append("  [材质 null] ").Append(Path(r)).Append('\n');
                        continue;
                    }

                    if (m.shader == null)
                    {
                        badShader++;
                        if (focusHit) focus.Append("  [shader null] ").Append(Path(r)).Append(" ← ").Append(m.name).Append('\n');
                        continue;
                    }

                    if (m.shader.name == ErrorShader)
                    {
                        errorShader++;
                        if (focusHit) focus.Append("  [错误 shader] ").Append(Path(r)).Append(" ← ").Append(m.name).Append('\n');
                        continue;
                    }

                    if (focusHit)
                    {
                        string key = m.name + "|" + m.shader.name;
                        if (seen.Add(key))
                        {
                            focus.Append("  ").Append(Path(r)).Append(" ← ").Append(m.name)
                                 .Append("  shader=").Append(m.shader.name);
                            if (m.HasProperty("_BaseColor")) focus.Append("  base=").Append(m.GetColor("_BaseColor").ToString("F2"));
                            if (m.HasProperty("_Color")) focus.Append("  color=").Append(m.GetColor("_Color").ToString("F2"));
                            focus.Append("  queue=").Append(m.renderQueue);
                            focus.Append("  kw=").Append(m.shaderKeywords == null || m.shaderKeywords.Length == 0 ? "-" : string.Join(",", m.shaderKeywords));
                            focus.Append('\n');
                        }
                    }
                }
            }

            StringBuilder sb = new StringBuilder();
            sb.AppendLine("===== 打包版材质自检 =====");
            sb.AppendLine("场景: ").Append(sceneName);
            sb.AppendLine("渲染体总数: ").Append(total);
            sb.AppendLine("材质为 null: ").Append(badMaterial);
            sb.AppendLine("shader 为 null: ").Append(badShader);
            sb.AppendLine("内置错误 shader（被剥离）: ").Append(errorShader);
            sb.AppendLine("--- 关键物体（桥/血包/光柱/碎片）材质明细 ---");
            sb.Append(focus.Length == 0 ? "  （未找到关键物体，或它们都没问题）\n" : focus.ToString());

            string path = System.IO.Path.Combine(Application.persistentDataPath, ReportFile);
            try { System.IO.File.WriteAllText(path, sb.ToString()); } catch { }
            sb.Append("报告: ").Append(path);

            if (badMaterial + badShader + errorShader > 0)
            {
                Debug.LogWarning("[BuildMaterialAudit] 发现材质问题\n" + sb);
            }
            else
            {
                Debug.Log("[BuildMaterialAudit] 材质检查通过\n" + sb);
            }

            Destroy(gameObject);
        }

        private static bool IsFocus(string name)
        {
            for (int i = 0; i < FocusKeywords.Length; i++)
            {
                if (name.IndexOf(FocusKeywords[i], System.StringComparison.OrdinalIgnoreCase) >= 0) return true;
            }

            return false;
        }

        private static string Path(Renderer r)
        {
            Transform t = r.transform;
            string path = t.name;

            for (int d = 0; d < 3 && t.parent != null; d++)
            {
                t = t.parent;
                path = t.name + "/" + path;
            }

            return path;
        }
    }
}
