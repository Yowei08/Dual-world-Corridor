// Act1Open.cs
// 一键打开"第一幕机关版"场景，避免误开原始 v2（原始场景里树桥是实心的、门是通的，
// 会让人误以为机关提前触发了）。

using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class Act1Open
{
    private const string Path = "Assets/Scenes/Map1_Whitebox_Flow_v2_第一幕机关版.unity";

    [MenuItem("Tools/机关 v2/0. 打开第一幕机关版", false, 0)]
    public static void Open()
    {
        if (!System.IO.File.Exists(Path))
        {
            EditorUtility.DisplayDialog("第一幕", "找不到：\n" + Path + "\n\n先跑 Tools/机关 v2/2", "好");
            return;
        }
        EditorSceneManager.OpenScene(Path, OpenSceneMode.Single);
        Debug.Log("[Act1Open] 已打开 " + Path);
    }

    /// <summary>供命令行 -executeMethod 使用。</summary>
    public static void OpenFromCommandLine() { Open(); }
}
