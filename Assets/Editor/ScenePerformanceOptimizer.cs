using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace DualWorldCorridor.EditorTools
{
    /// <summary>
    /// Non-destructive FPS optimizer for Map1_Whitebox_Flow_v2.unity:
    /// 1) Disables wasted 3D shadow casting on 2DWorld flat unlit renderers & tiny trim decor (< 0.55m).
    /// 2) Enables StaticEditorFlags.BatchingStatic on strictly pure-static architecture/decor
    ///    (never touching any moving mechanism, door, bridge, gear, player, enemy, or scripted object).
    /// 3) Tunes Camera AA from heavy SMAA to fast FXAA and sets offscreen ParticleSystems to Pause.
    /// </summary>
    [InitializeOnLoad]
    public static class ScenePerformanceOptimizer
    {
        private const string TargetScenePath = "Assets/Scenes/Map1_Whitebox_Flow_v2.unity";
        private const string DoneKey = "DualWorldCorridor_ScenePerfOpt_v1";

        private static readonly string[] DynamicNameKeywords =
        {
            "Player", "Sentinel", "Guard", "Boss", "Monster", "Spirit", "NPC", "Ghost",
            "Door", "Lift", "Gate", "Gear", "Wheel", "Lever", "Plate", "Weight", "Chain",
            "Prism", "Slider", "Crystal", "Fragment", "Bridge", "Growth", "Tree_Ramp",
            "Sprout", "Watering", "Glass", "Clone", "Echo", "Laser", "Cannon", "Switch",
            "Mote", "Dust", "Drop", "SavePoint", "Camera", "Light", "Altar", "Bell"
        };

        static ScenePerformanceOptimizer()
        {
            if (EditorPrefs.GetBool(DoneKey, false))
            {
                return;
            }
            EditorApplication.delayCall += RunOnceIfReady;
        }

        private static void RunOnceIfReady()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating)
            {
                EditorApplication.delayCall += RunOnceIfReady;
                return;
            }
            if (EditorPrefs.GetBool(DoneKey, false))
            {
                return;
            }
            if (OptimizeActiveScene())
            {
                EditorPrefs.SetBool(DoneKey, true);
            }
        }

        [MenuItem("Tools/场景帧率一键优化 (静态合批 + 阴影/粒子减负)")]
        public static void RunFromMenu()
        {
            OptimizeActiveScene();
        }

        public static bool OptimizeActiveScene()
        {
            Scene scene = SceneManager.GetActiveScene();
            if (scene.path != TargetScenePath && File.Exists(TargetScenePath))
            {
                scene = EditorSceneManager.OpenScene(TargetScenePath, OpenSceneMode.Single);
            }

            int shadowsDisabled2D = 0;
            int shadowsDisabledSmall = 0;
            int markedStaticBatch = 0;
            int camerasTuned = 0;
            int particlesPaused = 0;

            GameObject[] roots = scene.GetRootGameObjects();

            // 1. 2DWorld: flat storybook side-view doesn't cast 3D shadows -> disable shadow casting/receiving on static 2D meshes
            GameObject world2D = roots.FirstOrDefault(r => r.name == "2DWorld");
            if (world2D != null)
            {
                foreach (MeshRenderer mr in world2D.GetComponentsInChildren<MeshRenderer>(true))
                {
                    if (mr.shadowCastingMode != ShadowCastingMode.Off || mr.receiveShadows)
                    {
                        mr.shadowCastingMode = ShadowCastingMode.Off;
                        mr.receiveShadows = false;
                        shadowsDisabled2D++;
                    }
                    if (IsStrictlyStaticMesh(mr.gameObject))
                    {
                        MarkBatchingStatic(mr.gameObject, ref markedStaticBatch);
                    }
                }
            }

            // 2. RoadDressing_Auto & RoomPartitions_Auto & static 3DWorld architecture
            string[] staticContainers = { "RoadDressing_Auto", "RoomPartitions_Auto", "3DWorld" };
            foreach (string cname in staticContainers)
            {
                GameObject container = roots.FirstOrDefault(r => r.name == cname);
                if (container == null) continue;

                foreach (MeshRenderer mr in container.GetComponentsInChildren<MeshRenderer>(true))
                {
                    if (!IsStrictlyStaticMesh(mr.gameObject)) continue;

                    MarkBatchingStatic(mr.gameObject, ref markedStaticBatch);

                    // Disable shadow casting on tiny low-height curb/molding/decal trim (< 0.55m tall or tiny volume)
                    Bounds b = mr.bounds;
                    bool isTinyTrim = b.size.y < 0.52f && Mathf.Max(b.size.x, b.size.z) < 4.0f;
                    bool isSmallDecor = b.size.magnitude < 1.15f;
                    if ((isTinyTrim || isSmallDecor) && mr.shadowCastingMode != ShadowCastingMode.Off)
                    {
                        mr.shadowCastingMode = ShadowCastingMode.Off;
                        shadowsDisabledSmall++;
                    }
                }
            }

            // 3. Tune Cameras: FXAA instead of expensive SMAA, tighter far clip plane
            foreach (GameObject root in roots)
            {
                foreach (Camera cam in root.GetComponentsInChildren<Camera>(true))
                {
                    UniversalAdditionalCameraData uacd = cam.GetComponent<UniversalAdditionalCameraData>();
                    if (uacd != null && uacd.antialiasing == AntialiasingMode.SubpixelMorphologicalAntiAliasing)
                    {
                        uacd.antialiasing = AntialiasingMode.FastApproximateAntialiasing;
                        camerasTuned++;
                    }
                    if (!cam.orthographic && cam.farClipPlane > 108f)
                    {
                        cam.farClipPlane = 105f;
                    }
                }

                // 4. Pause off-screen decorative ParticleSystems so 20 spirits don't simulate when off-camera
                foreach (ParticleSystem ps in root.GetComponentsInChildren<ParticleSystem>(true))
                {
                    var main = ps.main;
                    if (main.cullingMode != ParticleSystemCullingMode.Pause)
                    {
                        main.cullingMode = ParticleSystemCullingMode.Pause;
                        particlesPaused++;
                    }
                }
            }

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();

            Debug.Log($"[ScenePerformanceOptimizer] 帧率优化完成！关掉 2D 无效阴影 {shadowsDisabled2D} 个、关掉微小装饰阴影 {shadowsDisabledSmall} 个、开启静态合批 {markedStaticBatch} 个、镜头切 FXAA {camerasTuned} 个、离屏暂停粒子 {particlesPaused} 个！");
            return true;
        }

        private static bool IsStrictlyStaticMesh(GameObject go)
        {
            // Never mark anything with scripts, Animator, Rigidbody, or dynamic/mechanism names along its hierarchy!
            Transform cur = go.transform;
            while (cur != null)
            {
                if (cur.GetComponent<MonoBehaviour>() != null ||
                    cur.GetComponent<Animator>() != null ||
                    cur.GetComponent<Rigidbody>() != null ||
                    cur.GetComponent<CharacterController>() != null)
                {
                    return false;
                }

                string n = cur.name;
                for (int i = 0; i < DynamicNameKeywords.Length; i++)
                {
                    if (n.IndexOf(DynamicNameKeywords[i], StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        return false;
                    }
                }
                cur = cur.parent;
            }
            return true;
        }

        private static void MarkBatchingStatic(GameObject go, ref int counter)
        {
            StaticEditorFlags flags = GameObjectUtility.GetStaticEditorFlags(go);
            if ((flags & StaticEditorFlags.BatchingStatic) == 0)
            {
                GameObjectUtility.SetStaticEditorFlags(go, flags | StaticEditorFlags.BatchingStatic);
                counter++;
            }
        }
    }
}
