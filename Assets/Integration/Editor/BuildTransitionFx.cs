// BuildTransitionFx.cs
// 一键生成「维度切换过渡」所需的场景物件（幂等，可反复运行）：
//   1. 材质 Assets/Integration/Fx/DimensionRush.mat（用 Integration/DimensionRush 着色器）
//   2. VolumeProfile Assets/Integration/Fx/DimensionTransitionProfile.asset（色差 + 暗角 + 色彩）
//   3. 场景里的 DimensionFx_Canvas / DimensionFx_Overlay / DimensionFx_Volume + DimensionTransition 组件
// 只创建自己的对象（前缀 DimensionFx_），不动队友的任何东西。

using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public static class BuildTransitionFx
{
    private const string ScenePath = "Assets/Scenes/Map1_Whitebox_Flow_v2.unity";
    private const string FxDir = "Assets/Integration/Fx";
    private const string MatPath = FxDir + "/DimensionRush.mat";
    private const string ProfilePath = FxDir + "/DimensionTransitionProfile.asset";
    private const string ShaderName = "Integration/DimensionRush";

    [MenuItem("Tools/机关 v2/14. 生成维度切换过渡（A 档）", false, 14)]
    public static void RunMenu() { Run(); }

    public static void RunBatch() { Run(); }

    public static void Run()
    {
        if (!AssetDatabase.IsValidFolder(FxDir))
        {
            AssetDatabase.CreateFolder("Assets/Integration", "Fx");
        }

        Shader shader = Shader.Find(ShaderName);
        if (shader == null)
        {
            Debug.LogError("[Fx] 找不到着色器 " + ShaderName + "（检查 Assets/Integration/Fx/DimensionWipe.shader 是否编译通过）");
            return;
        }

        // ── 材质 ──
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(MatPath);
        if (mat == null)
        {
            mat = new Material(shader);
            AssetDatabase.CreateAsset(mat, MatPath);
        }
        else
        {
            mat.shader = shader;
        }
        EditorUtility.SetDirty(mat);

        // ── Volume Profile ──
        VolumeProfile profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(ProfilePath);
        if (profile == null)
        {
            profile = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(profile, ProfilePath);

            ChromaticAberration ca = profile.Add<ChromaticAberration>(true);
            ca.active = true;
            ca.intensity.Override(0.35f);
            AssetDatabase.AddObjectToAsset(ca, profile);

            Vignette vg = profile.Add<Vignette>(true);
            vg.active = true;
            vg.intensity.Override(0.35f);
            vg.smoothness.Override(0.45f);
            AssetDatabase.AddObjectToAsset(vg, profile);

            ColorAdjustments cb = profile.Add<ColorAdjustments>(true);
            cb.active = true;
            cb.saturation.Override(-12f);
            cb.contrast.Override(8f);
            AssetDatabase.AddObjectToAsset(cb, profile);

            EditorUtility.SetDirty(profile);
        }

        AssetDatabase.SaveAssets();

        // ── 场景 ──
        Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);

        // 幂等：先删掉上一次生成的
        foreach (GameObject r in scene.GetRootGameObjects())
        {
            if (r.name.StartsWith("DimensionFx_"))
            {
                Object.DestroyImmediate(r);
            }
        }

        // Canvas
        GameObject canvasGo = new GameObject("DimensionFx_Canvas");
        Canvas canvas = canvasGo.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 30000;

        CanvasScaler scaler = canvasGo.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        // Overlay
        GameObject overlayGo = new GameObject("DimensionFx_Overlay");
        overlayGo.transform.SetParent(canvasGo.transform, false);
        RawImage img = overlayGo.AddComponent<RawImage>();
        img.material = mat;
        img.raycastTarget = false;
        img.color = Color.white;

        RectTransform rt = overlayGo.GetComponent<RectTransform>();
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;

        // Volume
        GameObject volGo = new GameObject("DimensionFx_Volume");
        Volume volume = volGo.AddComponent<Volume>();
        volume.isGlobal = true;
        volume.priority = 100f;
        volume.weight = 0f;
        volume.sharedProfile = profile;

        // 驱动组件
        DimensionTransition tr = canvasGo.AddComponent<DimensionTransition>();
        tr.overlay = img;
        tr.volume = volume;
        tr.duration = 0.5f;
        tr.washStrength = 0f;   // 不用整屏铺色
        tr.expandPortion = 0.7f;

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        AssetDatabase.Refresh();

        Debug.Log("[Fx] 已生成维度切换过渡：Canvas + Overlay + Volume + DimensionTransition（时长 " + tr.duration + "s）");
    }
}
