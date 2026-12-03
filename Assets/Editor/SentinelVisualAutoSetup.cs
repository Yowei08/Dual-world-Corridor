using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace DualWorldCorridor.EditorTools
{
    /// <summary>
    /// Creates 4 harmonized URP Lit materials for Sentinel_PendulumGuard.fbx, remaps them cleanly,
    /// replaces placeholder visuals on all SentinelAI enemies in Map1_Whitebox_Flow_v2.unity
    /// (enabling Sentinel_Shield automatically when isShielded == true), and attaches SentinelVisualAnimator.
    /// </summary>
    [InitializeOnLoad]
    public static class SentinelVisualAutoSetup
    {
        private const string FbxPath = "Assets/Art/Monsters/Sentinel/Sentinel_PendulumGuard.fbx";
        private const string MatDir = "Assets/Art/Monsters/Sentinel/Materials";
        private const string TargetScenePath = "Assets/Scenes/Map1_Whitebox_Flow_v2.unity";
        private const string SetupDoneKey = "DualWorldCorridor_SentinelVisualAutoSetup_v4";

        static SentinelVisualAutoSetup()
        {
            if (EditorPrefs.GetBool(SetupDoneKey, false))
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
            if (EditorPrefs.GetBool(SetupDoneKey, false))
            {
                return;
            }
            if (!File.Exists(FbxPath))
            {
                return;
            }
            if (RunFullSetup())
            {
                EditorPrefs.SetBool(SetupDoneKey, true);
            }
        }

        [MenuItem("Tools/小怪模型一键替换 (Sentinel_PendulumGuard)")]
        public static void RunFromMenu()
        {
            RunFullSetup();
        }

        public static bool RunFullSetup()
        {
            if (!Directory.Exists(MatDir))
            {
                Directory.CreateDirectory(MatDir);
            }

            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit");
            if (urpLit == null)
            {
                Debug.LogError("[SentinelVisualAutoSetup] 找不到 Universal Render Pipeline/Lit Shader!");
                return false;
            }

            Material darkStone = CreateOrUpdateMat($"{MatDir}/Sentinel_DarkStone_Mat.mat", urpLit,
                new Color(0.15f, 0.19f, 0.24f, 1f), metallic: 0.06f, smoothness: 0.24f, emission: Color.black);
            Material trimStone = CreateOrUpdateMat($"{MatDir}/Sentinel_TrimStone_Mat.mat", urpLit,
                new Color(0.30f, 0.34f, 0.40f, 1f), metallic: 0.10f, smoothness: 0.34f, emission: Color.black);
            Material brass = CreateOrUpdateMat($"{MatDir}/Sentinel_AntiqueBrass_Mat.mat", urpLit,
                new Color(0.68f, 0.50f, 0.28f, 1f), metallic: 0.86f, smoothness: 0.66f, emission: Color.black);
            Material eyeGlow = CreateOrUpdateMat($"{MatDir}/Sentinel_EyeGlow_Mat.mat", urpLit,
                new Color(0.95f, 0.18f, 0.12f, 1f), metallic: 0.0f, smoothness: 0.88f, emission: new Color(2.1f, 0.30f, 0.16f, 1f));

            // Remap FBX material slots to our URP Lit materials
            ModelImporter importer = AssetImporter.GetAtPath(FbxPath) as ModelImporter;
            if (importer == null)
            {
                Debug.LogError("[SentinelVisualAutoSetup] 找不到 FBX: " + FbxPath);
                return false;
            }

            importer.materialImportMode = ModelImporterMaterialImportMode.ImportViaMaterialDescription;
            importer.materialLocation = ModelImporterMaterialLocation.InPrefab;
            importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), "Sentinel_DarkStone_Mat"), darkStone);
            importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), "Sentinel_TrimStone_Mat"), trimStone);
            importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), "Sentinel_AntiqueBrass_Mat"), brass);
            importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), "Sentinel_EyeGlow_Mat"), eyeGlow);
            importer.SaveAndReimport();

            GameObject sentinelPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(FbxPath);
            if (sentinelPrefab == null)
            {
                Debug.LogError("[SentinelVisualAutoSetup] 无法加载 Sentinel_PendulumGuard.fbx!");
                return false;
            }

            Scene activeScene = SceneManager.GetActiveScene();
            if (activeScene.path != TargetScenePath && File.Exists(TargetScenePath))
            {
                activeScene = EditorSceneManager.OpenScene(TargetScenePath, OpenSceneMode.Single);
            }

            // Find ALL guard enemies in scene: SentinelAI, StaticGuard, ShieldGuard, and any SentinelRedTint guard
            var guardSet = new System.Collections.Generic.HashSet<GameObject>();
            foreach (GameObject rootObj in activeScene.GetRootGameObjects())
            {
                foreach (SentinelAI ai in rootObj.GetComponentsInChildren<SentinelAI>(true))
                {
                    guardSet.Add(ai.gameObject);
                }
                foreach (StaticGuard sg in rootObj.GetComponentsInChildren<StaticGuard>(true))
                {
                    guardSet.Add(sg.gameObject);
                }
                foreach (ShieldGuard shg in rootObj.GetComponentsInChildren<ShieldGuard>(true))
                {
                    guardSet.Add(shg.gameObject);
                }
                foreach (SentinelRedTint rt in rootObj.GetComponentsInChildren<SentinelRedTint>(true))
                {
                    guardSet.Add(rt.gameObject);
                }
            }

            int replacedCount = 0;
            foreach (GameObject go in guardSet)
            {
                // Detect whether this guard should carry the floating Shield
                bool isShielded = go.name.IndexOf("Shield", System.StringComparison.OrdinalIgnoreCase) >= 0
                    || go.name.Contains("盾")
                    || go.GetComponent<ShieldDropSpawner>() != null
                    || go.GetComponent<ShieldGuard>() != null;

                SentinelAI ai = go.GetComponent<SentinelAI>();
                if (ai != null)
                {
                    SerializedObject so = new SerializedObject(ai);
                    SerializedProperty shieldProp = so.FindProperty("isShielded");
                    if (shieldProp != null && shieldProp.boolValue)
                    {
                        isShielded = true;
                    }
                }

                // Remove whitebox SentinelRedTint component completely because its [ExecuteAlways] OnValidate()
                // still paints all child renderers solid red even when disabled!
                foreach (SentinelRedTint rt in go.GetComponentsInChildren<SentinelRedTint>(true))
                {
                    Object.DestroyImmediate(rt);
                }

                // Disable any direct MeshRenderer on the root object itself (keep colliders & scripts untouched!)
                foreach (Renderer rootR in go.GetComponents<Renderer>())
                {
                    rootR.enabled = false;
                }

                // Hide existing whitebox placeholder renderers (keep colliders/triggers/Plinth intact; remove old visual if re-running)
                for (int i = 0; i < go.transform.childCount; i++)
                {
                    Transform ch = go.transform.GetChild(i);
                    if (ch.name == "Sentinel_Pendulum_Visual")
                    {
                        Object.DestroyImmediate(ch.gameObject);
                        i--;
                        continue;
                    }

                    foreach (Renderer cr in ch.GetComponentsInChildren<Renderer>(true))
                    {
                        cr.enabled = false;
                    }
                }

                // Compute clean local floor offset so the pendulum tip hovers right above the floor
                float floorOffsetY = 0f;
                CharacterController cc = go.GetComponent<CharacterController>();
                if (cc != null)
                {
                    floorOffsetY = cc.center.y - cc.height * 0.5f;
                }
                else
                {
                    Collider col = go.GetComponent<Collider>();
                    if (col != null)
                    {
                        floorOffsetY = col.bounds.min.y - go.transform.position.y;
                    }
                }

                GameObject visual = (GameObject)PrefabUtility.InstantiatePrefab(sentinelPrefab, go.transform);
                visual.name = "Sentinel_Pendulum_Visual";
                visual.transform.localPosition = new Vector3(0f, floorOffsetY, 0f);
                visual.transform.localRotation = Quaternion.identity;
                visual.transform.localScale = Vector3.one;

                // Toggle Shield node cleanly according to isShielded!
                Transform shieldNode = visual.GetComponentsInChildren<Transform>(true)
                    .FirstOrDefault(t => t.name == "Sentinel_Shield");
                if (shieldNode != null)
                {
                    shieldNode.gameObject.SetActive(isShielded);
                }

                // Clear any leftover red MaterialPropertyBlocks on visual renderers
                foreach (Renderer vr in visual.GetComponentsInChildren<Renderer>(true))
                {
                    vr.SetPropertyBlock(null);
                }

                if (visual.GetComponent<SentinelVisualAnimator>() == null)
                {
                    visual.AddComponent<SentinelVisualAnimator>();
                }

                // Point StaticGuard / ShieldGuard visual body reference to our new Sentinel_Pendulum_Visual
                // so hit-punch feedback and death hide apply directly to the new model!
                StaticGuard staticGuard = go.GetComponent<StaticGuard>();
                if (staticGuard != null)
                {
                    staticGuard.body = visual.transform;
                }
                ShieldGuard shieldGuard = go.GetComponent<ShieldGuard>();
                if (shieldGuard != null)
                {
                    shieldGuard.body = visual.transform;
                }

                replacedCount++;
            }

            if (replacedCount > 0)
            {
                EditorSceneManager.MarkSceneDirty(activeScene);
                EditorSceneManager.SaveScene(activeScene);
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log($"[SentinelVisualAutoSetup] 已替换场景中 {replacedCount} 个 SentinelAI 小怪为悬浮时痕钟摆守卫模型（含持盾自动识别与悬浮动画）！");
            return true;
        }

        private static Material CreateOrUpdateMat(string path, Shader shader, Color baseColor, float metallic, float smoothness, Color emission)
        {
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, path);
            }
            else
            {
                mat.shader = shader;
            }

            mat.SetColor("_BaseColor", baseColor);
            mat.SetFloat("_Metallic", metallic);
            mat.SetFloat("_Smoothness", smoothness);

            if (emission.maxColorComponent > 0.01f)
            {
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", emission);
                mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            }
            else
            {
                mat.DisableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", Color.black);
            }

            EditorUtility.SetDirty(mat);
            return mat;
        }
    }
}
