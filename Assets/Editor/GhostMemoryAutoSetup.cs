using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace DualWorldCorridor.EditorTools
{
    /// <summary>
    /// Creates translucent Sky: Children of the Light spirit materials (3D Ice-Blue + 2D Warm-Gold),
    /// configures the 3 sculpted full-body Spirit Ancestor FBXs, and deploys all 10 poetic memory
    /// spirit echoes across Map1_Whitebox_Flow_v2.unity (in both 3DWorld and 2DWorld) with stardust VFX.
    /// </summary>
    [InitializeOnLoad]
    public static class GhostMemoryAutoSetup
    {
        private const string SpiritDir = "Assets/Art/NPC/SpiritAncestors";
        private const string MatDir = "Assets/Art/NPC/SpiritAncestors/Materials";
        private const string ShaderName = "Custom/SkyAncestorGhost";
        private const string DustMatPath = "Assets/Art/Reality_Atmosphere/TimewornDustMote.mat";
        private const string TargetScenePath = "Assets/Scenes/Map1_Whitebox_Flow_v2.unity";
        private const string SetupDoneKey = "DualWorldCorridor_GhostMemoryAutoSetup_v1";

        private struct SpiritSpotSpec
        {
            public string id;
            public string poseFbx;      // Spirit_PoseA_Shrug / Spirit_PoseB_Sigh / Spirit_PoseC_Welcome
            public string[] anchorNames;
            public Vector3 offset3D;
            public float yaw3D;
            public Vector3 fallback3D;
            public string text3D;
            public string text2D;
        }

        private static readonly SpiritSpotSpec[] All10Spots = new[]
        {
            new SpiritSpotSpec
            {
                id = "01_ReceptionArch",
                poseFbx = "Spirit_PoseC_Welcome",
                anchorNames = new[] { "Player3D", "Reception_Entry_Crown", "01_Reception" },
                offset3D = new Vector3(4.8f, 0f, 2.4f),
                yaw3D = 205f,
                fallback3D = new Vector3(-25.5f, 0f, 2.4f),
                text3D = "时针停在 23:59 已经十年，连尘埃都忘了如何下落。",
                text2D = "红毯刚刚铺展到尽头，整座圣殿正屏息等待明早九点的钟声。"
            },
            new SpiritSpotSpec
            {
                id = "02_GreenhouseTree",
                poseFbx = "Spirit_PoseB_Sigh",
                anchorNames = new[] { "Sprout_And_Stump", "M_3D_Tree_Ramp", "Tree_Deck_Crown_05" },
                offset3D = new Vector3(-2.4f, 0f, 2.2f),
                yaw3D = 165f,
                fallback3D = new Vector3(36f, 0f, 2.2f),
                text3D = "石缝里的枯木还记得十年前那一壶清水的温度。",
                text2D = "在分毫不差的精密机械之间，唯有新芽正悄悄向着阳光倾斜。"
            },
            new SpiritSpotSpec
            {
                id = "03_CrossHallGears",
                poseFbx = "Spirit_PoseA_Shrug",
                anchorNames = new[] { "Central_Lever", "Mech_105_GearPair", "Gear_Left" },
                offset3D = new Vector3(-2.8f, 0f, 2.4f),
                yaw3D = 175f,
                fallback3D = new Vector3(145f, 4f, 2.4f),
                text3D = "隔着整座深渊的两只齿轮，在各自的孤独里静止了十年。",
                text2D = "换个角度望去，原本遥不可及的齿牙正严丝合缝地彼此相拥。"
            },
            new SpiritSpotSpec
            {
                id = "04_WorkshopChain",
                poseFbx = "Spirit_PoseB_Sigh",
                anchorNames = new[] { "Weight_Pressure_Plate", "Counterweight", "01_Counterweight_Hall" },
                offset3D = new Vector3(-3.0f, 0f, 2.6f),
                yaw3D = 170f,
                fallback3D = new Vector3(245f, 6f, 2.6f),
                text3D = "绷得太紧的铁链，往往最先在无声处断裂。",
                text2D = "纸张与黄铜各司其职，轻与重在时光的两端维持着微妙的平衡。"
            },
            new SpiritSpotSpec
            {
                id = "05_PrismHall",
                poseFbx = "Spirit_PoseA_Shrug",
                anchorNames = new[] { "Prism_Wheel", "Receiver_Crystal", "A2_3D_Prism_Slider_03" },
                offset3D = new Vector3(-2.6f, 0f, 2.5f),
                yaw3D = 185f,
                fallback3D = new Vector3(360f, 8f, 2.5f),
                text3D = "“99.7%……为什么永远差了那千分之三的完美？”",
                text2D = "一束阳光穿过棱镜的折射，原来微小的偏差也能化作彩虹。"
            },
            new SpiritSpotSpec
            {
                id = "06_EchoPlates",
                poseFbx = "Spirit_PoseB_Sigh",
                anchorNames = new[] { "B_Reality_Exit_Plate", "A_Past_Clone_Plate", "05_Echo_Plate_Tiers" },
                offset3D = new Vector3(-2.5f, 0f, 2.4f),
                yaw3D = 175f,
                fallback3D = new Vector3(458f, 10.4f, 2.4f),
                text3D = "空旷的回廊里，只剩下一个执拗的背影在反复校准刻度。",
                text2D = "昨夜留下的脚印还散发着微光，静静托住了此刻前行的步伐。"
            },
            new SpiritSpotSpec
            {
                id = "07_GiantBellSanctum",
                poseFbx = "Spirit_PoseA_Shrug",
                anchorNames = new[] { "Giant_Bell", "Bell_To_Cliff_Ramp", "Bell_3D_Return_Ramp_759.0_37.2_10.7" },
                offset3D = new Vector3(-3.2f, 0f, 2.8f),
                yaw3D = 180f,
                fallback3D = new Vector3(725f, 20f, 2.8f),
                text3D = "那尊悬在崖外的巨像，只是被过度校准后失控的执念外壳。",
                text2D = "沉睡的黄铜天钟仍在等待一记清脆的撞击，唤醒整片云海。"
            },
            new SpiritSpotSpec
            {
                id = "08_CloudColonnade",
                poseFbx = "Spirit_PoseB_Sigh",
                anchorNames = new[] { "Star_Leap_03", "05_Star_Leap_Colonnade", "Star_Leap_03_Crown" },
                offset3D = new Vector3(0f, 0f, 2.4f),
                yaw3D = 180f,
                fallback3D = new Vector3(835f, 22f, 2.4f),
                text3D = "大爆炸前最后一秒，大门的黄铜插销是从内侧被亲手合上的。",
                text2D = "所有人都离开了展厅，唯有设计者独自留在了 23:59 的光影里。"
            },
            new SpiritSpotSpec
            {
                id = "09_AscensionStairs",
                poseFbx = "Spirit_PoseA_Shrug",
                anchorNames = new[] { "Finale_Prep_Court", "07_Ascension_And_Altar", "Start_Act04" },
                offset3D = new Vector3(-2.5f, 0f, 2.6f),
                yaw3D = 185f,
                fallback3D = new Vector3(890f, 24f, 2.6f),
                text3D = "碎裂的斗篷与星环一片片归位，记忆终于拼出了自己的模样。",
                text2D = "当年亲手锁上的那道门，如今正等待着同一双手将它重新推开。"
            },
            new SpiritSpotSpec
            {
                id = "10_StarAltarGate",
                poseFbx = "Spirit_PoseC_Welcome",
                anchorNames = new[] { "M_3D_Energy_Altar", "Altar_Left_Obelisk", "A4_3D_Starlight_Exit_Arch_Arch_06" },
                offset3D = new Vector3(-3.0f, 0f, 2.6f),
                yaw3D = 195f,
                fallback3D = new Vector3(940f, 26f, 2.6f),
                text3D = "接纳那 0.3% 的裂痕，让第一缕晨光重新照进云端。",
                text2D = "永恒定格在最无瑕的一瞬，再也没有风霜，也再也没有明天。"
            }
        };

        static GhostMemoryAutoSetup()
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
            if (!File.Exists($"{SpiritDir}/Spirit_PoseA_Shrug.fbx"))
            {
                return;
            }
            if (RunFullSetup())
            {
                EditorPrefs.SetBool(SetupDoneKey, true);
            }
        }

        [MenuItem("Tools/幽灵残影NPC一键部署 (10处意境先祖)")]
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

            Shader ghostShader = Shader.Find(ShaderName);
            if (ghostShader == null)
            {
                Debug.LogError("[GhostMemoryAutoSetup] 找不到 Shader: " + ShaderName);
                return false;
            }

            // 1. Create 3D (Ice-Blue) and 2D (Warm Amber-Gold) translucent spirit materials
            Material mat3DBody = CreateGhostMat($"{MatDir}/Mat_SkySpirit_3D_Body.mat", ghostShader,
                new Color(0.45f, 0.82f, 1.0f, 0.55f), new Color(1.12f, 1.38f, 1.62f, 1f),
                rimPower: 2.0f, alpha: 0.44f, fadeBottom: 0.02f, fadeRange: 0.56f);

            Material mat3DHair = CreateGhostMat($"{MatDir}/Mat_SkySpirit_3D_Hair.mat", ghostShader,
                new Color(0.92f, 0.97f, 1.05f, 0.78f), new Color(1.38f, 1.48f, 1.65f, 1f),
                rimPower: 1.7f, alpha: 0.74f, fadeBottom: -0.5f, fadeRange: 0.2f);

            Material mat2DBody = CreateGhostMat($"{MatDir}/Mat_SkySpirit_2D_Body.mat", ghostShader,
                new Color(1.0f, 0.78f, 0.44f, 0.58f), new Color(1.48f, 1.22f, 0.72f, 1f),
                rimPower: 2.0f, alpha: 0.48f, fadeBottom: 0.02f, fadeRange: 0.52f);

            Material mat2DHair = CreateGhostMat($"{MatDir}/Mat_SkySpirit_2D_Hair.mat", ghostShader,
                new Color(1.15f, 1.05f, 0.86f, 0.82f), new Color(1.55f, 1.38f, 0.98f, 1f),
                rimPower: 1.7f, alpha: 0.78f, fadeBottom: -0.5f, fadeRange: 0.2f);

            // Remap FBX default material slots to 3D ghost materials
            string[] poses = { "Spirit_PoseA_Shrug", "Spirit_PoseB_Sigh", "Spirit_PoseC_Welcome" };
            foreach (string p in poses)
            {
                string fbxPath = $"{SpiritDir}/{p}.fbx";
                ModelImporter imp = AssetImporter.GetAtPath(fbxPath) as ModelImporter;
                if (imp != null)
                {
                    imp.materialImportMode = ModelImporterMaterialImportMode.ImportViaMaterialDescription;
                    imp.materialLocation = ModelImporterMaterialLocation.InPrefab;
                    imp.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), "SkySpirit_Body_Mat"), mat3DBody);
                    imp.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), "SkySpirit_Hair_Mat"), mat3DHair);
                    imp.SaveAndReimport();
                }
            }

            Material dustMat = AssetDatabase.LoadAssetAtPath<Material>(DustMatPath);

            Scene activeScene = SceneManager.GetActiveScene();
            if (activeScene.path != TargetScenePath && File.Exists(TargetScenePath))
            {
                activeScene = EditorSceneManager.OpenScene(TargetScenePath, OpenSceneMode.Single);
            }

            GameObject world3D = FindRootByName(activeScene, "3DWorld");
            GameObject world2D = FindRootByName(activeScene, "2DWorld");
            if (world3D == null)
            {
                Debug.LogWarning("[GhostMemoryAutoSetup] 当前场景未找到 3DWorld，跳过场景部署。");
                return false;
            }

            // Create clean containers (replacing any previous auto-deployed container cleanly)
            Transform container3D = RecreateContainer(world3D.transform, "NPC_SpiritMemories_3D");
            Transform container2D = world2D != null ? RecreateContainer(world2D.transform, "NPC_SpiritMemories_2D") : null;

            int deployed3D = 0;
            int deployed2D = 0;

            foreach (SpiritSpotSpec spot in All10Spots)
            {
                GameObject posePrefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{SpiritDir}/{spot.poseFbx}.fbx");
                if (posePrefab == null)
                {
                    continue;
                }

                // Resolve landmark anchor inside 3DWorld
                Vector3 basePos3D = ResolveAnchorPosition(world3D.transform, spot.anchorNames, spot.fallback3D) + spot.offset3D;
                basePos3D.y = SnapToFloorY(basePos3D, basePos3D.y) + 0.18f; // Hover 18cm off ground like Sky spirits!

                // Spawn 3D Reality Spirit (Ice-Blue)
                SpawnSpiritInstance(
                    $"Spirit3D_{spot.id}",
                    container3D,
                    posePrefab,
                    basePos3D,
                    Quaternion.Euler(0f, spot.yaw3D, 0f),
                    1.18f,
                    mat3DBody,
                    mat3DHair,
                    dustMat,
                    spot.text3D,
                    spot.text2D,
                    is2DSpirit: false);
                deployed3D++;

                // Spawn synchronized 2D Past Spirit (Warm Amber-Gold) inside 2DWorld!
                if (container2D != null)
                {
                    Vector3 basePos2D = new Vector3(basePos3D.x, basePos3D.y, -0.35f);
                    // Face slightly toward the 2D side-view camera (rotY = 165 deg so front-3/4 silhouette & pose read clearly!)
                    SpawnSpiritInstance(
                        $"Spirit2D_{spot.id}",
                        container2D,
                        posePrefab,
                        basePos2D,
                        Quaternion.Euler(0f, 165f, 0f),
                        1.18f,
                        mat2DBody,
                        mat2DHair,
                        dustMat,
                        spot.text3D,
                        spot.text2D,
                        is2DSpirit: true);
                    deployed2D++;
                }
            }

            EditorSceneManager.MarkSceneDirty(activeScene);
            EditorSceneManager.SaveScene(activeScene);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            Debug.Log($"[GhostMemoryAutoSetup] 已在场景中部署 {deployed3D} 处 3D 冰蓝先祖残影 + {deployed2D} 处 2D 暖金往昔残影（含全部 10 组意境文案与星尘粒子）！");
            return true;
        }

        private static void SpawnSpiritInstance(
            string objName,
            Transform parent,
            GameObject prefab,
            Vector3 worldPos,
            Quaternion worldRot,
            float scale,
            Material bodyMat,
            Material hairMat,
            Material dustMat,
            string text3D,
            string text2D,
            bool is2DSpirit)
        {
            GameObject spirit = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            spirit.name = objName;
            spirit.transform.position = worldPos;
            spirit.transform.rotation = worldRot;
            spirit.transform.localScale = Vector3.one * scale;

            // Remove any colliders on ghost meshes so player never bumps or attacks a ghost
            foreach (Collider c in spirit.GetComponentsInChildren<Collider>(true))
            {
                Object.DestroyImmediate(c);
            }

            // Assign dual ghost materials (Body + Luminous Hair) and disable shadows
            foreach (Renderer r in spirit.GetComponentsInChildren<Renderer>(true))
            {
                Material[] src = r.sharedMaterials;
                Material[] dst = new Material[src.Length];
                for (int i = 0; i < dst.Length; i++)
                {
                    dst[i] = (i == 1 || (src[i] != null && src[i].name.Contains("Hair"))) ? hairMat : bodyMat;
                }
                r.sharedMaterials = dst;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                r.receiveShadows = false;
            }

            // Text spawn point cleanly above spirit's head
            GameObject spawnPt = new GameObject("TextSpawnPoint");
            spawnPt.transform.SetParent(spirit.transform, false);
            spawnPt.transform.localPosition = new Vector3(0f, 2.05f, is2DSpirit ? -0.35f : 0f);

            // Ethereal stardust aura ParticleSystem
            AddStardustParticles(spirit.transform, dustMat, is2DSpirit);

            // Attach upgraded GhostMemoryDecor with dual 3D/2D texts
            GhostMemoryDecor decor = spirit.AddComponent<GhostMemoryDecor>();
            decor.autoTriggerOnApproach = true;
            decor.triggerRadius = is2DSpirit ? 4.0f : 4.6f;
            decor.textSpawnPoint = spawnPt.transform;
            decor.memoryText3D = text3D;
            decor.useDifferentTextIn2D = true;
            decor.memoryText2D = text2D;
            decor.floatDistance = 0.95f;
            decor.floatDuration = 4.8f;
            decor.retriggerCooldown = 4.0f;
            decor.is2DSpirit = is2DSpirit;
        }

        private static void AddStardustParticles(Transform parent, Material dustMat, bool is2D)
        {
            GameObject psObj = new GameObject("Spirit_Stardust");
            psObj.transform.SetParent(parent, false);
            psObj.transform.localPosition = new Vector3(0f, 0.95f, 0f);

            ParticleSystem ps = psObj.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.loop = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(1.8f, 3.2f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.08f, 0.24f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.04f, 0.09f);
            main.startColor = is2D
                ? new ParticleSystem.MinMaxGradient(new Color(1.0f, 0.92f, 0.65f, 0.85f), new Color(1.0f, 0.80f, 0.45f, 0.70f))
                : new ParticleSystem.MinMaxGradient(new Color(0.88f, 0.96f, 1.0f, 0.85f), new Color(0.55f, 0.86f, 1.0f, 0.70f));
            main.maxParticles = 32;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.gravityModifier = -0.04f; // Gently float upward!

            var emission = ps.emission;
            emission.rateOverTime = 10f;

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(0.75f, 1.45f, 0.65f);

            var colorOverLife = ps.colorOverLifetime;
            colorOverLife.enabled = true;
            Gradient grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.95f, 0.25f), new GradientAlphaKey(0.8f, 0.7f), new GradientAlphaKey(0f, 1f) }
            );
            colorOverLife.color = new ParticleSystem.MinMaxGradient(grad);

            ParticleSystemRenderer psr = psObj.GetComponent<ParticleSystemRenderer>();
            if (dustMat != null)
            {
                psr.sharedMaterial = dustMat;
            }
            else
            {
                Shader defaultPs = Shader.Find("Universal Render Pipeline/Particles/Unlit");
                if (defaultPs != null)
                {
                    psr.sharedMaterial = new Material(defaultPs);
                }
            }
            psr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            psr.receiveShadows = false;
        }

        private static Transform RecreateContainer(Transform parent, string name)
        {
            Transform existing = parent.Find(name);
            if (existing != null)
            {
                Object.DestroyImmediate(existing.gameObject);
            }
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = Vector3.zero;
            go.transform.localRotation = Quaternion.identity;
            go.transform.localScale = Vector3.one;
            return go.transform;
        }

        private static GameObject FindRootByName(Scene scene, string name)
        {
            return scene.GetRootGameObjects().FirstOrDefault(r => r.name == name);
        }

        private static Vector3 ResolveAnchorPosition(Transform worldRoot, string[] candidateNames, Vector3 fallback)
        {
            Transform[] all = worldRoot.GetComponentsInChildren<Transform>(true);
            foreach (string cname in candidateNames)
            {
                Transform found = all.FirstOrDefault(t => t.name == cname);
                if (found != null)
                {
                    return found.position;
                }
            }
            return fallback;
        }

        private static float SnapToFloorY(Vector3 samplePos, float fallbackY)
        {
            Vector3 origin = new Vector3(samplePos.x, samplePos.y + 4.0f, samplePos.z);
            if (Physics.Raycast(origin, Vector3.down, out RaycastHit hit, 12.0f, ~0, QueryTriggerInteraction.Ignore))
            {
                return hit.point.y;
            }
            return fallbackY;
        }

        private static Material CreateGhostMat(string path, Shader shader, Color mainCol, Color rimCol, float rimPower, float alpha, float fadeBottom, float fadeRange)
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

            mat.SetColor("_MainColor", mainCol);
            mat.SetColor("_RimColor", rimCol);
            mat.SetFloat("_RimPower", rimPower);
            mat.SetFloat("_OverallAlpha", alpha);
            mat.SetFloat("_FadeBottom", fadeBottom);
            mat.SetFloat("_FadeRange", fadeRange);
            mat.SetFloat("_ShimmerSpeed", 1.6f);
            EditorUtility.SetDirty(mat);
            return mat;
        }
    }
}
