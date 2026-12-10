// DefaultStartScene.cs —— 把「默认开始界面」固定为 Startup
//
// 解决两个层面的"从哪开始"：
//   ① 打包运行：Build Settings 的第 0 个场景必须是 Startup（不满足会自动修）
//   ② 编辑器里点 Play：默认是"从当前打开的场景开始"，所以在 Map1 上按 Play 会直接进关卡，
//      跳过标题页。这里把 EditorSceneManager.playModeStartScene 指到 Startup，
//      这样无论当前打开哪个场景，Play 都从 Startup 起步。
//
// 注意：只在"没设置过"时自动补，不会覆盖你手动改的值；想改回来用菜单里的第二项。

using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

[InitializeOnLoad]
public static class DefaultStartScene
{
    private const string StartupPath = "Assets/Scenes/Startup.unity";

    static DefaultStartScene()
    {
        // 域重载后补一次（首次打开工程、脚本重编译都会走到）
        EditorApplication.delayCall += ApplyIfUnset;
    }

    [MenuItem("Tools/场景/设为默认启动场景（Startup）", false, 60)]
    public static void ApplyMenu()
    {
        SceneAsset startup = AssetDatabase.LoadAssetAtPath<SceneAsset>(StartupPath);

        if (startup == null)
        {
            Debug.LogError("[DefaultStartScene] 找不到 " + StartupPath);
            return;
        }

        EditorSceneManager.playModeStartScene = startup;
        EnsureBuildFirst();
        Debug.Log("[DefaultStartScene] Play 模式启动场景 = " + StartupPath + "；Build Settings[0] 已确保是 Startup");
    }

    [MenuItem("Tools/场景/Play 从当前场景开始（取消固定）", false, 61)]
    public static void ClearMenu()
    {
        EditorSceneManager.playModeStartScene = null;
        Debug.Log("[DefaultStartScene] 已取消固定：Play 将回到当前打开的场景");
    }

    private static void ApplyIfUnset()
    {
        SceneAsset startup = AssetDatabase.LoadAssetAtPath<SceneAsset>(StartupPath);

        if (startup == null) return;

        // 只有"从没设置过"才自动补，避免覆盖手动选择
        if (EditorSceneManager.playModeStartScene == null)
        {
            EditorSceneManager.playModeStartScene = startup;
            Debug.Log("[DefaultStartScene] 默认启动场景已设为 " + StartupPath + "（可在 Tools/场景 里取消）");
        }

        EnsureBuildFirst();
    }

    /// <summary>保证 Build Settings 的第 0 个场景是 Startup（打包后从标题页开始）</summary>
    private static void EnsureBuildFirst()
    {
        EditorBuildSettingsScene[] scenes = EditorBuildSettings.scenes;

        if (scenes.Length == 0)
        {
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(StartupPath, true) };
            return;
        }

        if (scenes[0].path == StartupPath && scenes[0].enabled) return;

        // 找到 Startup 并挪到第 0 位（其余顺序保持不变）
        int index = -1;
        for (int i = 0; i < scenes.Length; i++)
        {
            if (scenes[i].path == StartupPath) { index = i; break; }
        }

        var list = new System.Collections.Generic.List<EditorBuildSettingsScene>();
        list.Add(new EditorBuildSettingsScene(StartupPath, true));

        for (int i = 0; i < scenes.Length; i++)
        {
            if (i == index) continue;
            list.Add(scenes[i]);
        }

        EditorBuildSettings.scenes = list.ToArray();
    }
}
