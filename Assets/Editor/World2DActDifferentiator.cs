using System;
using System.Collections.Generic;
using System.IO;
using Timeworn.Art.Act2D;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace Timeworn.EditorTools
{
    /// <summary>
    /// Automatically differentiates the 4 Acts and indoor rooms inside 2DWorld so each Act has:
    /// 1) A distinct storybook 2D Past color palette (Act1 Honey-Peach, Act2 Celadon-Jade & Brass,
    ///    Act3 Twilight Lavender-Rose, Act4 Celestial Ivory-Indigo-Gold) — without touching 3DWorld materials!
    /// 2) Monumental 2D cross-section Act Gateways (with Act emblems & Chinese chapter plaques) and
    ///    sub-room cutaway dividers matching 3DWorld's exact room layout (ZERO colliders, 100% BatchingStatic).
    /// 3) Smooth Camera2DActTheme sky-tint transitions & chapter title banner across Acts 1-4.
    /// </summary>
    [InitializeOnLoad]
    public static class World2DActDifferentiator
    {
        private const string PrefKey = "World2DActDifferentiator_Applied_v3";
        private const string MainScenePath = "Assets/Scenes/Map1_Whitebox_Flow_v2.unity";
        private const string DividersRootName = "Act2D_Dividers";
        private const string MatDir = "Assets/Art/Act2D_Atmosphere/Materials";

        private const string Act2PalettePath = "Assets/Art/Act2_Workshop/Workshop_Palette.asset";
        private const string Act3PalettePath = "Assets/Art/Act3_Archives/Palette.asset";
        private const string Act4PalettePath = "Assets/Art/Act4_Finale/Palette.asset";
        private const string RoadMatsPath    = "Assets/Art/RoadDressing/RoadDressing_Materials.asset";

        private const float World2DZ = 200f;
        private const int GroundLayer = 6;

        private struct ActThemeVisual
        {
            public Material WallMat;
            public Material TrimMat;
            public Material AccentMat;
            public Material DarkMat;
            public Material BackPanelMat;
            public Material GlowMat;
        }

        // Sub-room cutaway divider positions inside each Act (excluding the 3 major Act gates)
        private static readonly (string label, int act, float x, float y)[] SubRoomDividers =
        {
            ("Div_1_1to2", 1, -11.9f, -0.6f),
            ("Div_1_2to3", 1,  16.0f,  0.0f),
            ("Div_1_3to4", 1,  47.5f,  2.0f),
            ("Div_1_4to5", 1,  77.5f,  3.5f),
            ("Div_1_5Out", 1, 139.5f,  3.5f),

            ("Div_2_1to2", 2, 252.0f,  6.0f),
            ("Div_2_2to3", 2, 296.0f,  6.4f),
            ("Div_2_3Out", 2, 380.0f,  6.5f),
            ("Div_2_4In",  2, 432.0f, 10.2f),
            ("Div_2_4Out", 2, 465.0f, 10.2f),

            ("Div_3_1to2", 3, 581.5f, 16.8f),

            ("Div_4_1Out", 4, 696.0f, 18.5f),
            ("Div_4_2In",  4, 860.5f, 24.0f),
        };

        static World2DActDifferentiator()
        {
            if (EditorPrefs.GetBool(PrefKey, false)) return;

            EditorApplication.delayCall += () =>
            {
                if (EditorApplication.isPlayingOrWillChangePlaymode) return;
                if (EditorPrefs.GetBool(PrefKey, false)) return;

                try
                {
                    ApplyAll(interactive: false);
                    EditorPrefs.SetBool(PrefKey, true);
                }
                catch (Exception ex)
                {
                    Debug.LogError("[World2DActDifferentiator] Auto-setup failed: " + ex);
                }
            };
        }

        [MenuItem("Tools/2D世界四幕配色与关卡分隔一键美化")]
        public static void RunFromMenu()
        {
            ApplyAll(interactive: true);
            EditorPrefs.SetBool(PrefKey, true);
        }

        [MenuItem("Tools/移除2D关卡分隔装饰（保留四幕配色）")]
        public static void RemoveDividersOnly()
        {
            Scene scene = SceneManager.GetActiveScene();
            GameObject world2D = FindRootByName(scene, "2DWorld");
            if (world2D == null) return;
            Transform existing = world2D.transform.Find(DividersRootName);
            if (existing != null)
            {
                Undo.DestroyObjectImmediate(existing.gameObject);
                EditorSceneManager.MarkSceneDirty(scene);
                Debug.Log("[World2DActDifferentiator] Removed Act2D_Dividers.");
            }
        }

        [MenuItem("Tools/还原2D全部原始背景墙（取消跳台段镂空）")]
        public static void RestoreAllOriginal2DBackgroundWalls()
        {
            Scene scene = SceneManager.GetActiveScene();
            int restored = RestoreDisabledBackgroundWalls(scene);
            GameObject world2D = FindRootByName(scene, "2DWorld");
            if (world2D != null)
            {
                Transform viaducts = world2D.transform.Find(DividersRootName + "/JumpZone_Viaducts");
                if (viaducts != null) UnityEngine.Object.DestroyImmediate(viaducts.gameObject);
            }
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log($"[World2DActDifferentiator] 已还原 {restored} 块原始 2D 背景墙并移除高架跳台背景。");
        }

        public static void ApplyAll(bool interactive)
        {
            // Ensure main scene is loaded
            Scene activeScene = SceneManager.GetActiveScene();
            if (!activeScene.IsValid() || !activeScene.path.EndsWith("Map1_Whitebox_Flow_v2.unity", StringComparison.OrdinalIgnoreCase))
            {
                if (File.Exists(MainScenePath))
                {
                    if (!interactive && activeScene.isDirty)
                    {
                        Debug.LogWarning("[World2DActDifferentiator] Active scene is unsaved and not Map1_Whitebox_Flow_v2; run via Tools menu when ready.");
                        return;
                    }
                    activeScene = EditorSceneManager.OpenScene(MainScenePath, OpenSceneMode.Single);
                }
            }

            if (!Directory.Exists(MatDir))
            {
                Directory.CreateDirectory(MatDir);
            }

            // 1. Upgrade Act 2, Act 3, Act 4 2D Past Palette assets + RoadDressing 2D materials
            int updatedPaletteMats = 0;
            updatedPaletteMats += RecolorAct2WorkshopPalette();
            updatedPaletteMats += RecolorAct3ArchivesPalette();
            updatedPaletteMats += RecolorAct4FinalePalette();
            updatedPaletteMats += RecolorRoadDressing2DMaterials();

            // 2. Build reusable per-Act materials for dividers & generic platform remapping
            ActThemeVisual[] themes = CreateSharedActVisualMaterials();

            // 3. Remap any leftover generic/Act1 peach platforms inside 2DWorld for Act 2/3/4
            //    + Match 2D jump/chasm zones to open-air sky-viaduct backgrounds (hide mismatched closed room walls!)
            GameObject world2D = FindRootByName(activeScene, "2DWorld");
            int remappedRenderers = 0;
            int dividerMeshCount = 0;
            int openedWallCount = 0;
            int jumpZoneCount = 0;

            if (world2D != null)
            {
                // First restore any previously hidden walls so repeated runs are 100% deterministic
                RestoreDisabledBackgroundWalls(activeScene);

                remappedRenderers = RemapGeneric2DPlatformsByAct(world2D, themes);
                dividerMeshCount = Build2DActGatesAndDividers(world2D, themes, activeScene, out openedWallCount, out jumpZoneCount);
            }
            else
            {
                Debug.LogWarning("[World2DActDifferentiator] Could not find 2DWorld root in scene.");
            }

            // 4. Wire Camera2DActTheme onto Camera2D
            bool cameraWired = WireCamera2DActTheme(activeScene);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            EditorSceneManager.MarkSceneDirty(activeScene);
            EditorSceneManager.SaveScene(activeScene);

            string summary =
                $"[World2DActDifferentiator] v3 完成！\n" +
                $"• 四幕 2D 配色已同步更新（{updatedPaletteMats} 个调色板材质 + {remappedRenderers} 个跨幕平台材质）\n" +
                $"• 已自动识别 {jumpZoneCount} 处 2D 跳台/断崖缺口段，并将背后违和的 {openedWallCount} 块封闭宫殿墙/屋顶切为露天云海高架视野（非破坏性隐藏，可一键还原）\n" +
                $"• 已在 2DWorld/{DividersRootName} 生成 3 座跨幕纪念拱门 + 房间界柱 + 跳台段深谷高架桥墩与远景露天拱廊（共 {dividerMeshCount} 块零碰撞静态网格）\n" +
                $"• Camera2D 天空跨幕渐变与章节提示：{(cameraWired ? "已自动挂载" : "未找到 Camera2D")}";

            Debug.Log(summary);
            if (interactive)
            {
                EditorUtility.DisplayDialog("2D 世界四幕与跳台背景优化完成", summary, "太好了");
            }
        }

        // =====================================================================
        // 1. Direct Recoloring of Dedicated Act 2 / 3 / 4 Past (2D) Palettes
        // =====================================================================

        private static int RecolorAct2WorkshopPalette()
        {
            // Act 2 · 精密工坊: Celadon-Jade stone + Ivory-Mint floor + Warm Antique Brass + Luminous Teal
            var map = new Dictionary<string, Color>(StringComparer.OrdinalIgnoreCase)
            {
                { "Workshop_P_Wall",       Hex("#7EB0A6") }, // Soft celadon sandstone
                { "Workshop_P_Facade",     Hex("#8DC0B5") }, // Lighter jade facade
                { "Workshop_P_WallDark",   Hex("#4B7873") }, // Deep verdigris shadow wall
                { "Workshop_P_Stone",      Hex("#9EC7BC") }, // Pale jade masonry
                { "Workshop_P_Floor",      Hex("#DCE7DF") }, // Clean mint-ivory walkway
                { "Workshop_P_Foot",       Hex("#5D8782") }, // Patinated teal plinth
                { "Workshop_P_White",      Hex("#F2F7F2") }, // Luminous celadon white
                { "Workshop_P_Roof",       Hex("#B86E52") }, // Warm terracotta-copper roof
                { "Workshop_P_RoofTrim",   Hex("#E5B257") }, // Burnished brass roof trim
                { "Workshop_P_Brass",      Hex("#D99F40") }, // Rich clockwork brass
                { "Workshop_P_Honey",      Hex("#EBB95E") }, // Warm amber accent
                { "Workshop_P_Coral",      Hex("#CF7E5B") }, // Copper-coral detail
                { "Workshop_P_Cyan",       Hex("#52DCE0") }, // Glowing workshop cyan
                { "Workshop_P_Azure",      Hex("#5EB2BD") }, // Verdigris azure
                { "Workshop_P_PaleMint",   Hex("#A6DED0") }, // Pastel mint highlight
                { "Workshop_P_Leaf",       Hex("#4E9E82") }, // Jade-emerald foliage
                { "Workshop_P_RoseGlass",  Hex("#E6AC75") }, // Amber stained glass
                { "Workshop_P_Sky",        Hex("#A8D5CE") }, // Fresh celadon-mint sky
                { "Workshop_P_Horizon",    Hex("#E6E2CC") }, // Warm parchment horizon
                { "Workshop_P_Sunset",     Hex("#DFCFAF") }, // Soft brass-gold low sky
                { "Workshop_P_Sun",        Hex("#FFF1C2") }, // Warm workshop sun
                { "Workshop_P_Cloud",      Hex("#DCECE7") }, // Celadon-tinted cloud
                { "Workshop_P_CloudWhite", Hex("#F2F9F6") }, // Bright jade-white cloud
                { "Workshop_P_CloudDark",  Hex("#7DA8A3") }, // Muted teal cloud base
            };
            return ApplyColorMapToAsset(Act2PalettePath, map);
        }

        private static int RecolorAct3ArchivesPalette()
        {
            // Act 3 · 天钟秘档: Twilight Lavender-Mauve stone + Dusk Rose roof + Champagne Gold + Violet sky
            var map = new Dictionary<string, Color>(StringComparer.OrdinalIgnoreCase)
            {
                { "A3_P_Wall",       Hex("#B59AC4") }, // Soft twilight lavender stone
                { "A3_P_Stone",      Hex("#C8A8BE") }, // Dusty lilac-rose masonry
                { "A3_P_Block",      Hex("#9C80B0") }, // Muted violet block
                { "A3_P_Floor",      Hex("#EADCE7") }, // Pale rose-ivory floor
                { "A3_P_Edge",       Hex("#FAF0F7") }, // Moonlit pearl edge
                { "A3_P_Foot",       Hex("#6D5585") }, // Deep dusk-violet plinth
                { "A3_P_Shadow",     Hex("#634B7A") }, // Twilight shadow stone
                { "A3_P_Roof",       Hex("#B85872") }, // Dusk rose-crimson roof
                { "A3_P_Rose",       Hex("#D97A96") }, // Romantic dusk rose
                { "A3_P_RoseGlass",  Hex("#EB92B0") }, // Luminous rose stained glass
                { "A3_P_Gold",       Hex("#ECC268") }, // Champagne antique gold
                { "A3_P_Honey",      Hex("#E5AE78") }, // Warm amber-rose highlight
                { "A3_P_Cyan",       Hex("#78D2E6") }, // Ethereal moonlit cyan
                { "A3_P_Azure",      Hex("#869AD1") }, // Twilight periwinkle
                { "A3_P_MintGlass",  Hex("#9AD4CF") }, // Pale silver-mint glass
                { "A3_P_Leaf",       Hex("#7094A8") }, // Silver-blue twilight foliage
                { "A3_P_Sky",        Hex("#AA8EC2") }, // Dreamy twilight violet sky
                { "A3_P_LowSky",     Hex("#D9AFC2") }, // Dusk pink-lavender low sky
                { "A3_P_Horizon",    Hex("#F2CFD0") }, // Rose-peach twilight horizon
                { "A3_P_Sun",        Hex("#FFE8D6") }, // Soft dusk setting sun
                { "A3_P_Cloud",      Hex("#E4D0E2") }, // Lavender-rose cloud
                { "A3_P_CloudWhite", Hex("#F7ECF5") }, // Pale pearl-pink cloud
                { "A3_P_CloudDark",  Hex("#886EA0") }, // Deep violet cloud underside
            };
            return ApplyColorMapToAsset(Act3PalettePath, map);
        }

        private static int RecolorAct4FinalePalette()
        {
            // Act 4 · 云端星坛: Celestial Pearl-Ivory marble + Royal Starlight Indigo + Radiant Sacred Gold
            var map = new Dictionary<string, Color>(StringComparer.OrdinalIgnoreCase)
            {
                { "A4_P_Wall",       Hex("#E8ECF6") }, // Luminous pearl-ivory marble
                { "A4_P_Stone",      Hex("#CDD6EC") }, // Silver-blue celestial stone
                { "A4_P_Block",      Hex("#5C6C9E") }, // Royal twilight-indigo block
                { "A4_P_Floor",      Hex("#F7F4EA") }, // Gilded alabaster floor
                { "A4_P_Edge",       Hex("#FFFFFF") }, // Pure starlight white trim
                { "A4_P_Foot",       Hex("#435285") }, // Deep celestial indigo base
                { "A4_P_Shadow",     Hex("#4E5F96") }, // Starlit indigo shadow
                { "A4_P_Roof",       Hex("#394982") }, // Royal starry dome roof
                { "A4_P_Gold",       Hex("#F7C84B") }, // Radiant sacred gold
                { "A4_P_Honey",      Hex("#FCE07E") }, // Luminous pale gold
                { "A4_P_Rose",       Hex("#DEC2D4") }, // Ethereal pearl-rose accent
                { "A4_P_RoseGlass",  Hex("#F2D99B") }, // Golden celestial stained glass
                { "A4_P_Cyan",       Hex("#6ECBF7") }, // Starlight sky-cyan glow
                { "A4_P_Azure",      Hex("#5D82CC") }, // Celestial royal azure
                { "A4_P_MintGlass",  Hex("#A3DCF5") }, // Starlight crystal glass
                { "A4_P_Leaf",       Hex("#78B2CC") }, // Ethereal sky-silver foliage
                { "A4_P_Sky",        Hex("#7B98D4") }, // Grand celestial blue sky
                { "A4_P_LowSky",     Hex("#AEBCE8") }, // Pale periwinkle upper mist
                { "A4_P_Horizon",    Hex("#F5EAC9") }, // Golden cloud-sea horizon
                { "A4_P_Sun",        Hex("#FFF6C7") }, // Radiant celestial sun
                { "A4_P_Cloud",      Hex("#E6ECFA") }, // Silver-blue cloud sea
                { "A4_P_CloudWhite", Hex("#FAFCFF") }, // Pure bright cloud peak
                { "A4_P_CloudDark",  Hex("#8A9DC9") }, // Soft indigo cloud base
            };
            return ApplyColorMapToAsset(Act4PalettePath, map);
        }

        private static int RecolorRoadDressing2DMaterials()
        {
            var map = new Dictionary<string, Color>(StringComparer.OrdinalIgnoreCase)
            {
                // Act 2 RoadDressing & RoomPartitions 2D
                { "RD_2D_Act2_Curb",   new Color(0.56f, 0.76f, 0.71f) },
                { "RD_2D_Act2_Paver",  new Color(0.79f, 0.86f, 0.82f) },
                { "RD_2D_Act2_Pillar", new Color(0.92f, 0.95f, 0.90f) },
                { "RD_2D_Act2_Runner", new Color(0.84f, 0.62f, 0.28f) },
                { "RD_2D_Act2_Metal",  new Color(0.90f, 0.71f, 0.35f) },
                { "RD_2D_Act2_Arch",   new Color(0.38f, 0.59f, 0.56f) },
                { "RD_2D_Act2_Rubble", new Color(0.67f, 0.80f, 0.75f) },
                { "RD_2D_Act2_Glow",   new Color(0.42f, 0.88f, 0.88f) },

                // Act 3 RoadDressing & RoomPartitions 2D
                { "RD_2D_Act3_Curb",   new Color(0.72f, 0.61f, 0.77f) },
                { "RD_2D_Act3_Paver",  new Color(0.88f, 0.80f, 0.87f) },
                { "RD_2D_Act3_Pillar", new Color(0.97f, 0.92f, 0.96f) },
                { "RD_2D_Act3_Runner", new Color(0.76f, 0.39f, 0.50f) },
                { "RD_2D_Act3_Metal",  new Color(0.92f, 0.75f, 0.42f) },
                { "RD_2D_Act3_Arch",   new Color(0.53f, 0.41f, 0.62f) },
                { "RD_2D_Act3_Rubble", new Color(0.80f, 0.63f, 0.72f) },
                { "RD_2D_Act3_Glow",   new Color(0.94f, 0.66f, 0.78f) },

                // Act 4 RoadDressing & RoomPartitions 2D
                { "RD_2D_Act4_Curb",   new Color(0.90f, 0.92f, 0.97f) },
                { "RD_2D_Act4_Paver",  new Color(0.96f, 0.95f, 0.91f) },
                { "RD_2D_Act4_Pillar", new Color(0.99f, 0.99f, 1.00f) },
                { "RD_2D_Act4_Runner", new Color(0.28f, 0.36f, 0.62f) },
                { "RD_2D_Act4_Metal",  new Color(0.97f, 0.79f, 0.32f) },
                { "RD_2D_Act4_Arch",   new Color(0.34f, 0.43f, 0.68f) },
                { "RD_2D_Act4_Rubble", new Color(0.80f, 0.84f, 0.93f) },
                { "RD_2D_Act4_Glow",   new Color(0.99f, 0.88f, 0.46f) },
            };
            return ApplyColorMapToAsset(RoadMatsPath, map);
        }

        private static int ApplyColorMapToAsset(string assetPath, Dictionary<string, Color> colorMap)
        {
            if (!File.Exists(assetPath)) return 0;

            UnityEngine.Object[] objs = AssetDatabase.LoadAllAssetsAtPath(assetPath);
            int count = 0;
            for (int i = 0; i < objs.Length; i++)
            {
                if (objs[i] is Material mat && colorMap.TryGetValue(mat.name, out Color col))
                {
                    if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", col);
                    if (mat.HasProperty("_Color")) mat.SetColor("_Color", col);
                    if (mat.HasProperty("_EmissionColor") && mat.name.EndsWith("_Glow", StringComparison.OrdinalIgnoreCase))
                    {
                        mat.SetColor("_EmissionColor", col * 1.4f);
                    }
                    EditorUtility.SetDirty(mat);
                    count++;
                }
            }
            return count;
        }

        // =====================================================================
        // 2. Shared Reusable Materials for 2D Dividers & Generic Platform Remap
        // =====================================================================

        private static ActThemeVisual[] CreateSharedActVisualMaterials()
        {
            Shader miniature = Shader.Find("Timeworn/Act1 Miniature");
            if (miniature == null) miniature = Shader.Find("Universal Render Pipeline/Lit");
            Shader unlit = Shader.Find("Universal Render Pipeline/Unlit");
            if (unlit == null) unlit = miniature;

            var themes = new ActThemeVisual[4];

            // Act 1 · Sunlit Honey-Peach & Coral
            themes[0] = new ActThemeVisual
            {
                WallMat      = GetOrCreateMiniatureMat("Act2D_Act1_Wall",      miniature, Hex("#EEBF92"), 0.28f, 0.22f),
                TrimMat      = GetOrCreateMiniatureMat("Act2D_Act1_Trim",      miniature, Hex("#FFF0D6"), 0.20f, 0.16f),
                AccentMat    = GetOrCreateMiniatureMat("Act2D_Act1_Accent",    miniature, Hex("#D97160"), 0.26f, 0.14f),
                DarkMat      = GetOrCreateMiniatureMat("Act2D_Act1_Dark",      miniature, Hex("#C7836B"), 0.34f, 0.24f),
                BackPanelMat = GetOrCreateMiniatureMat("Act2D_Act1_BackPanel", miniature, Hex("#E3B48D"), 0.18f, 0.30f),
                GlowMat      = GetOrCreateUnlitMat("Act2D_Act1_Glow",          unlit,     Hex("#FFE596")),
            };

            // Act 2 · Verdigris Celadon-Jade & Warm Brass
            themes[1] = new ActThemeVisual
            {
                WallMat      = GetOrCreateMiniatureMat("Act2D_Act2_Wall",      miniature, Hex("#7BB0A5"), 0.28f, 0.24f),
                TrimMat      = GetOrCreateMiniatureMat("Act2D_Act2_Trim",      miniature, Hex("#E8F2EC"), 0.20f, 0.16f),
                AccentMat    = GetOrCreateMiniatureMat("Act2D_Act2_Accent",    miniature, Hex("#DFA442"), 0.24f, 0.14f),
                DarkMat      = GetOrCreateMiniatureMat("Act2D_Act2_Dark",      miniature, Hex("#46736E"), 0.34f, 0.24f),
                BackPanelMat = GetOrCreateMiniatureMat("Act2D_Act2_BackPanel", miniature, Hex("#6B9E96"), 0.18f, 0.32f),
                GlowMat      = GetOrCreateUnlitMat("Act2D_Act2_Glow",          unlit,     Hex("#66F2EE")),
            };

            // Act 3 · Twilight Lavender-Mauve & Dusk Rose
            themes[2] = new ActThemeVisual
            {
                WallMat      = GetOrCreateMiniatureMat("Act2D_Act3_Wall",      miniature, Hex("#B296C2"), 0.28f, 0.24f),
                TrimMat      = GetOrCreateMiniatureMat("Act2D_Act3_Trim",      miniature, Hex("#F7ECF5"), 0.20f, 0.16f),
                AccentMat    = GetOrCreateMiniatureMat("Act2D_Act3_Accent",    miniature, Hex("#C45B78"), 0.24f, 0.14f),
                DarkMat      = GetOrCreateMiniatureMat("Act2D_Act3_Dark",      miniature, Hex("#6D5285"), 0.34f, 0.24f),
                BackPanelMat = GetOrCreateMiniatureMat("Act2D_Act3_BackPanel", miniature, Hex("#9A7EAD"), 0.18f, 0.32f),
                GlowMat      = GetOrCreateUnlitMat("Act2D_Act3_Glow",          unlit,     Hex("#FFAECC")),
            };

            // Act 4 · Celestial Pearl-Ivory, Royal Indigo & Radiant Gold
            themes[3] = new ActThemeVisual
            {
                WallMat      = GetOrCreateMiniatureMat("Act2D_Act4_Wall",      miniature, Hex("#EAEFF8"), 0.24f, 0.20f),
                TrimMat      = GetOrCreateMiniatureMat("Act2D_Act4_Trim",      miniature, Hex("#F7CA4D"), 0.20f, 0.14f),
                AccentMat    = GetOrCreateMiniatureMat("Act2D_Act4_Accent",    miniature, Hex("#3E508C"), 0.26f, 0.16f),
                DarkMat      = GetOrCreateMiniatureMat("Act2D_Act4_Dark",      miniature, Hex("#4C5F99"), 0.32f, 0.22f),
                BackPanelMat = GetOrCreateMiniatureMat("Act2D_Act4_BackPanel", miniature, Hex("#CBD6EE"), 0.16f, 0.28f),
                GlowMat      = GetOrCreateUnlitMat("Act2D_Act4_Glow",          unlit,     Hex("#FFF099")),
            };

            return themes;
        }

        private static Material GetOrCreateMiniatureMat(string matName, Shader shader, Color color, float shade, float pattern)
        {
            string path = $"{MatDir}/{matName}.mat";
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(shader) { name = matName };
                AssetDatabase.CreateAsset(mat, path);
            }
            else if (mat.shader != shader)
            {
                mat.shader = shader;
            }

            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", color);
            if (mat.HasProperty("_ShadeStrength")) mat.SetFloat("_ShadeStrength", shade);
            if (mat.HasProperty("_PatternStrength")) mat.SetFloat("_PatternStrength", pattern);
            if (mat.HasProperty("_TileScale")) mat.SetFloat("_TileScale", 0.55f);
            if (mat.HasProperty("_TopRimStrength")) mat.SetFloat("_TopRimStrength", 0.20f);
            if (mat.HasProperty("_ShadowStrength")) mat.SetFloat("_ShadowStrength", 0.22f);
            if (mat.HasProperty("_AOStrength")) mat.SetFloat("_AOStrength", 0.28f);
            mat.enableInstancing = true;
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Material GetOrCreateUnlitMat(string matName, Shader shader, Color color)
        {
            string path = $"{MatDir}/{matName}.mat";
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(shader) { name = matName };
                AssetDatabase.CreateAsset(mat, path);
            }
            else if (mat.shader != shader)
            {
                mat.shader = shader;
            }

            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", color);
            mat.enableInstancing = true;
            EditorUtility.SetDirty(mat);
            return mat;
        }

        // =====================================================================
        // 3. Remap Generic/Act1 Peach Platforms Inside Act 2/3/4 of 2DWorld
        // =====================================================================

        private static int RemapGeneric2DPlatformsByAct(GameObject world2D, ActThemeVisual[] themes)
        {
            int count = 0;
            var renderers = world2D.GetComponentsInChildren<MeshRenderer>(true);

            for (int i = 0; i < renderers.Length; i++)
            {
                MeshRenderer mr = renderers[i];
                if (mr == null) continue;
                if (ShouldSkipRemap(mr.transform)) continue;

                float x = mr.bounds.center.x;
                if (x < 228f) continue; // Keep Act 1 untouched!

                int actIdx = x < 540f ? 1 : (x < 660.5f ? 2 : 3);
                Material[] mats = mr.sharedMaterials;
                if (mats == null || mats.Length == 0) continue;

                bool changed = false;
                for (int m = 0; m < mats.Length; m++)
                {
                    Material src = mats[m];
                    if (src == null) continue;
                    string mn = src.name;

                    // Already belongs to an Act 2/3/4 dedicated palette or our Act2D set -> skip
                    if (mn.StartsWith("Workshop_P_", StringComparison.OrdinalIgnoreCase) ||
                        mn.StartsWith("A3_P_", StringComparison.OrdinalIgnoreCase) ||
                        mn.StartsWith("A4_P_", StringComparison.OrdinalIgnoreCase) ||
                        mn.StartsWith("Act2D_Act", StringComparison.OrdinalIgnoreCase) ||
                        mn.StartsWith("RD_2D_Act", StringComparison.OrdinalIgnoreCase))
                    {
                        continue;
                    }

                    // Only remap shared Act1 / generic warm-peach architectural materials that leaked into Act 2/3/4
                    bool isGenericArch =
                        mn.StartsWith("P_", StringComparison.OrdinalIgnoreCase) ||
                        mn.StartsWith("RoofWall_P_", StringComparison.OrdinalIgnoreCase) ||
                        mn.Equals("Apricot", StringComparison.OrdinalIgnoreCase) ||
                        mn.Equals("RoseShade", StringComparison.OrdinalIgnoreCase) ||
                        mn.IndexOf("Whitebox", StringComparison.OrdinalIgnoreCase) >= 0 ||
                        mn.IndexOf("Default-Material", StringComparison.OrdinalIgnoreCase) >= 0 ||
                        mn.Equals("Lit", StringComparison.OrdinalIgnoreCase);

                    if (!isGenericArch) continue;

                    ActThemeVisual theme = themes[actIdx];
                    if (mn.IndexOf("Coral", StringComparison.OrdinalIgnoreCase) >= 0 ||
                        mn.IndexOf("Rose", StringComparison.OrdinalIgnoreCase) >= 0 ||
                        mn.IndexOf("Gold", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        mats[m] = theme.AccentMat;
                    }
                    else if (mn.IndexOf("Cream", StringComparison.OrdinalIgnoreCase) >= 0 ||
                             mn.IndexOf("Edge", StringComparison.OrdinalIgnoreCase) >= 0 ||
                             mn.IndexOf("Ivory", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        mats[m] = theme.TrimMat;
                    }
                    else if (mn.IndexOf("Dark", StringComparison.OrdinalIgnoreCase) >= 0 ||
                             mn.IndexOf("Foundation", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        mats[m] = theme.DarkMat;
                    }
                    else
                    {
                        mats[m] = theme.WallMat;
                    }
                    changed = true;
                }

                if (changed)
                {
                    mr.sharedMaterials = mats;
                    EditorUtility.SetDirty(mr);
                    count++;
                }
            }

            return count;
        }

        private static bool ShouldSkipRemap(Transform tr)
        {
            Transform cur = tr;
            while (cur != null)
            {
                string n = cur.name;
                if (n == DividersRootName ||
                    n.IndexOf("Player", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    n.IndexOf("NPC_Spirit", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    n.IndexOf("Sentinel", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    n.IndexOf("Guard", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    n.IndexOf("Boss", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    n.IndexOf("Fragment", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    n.IndexOf("Mechanism", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    n.IndexOf("SavePoint", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    n.IndexOf("Trigger", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    n.IndexOf("Switch", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    n.IndexOf("Laser", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    n.IndexOf("Plate", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    n.IndexOf("Chain", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    n.IndexOf("Weight", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return true;
                }
                if (cur.name == "2DWorld") break;
                cur = cur.parent;
            }
            return false;
        }

        // =====================================================================
        // 4. Build Monumental 2D Act Gateways, Sub-Room Dividers & Chamber Backdrops
        // =====================================================================

        private sealed class JumpChasmZone
        {
            public float MinX;
            public float MaxX;
            public float AvgFloorY;
            public readonly List<Bounds> FloatingPlatforms = new List<Bounds>();
        }

        private static int Build2DActGatesAndDividers(
            GameObject world2D, ActThemeVisual[] themes, Scene scene,
            out int openedWallCount, out int jumpZoneCount)
        {
            // Cleanly rebuild Act2D_Dividers so re-runs are 100% idempotent
            Transform existing = world2D.transform.Find(DividersRootName);
            if (existing != null)
            {
                UnityEngine.Object.DestroyImmediate(existing.gameObject);
            }

            var root = new GameObject(DividersRootName);
            root.transform.SetParent(world2D.transform, false);
            root.transform.localPosition = Vector3.zero;

            var groundColliders = Collect2DGroundColliders(world2D);
            int meshCount = 0;

            // --- 0) Detect real 2D Jump/Chasm zones & open up mismatched closed indoor walls behind them! ---
            var jumpZones = Detect2DJumpChasmZones(world2D, groundColliders);
            jumpZoneCount = jumpZones.Count;
            openedWallCount = HideClosedRoomWallsBehindJumps(scene, world2D, jumpZones);

            // Build coherent Open-Air Sky-Viaduct & Chasm Pier backgrounds for every jump zone
            var viaductsParent = CreateGroup(root.transform, "JumpZone_Viaducts");
            for (int i = 0; i < jumpZones.Count; i++)
            {
                JumpChasmZone z = jumpZones[i];
                float midX = (z.MinX + z.MaxX) * 0.5f;
                int actIdx = midX < 228f ? 0 : (midX < 540f ? 1 : (midX < 660.5f ? 2 : 3));
                BuildJumpZoneViaduct(viaductsParent, $"JumpViaduct_{i + 1}_Act{actIdx + 1}", z, themes[actIdx], ref meshCount);
            }

            // --- A) 3 Monumental Cross-Section Act-Transition Gateways ---
            var gatesParent = CreateGroup(root.transform, "Act_Gateways");

            BuildActGateway(gatesParent, "ActGate_1to2_Workshop", 228.5f, 5.6f,
                themes[0], themes[1], emblemType: 2,
                plaqueTitle: "第二幕 · 精密工坊", plaqueSub: "VERDIGRIS WORKSHOP",
                groundColliders, ref meshCount);

            BuildActGateway(gatesParent, "ActGate_2to3_Archives", 539.5f, 15.0f,
                themes[1], themes[2], emblemType: 3,
                plaqueTitle: "第三幕 · 天钟秘档", plaqueSub: "TWILIGHT ARCHIVES",
                groundColliders, ref meshCount);

            BuildActGateway(gatesParent, "ActGate_3to4_Finale", 660.5f, 18.5f,
                themes[2], themes[3], emblemType: 4,
                plaqueTitle: "第四幕 · 云端星坛", plaqueSub: "CELESTIAL SANCTUARY",
                groundColliders, ref meshCount);

            // --- B) 13 Slim Sub-Room Boundary Pillars Inside Each Act ---
            var subDivParent = CreateGroup(root.transform, "Room_Cutaway_Dividers");
            for (int i = 0; i < SubRoomDividers.Length; i++)
            {
                var d = SubRoomDividers[i];
                ActThemeVisual theme = themes[Mathf.Clamp(d.act - 1, 0, 3)];
                BuildSubRoomDivider(subDivParent, d.label, d.x, d.y, theme, groundColliders, ref meshCount);
            }

            return meshCount;
        }

        private static List<JumpChasmZone> Detect2DJumpChasmZones(GameObject world2D, List<Collider> groundColliders)
        {
            var rawIntervals = new List<(float minX, float maxX, float y)>();
            var floatingPads = new List<Bounds>();

            // 1. Collect all horizontal ground spans along 2DWorld walkway
            var spans = new List<(float minX, float maxX, float topY, Bounds b)>();
            for (int i = 0; i < groundColliders.Count; i++)
            {
                Bounds b = groundColliders[i].bounds;
                if (b.size.x < 0.35f || b.size.x > 180f) continue;
                if (Mathf.Abs(b.center.z - World2DZ) > 6.0f) continue;
                spans.Add((b.min.x, b.max.x, b.max.y, b));
            }
            spans.Sort((a, b) => a.minX.CompareTo(b.minX));

            // Identify true floor gaps (>= 1.6m horizontal chasm between ground colliders)
            float coveredMaxX = float.NegativeInfinity;
            float lastY = 0f;
            for (int i = 0; i < spans.Count; i++)
            {
                var s = spans[i];
                if (coveredMaxX > float.NegativeInfinity && s.minX - coveredMaxX >= 1.6f && s.minX - coveredMaxX <= 65f)
                {
                    float gapMin = coveredMaxX;
                    float gapMax = s.minX;
                    rawIntervals.Add((gapMin - 2.0f, gapMax + 2.0f, (lastY + s.topY) * 0.5f));
                }

                // Short isolated platforms (< 8.5m wide) are typically jump platforms over chasms
                if (s.maxX - s.minX <= 8.5f && s.maxX - s.minX >= 1.0f)
                {
                    floatingPads.Add(s.b);
                }

                if (s.maxX > coveredMaxX)
                {
                    coveredMaxX = s.maxX;
                    lastY = s.topY;
                }
            }

            // 2. Also explicitly include named jump-route containers (Main_Jumps_*, 06_Split_Skybridge, 01_Jump_Path, Cloud_Climb*)
            foreach (Transform tr in world2D.GetComponentsInChildren<Transform>(false))
            {
                string n = tr.name;
                if (n.IndexOf("Main_Jumps", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    n.IndexOf("Split_Skybridge", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    n.IndexOf("Jump_Path", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    n.IndexOf("Cloud_Climb", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    var rends = tr.GetComponentsInChildren<MeshRenderer>(false);
                    if (rends.Length == 0) continue;
                    Bounds combined = rends[0].bounds;
                    for (int r = 1; r < rends.Length; r++) combined.Encapsulate(rends[r].bounds);
                    if (combined.size.x >= 2.0f && combined.size.x <= 120f)
                    {
                        rawIntervals.Add((combined.min.x - 1.5f, combined.max.x + 1.5f, combined.min.y));
                    }
                }
            }

            // 3. Merge nearby jump intervals (within 10m of each other) into clean JumpChasmZones
            rawIntervals.Sort((a, b) => a.minX.CompareTo(b.minX));
            var zones = new List<JumpChasmZone>();
            for (int i = 0; i < rawIntervals.Count; i++)
            {
                var iv = rawIntervals[i];
                if (zones.Count == 0 || iv.minX > zones[zones.Count - 1].MaxX + 10.0f)
                {
                    zones.Add(new JumpChasmZone { MinX = iv.minX, MaxX = iv.maxX, AvgFloorY = iv.y });
                }
                else
                {
                    var cur = zones[zones.Count - 1];
                    cur.MaxX = Mathf.Max(cur.MaxX, iv.maxX);
                    cur.AvgFloorY = (cur.AvgFloorY + iv.y) * 0.5f;
                }
            }

            // Attach floating jump platforms that sit inside each JumpChasmZone
            for (int z = 0; z < zones.Count; z++)
            {
                var zone = zones[z];
                for (int p = 0; p < floatingPads.Count; p++)
                {
                    Bounds pb = floatingPads[p];
                    if (pb.center.x >= zone.MinX - 1.0f && pb.center.x <= zone.MaxX + 1.0f)
                    {
                        zone.FloatingPlatforms.Add(pb);
                    }
                }
            }

            return zones;
        }

        private static bool IsClosed2DBackgroundWallName(string n)
        {
            return n.IndexOf("Restored_Walls", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   n.IndexOf("Restored_Architecture", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   n.IndexOf("Complete_Roof", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   n.IndexOf("Restored_Workshop", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   n.IndexOf("Tiled_Roofs", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   n.IndexOf("Restored_Gallery", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   n.IndexOf("Complete_Roofline", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   n.IndexOf("IntactWall2D", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static int HideClosedRoomWallsBehindJumps(Scene scene, GameObject world2D, List<JumpChasmZone> zones)
        {
            int hidden = 0;
            var rootsToScan = new List<GameObject> { world2D };
            GameObject rpRoot = FindRootByName(scene, "RoomPartitions_Auto");
            if (rpRoot != null) rootsToScan.Add(rpRoot);

            for (int r = 0; r < rootsToScan.Count; r++)
            {
                var renderers = rootsToScan[r].GetComponentsInChildren<MeshRenderer>(true);
                for (int i = 0; i < renderers.Length; i++)
                {
                    MeshRenderer mr = renderers[i];
                    if (mr == null || !mr.gameObject.activeSelf) continue;

                    string n = mr.name;
                    if (!IsClosed2DBackgroundWallName(n)) continue;

                    // Strictly visual-only background meshes behind the walkway (NEVER touch anything with colliders!)
                    if (mr.GetComponentsInChildren<Collider>(true).Length > 0) continue;
                    Bounds b = mr.bounds;
                    if (b.center.z < World2DZ + 1.8f) continue;

                    // Rule 1: Clean up accidental duplicate Act 4 galleries overlapping Act 3 (x < 658)
                    if (n.StartsWith("A4_2D_", StringComparison.OrdinalIgnoreCase) && b.center.x < 658f)
                    {
                        mr.gameObject.SetActive(false);
                        EditorUtility.SetDirty(mr.gameObject);
                        hidden++;
                        continue;
                    }

                    // Rule 2: Hide closed solid room walls/roofs that sit directly behind a jump chasm zone
                    float width = Mathf.Max(0.5f, b.size.x);
                    for (int z = 0; z < zones.Count; z++)
                    {
                        float ovMin = Mathf.Max(b.min.x, zones[z].MinX);
                        float ovMax = Mathf.Min(b.max.x, zones[z].MaxX);
                        float overlap = ovMax - ovMin;
                        if (overlap >= 3.2f || (overlap > 0.5f && overlap / width >= 0.28f))
                        {
                            mr.gameObject.SetActive(false);
                            EditorUtility.SetDirty(mr.gameObject);
                            hidden++;
                            break;
                        }
                    }
                }
            }

            return hidden;
        }

        private static int RestoreDisabledBackgroundWalls(Scene scene)
        {
            int restored = 0;
            var rootsToScan = new List<GameObject>();
            GameObject w2 = FindRootByName(scene, "2DWorld");
            GameObject rp = FindRootByName(scene, "RoomPartitions_Auto");
            if (w2 != null) rootsToScan.Add(w2);
            if (rp != null) rootsToScan.Add(rp);

            for (int r = 0; r < rootsToScan.Count; r++)
            {
                var renderers = rootsToScan[r].GetComponentsInChildren<MeshRenderer>(true);
                for (int i = 0; i < renderers.Length; i++)
                {
                    MeshRenderer mr = renderers[i];
                    if (mr == null || mr.gameObject.activeSelf) continue;
                    if (!IsClosed2DBackgroundWallName(mr.name)) continue;
                    if (mr.GetComponentsInChildren<Collider>(true).Length > 0) continue;
                    mr.gameObject.SetActive(true);
                    EditorUtility.SetDirty(mr.gameObject);
                    restored++;
                }
            }
            return restored;
        }

        private static void BuildJumpZoneViaduct(
            Transform parent, string name, JumpChasmZone zone, ActThemeVisual theme, ref int meshCount)
        {
            float spanX = zone.MaxX - zone.MinX;
            if (spanX < 3.0f) return;

            float midX = (zone.MinX + zone.MaxX) * 0.5f;
            float baseY = zone.AvgFloorY;
            Transform g = CreateGroup(parent, name);
            g.position = new Vector3(midX, baseY, World2DZ);

            // 1. Deep stone viaduct support piers directly beneath floating jump platforms (localZ = +1.35 behind platform)
            //    Gives floating jump platforms believable architectural grounding over the abyss!
            for (int p = 0; p < zone.FloatingPlatforms.Count; p++)
            {
                Bounds pb = zone.FloatingPlatforms[p];
                float lx = pb.center.x - midX;
                float topY = pb.min.y - baseY;
                float pierW = Mathf.Clamp(pb.size.x * 0.42f, 0.75f, 1.85f);

                // Stepped corbel capital directly below platform
                SpawnPart(g, $"PadCap_{p}", PrimitiveType.Cube, theme.TrimMat,
                    new Vector3(lx, topY - 0.22f, 1.35f), Vector3.zero, new Vector3(pierW * 1.45f, 0.42f, 0.72f), ref meshCount);
                SpawnPart(g, $"PadBand_{p}", PrimitiveType.Cube, theme.AccentMat,
                    new Vector3(lx, topY - 0.55f, 1.38f), Vector3.zero, new Vector3(pierW * 1.18f, 0.24f, 0.68f), ref meshCount);
                // Deep tapered pier descending 15m into the chasm/clouds
                SpawnPart(g, $"PadPier_{p}", PrimitiveType.Cube, theme.DarkMat,
                    new Vector3(lx, topY - 8.10f, 1.45f), Vector3.zero, new Vector3(pierW, 14.9f, 0.60f), ref meshCount);
            }

            // 2. Distant Open-Air Sky-Viaduct Silhouette (localZ = +9.2, strictly BELOW walkway height -> 100% open sky above!)
            float halfW = spanX * 0.5f;
            // Lower viaduct spandrel beam sitting cleanly below the jump path (so gaps stay visually deep & airy)
            SpawnPart(g, "Distant_Viaduct_Beam", PrimitiveType.Cube, theme.BackPanelMat,
                new Vector3(0f, -3.2f, 9.2f), Vector3.zero, new Vector3(spanX + 4.0f, 1.15f, 0.65f), ref meshCount);
            SpawnPart(g, "Distant_Viaduct_Trim", PrimitiveType.Cube, theme.TrimMat,
                new Vector3(0f, -2.55f, 9.05f), Vector3.zero, new Vector3(spanX + 4.2f, 0.26f, 0.75f), ref meshCount);

            int pierCount = Mathf.Clamp(Mathf.RoundToInt(spanX / 9.0f) + 1, 2, 10);
            float step = spanX / Mathf.Max(1, pierCount - 1);
            for (int k = 0; k < pierCount; k++)
            {
                float px = -halfW + k * step;
                // Tall distant aqueduct pillar descending into clouds
                SpawnPart(g, $"Distant_Pier_{k}", PrimitiveType.Cube, theme.DarkMat,
                    new Vector3(px, -9.8f, 9.35f), Vector3.zero, new Vector3(1.10f, 13.5f, 0.72f), ref meshCount);
                // Short open-air balustrade finial rising slightly above the distant viaduct (never blocking sky!)
                SpawnPart(g, $"Distant_Post_{k}", PrimitiveType.Cube, theme.TrimMat,
                    new Vector3(px, -1.75f, 9.15f), Vector3.zero, new Vector3(0.55f, 1.45f, 0.55f), ref meshCount);
                SpawnPart(g, $"Distant_Lamp_{k}", PrimitiveType.Sphere, theme.GlowMat,
                    new Vector3(px, -0.88f, 9.08f), Vector3.zero, new Vector3(0.32f, 0.32f, 0.28f), ref meshCount);
            }

            // 3. Open Terrace Boundary Columns at left & right ends (localZ = +6.5)
            //    Cleanly frames the transition from indoor palace wall -> open-air skybridge jump!
            foreach (float side in new[] { -1f, 1f })
            {
                float ex = side * (halfW + 0.8f);
                string tag = side < 0 ? "Left" : "Right";
                SpawnPart(g, $"TerraceCol_{tag}", PrimitiveType.Cube, theme.WallMat,
                    new Vector3(ex, 2.2f, 6.6f), Vector3.zero, new Vector3(1.15f, 12.5f, 1.15f), ref meshCount);
                SpawnPart(g, $"TerraceCap_{tag}", PrimitiveType.Cube, theme.TrimMat,
                    new Vector3(ex, 8.6f, 6.55f), Vector3.zero, new Vector3(1.65f, 0.45f, 1.45f), ref meshCount);
                SpawnPart(g, $"TerraceFinial_{tag}", PrimitiveType.Sphere, theme.GlowMat,
                    new Vector3(ex, 9.25f, 6.50f), Vector3.zero, new Vector3(0.52f, 0.52f, 0.45f), ref meshCount);
            }
        }

        private static void BuildActGateway(
            Transform parent, string name, float x, float fallbackY,
            ActThemeVisual prevTheme, ActThemeVisual nextTheme, int emblemType,
            string plaqueTitle, string plaqueSub,
            List<Collider> groundColliders, ref int meshCount)
        {
            float floorY = Sample2DFloorY(groundColliders, x, fallbackY);
            Transform gate = CreateGroup(parent, name);
            gate.position = new Vector3(x, floorY, World2DZ);

            // 1. Dual-sided Overhead Cutaway Bulkhead (Y = 5.9..18.5m, spans cleanly ABOVE player headroom!)
            // Left half = outgoing Act color, Right half = incoming Act color -> unmistakable chapter wall!
            SpawnPart(gate, "Bulkhead_Left", PrimitiveType.Cube, prevTheme.WallMat,
                new Vector3(-0.78f, 12.1f, 0.45f), Vector3.zero, new Vector3(1.56f, 12.4f, 2.35f), ref meshCount);
            SpawnPart(gate, "Bulkhead_Right", PrimitiveType.Cube, nextTheme.WallMat,
                new Vector3( 0.78f, 12.1f, 0.45f), Vector3.zero, new Vector3(1.56f, 12.4f, 2.35f), ref meshCount);

            // Center metallic seam & cornice moldings
            SpawnPart(gate, "Bulkhead_Seam", PrimitiveType.Cube, nextTheme.AccentMat,
                new Vector3(0f, 12.1f, 0.40f), Vector3.zero, new Vector3(0.24f, 12.6f, 2.52f), ref meshCount);
            SpawnPart(gate, "Lintel_Cornice_Low", PrimitiveType.Cube, nextTheme.TrimMat,
                new Vector3(0f, 5.85f, 0.40f), Vector3.zero, new Vector3(3.65f, 0.45f, 2.60f), ref meshCount);
            SpawnPart(gate, "Lintel_Cornice_Mid", PrimitiveType.Cube, nextTheme.AccentMat,
                new Vector3(0f, 6.22f, 0.36f), Vector3.zero, new Vector3(3.40f, 0.24f, 2.66f), ref meshCount);

            // 2. Sub-floor Cutaway Foundation Plinth (below floorY - 0.35m, never blocks walkway)
            SpawnPart(gate, "Foundation_Left", PrimitiveType.Cube, prevTheme.DarkMat,
                new Vector3(-0.78f, -3.55f, 0.45f), Vector3.zero, new Vector3(1.56f, 6.4f, 2.25f), ref meshCount);
            SpawnPart(gate, "Foundation_Right", PrimitiveType.Cube, nextTheme.DarkMat,
                new Vector3( 0.78f, -3.55f, 0.45f), Vector3.zero, new Vector3(1.56f, 6.4f, 2.25f), ref meshCount);

            // 3. Back-Plane Portal Framing Pilasters (strictly at Z = +1.45 BEHIND player so player is 100% visible!)
            SpawnPart(gate, "Portal_Pier_Left", PrimitiveType.Cube, prevTheme.DarkMat,
                new Vector3(-1.35f, 2.95f, 1.48f), Vector3.zero, new Vector3(0.75f, 6.1f, 0.85f), ref meshCount);
            SpawnPart(gate, "Portal_Pier_Right", PrimitiveType.Cube, nextTheme.DarkMat,
                new Vector3( 1.35f, 2.95f, 1.48f), Vector3.zero, new Vector3(0.75f, 6.1f, 0.85f), ref meshCount);

            // Inner glowing transition threshold columns (Z = +1.62 behind player)
            SpawnPart(gate, "Portal_GlowStrip_L", PrimitiveType.Cube, nextTheme.GlowMat,
                new Vector3(-0.92f, 2.95f, 1.58f), Vector3.zero, new Vector3(0.11f, 5.6f, 0.16f), ref meshCount);
            SpawnPart(gate, "Portal_GlowStrip_R", PrimitiveType.Cube, nextTheme.GlowMat,
                new Vector3( 0.92f, 2.95f, 1.58f), Vector3.zero, new Vector3(0.11f, 5.6f, 0.16f), ref meshCount);

            // Decorative stepped arch capitals
            SpawnPart(gate, "Portal_ArchBack", PrimitiveType.Cube, nextTheme.WallMat,
                new Vector3(0f, 5.45f, 1.48f), Vector3.zero, new Vector3(3.45f, 0.85f, 0.88f), ref meshCount);
            SpawnPart(gate, "Portal_Keystone", PrimitiveType.Cube, nextTheme.TrimMat,
                new Vector3(0f, 5.45f, 1.28f), new Vector3(0f, 0f, 45f), new Vector3(0.62f, 0.62f, 0.45f), ref meshCount);

            // 4. Twin Vertical Hanging Chapter Banners (behind player on Z = +1.25)
            SpawnPart(gate, "Banner_Left", PrimitiveType.Cube, prevTheme.AccentMat,
                new Vector3(-2.15f, 4.10f, 1.35f), Vector3.zero, new Vector3(0.52f, 3.2f, 0.10f), ref meshCount);
            SpawnPart(gate, "Banner_Left_Tip", PrimitiveType.Cube, prevTheme.TrimMat,
                new Vector3(-2.15f, 2.40f, 1.35f), new Vector3(0f, 0f, 45f), new Vector3(0.36f, 0.36f, 0.11f), ref meshCount);

            SpawnPart(gate, "Banner_Right", PrimitiveType.Cube, nextTheme.AccentMat,
                new Vector3( 2.15f, 4.10f, 1.35f), Vector3.zero, new Vector3(0.52f, 3.2f, 0.10f), ref meshCount);
            SpawnPart(gate, "Banner_Right_Tip", PrimitiveType.Cube, nextTheme.TrimMat,
                new Vector3( 2.15f, 2.40f, 1.35f), new Vector3(0f, 0f, 45f), new Vector3(0.36f, 0.36f, 0.11f), ref meshCount);

            // 5. Iconic Act Emblem mounted prominently on the overhead cutaway bulkhead facing Camera2D (-Z)
            Transform emblem = CreateGroup(gate, "Act_Emblem");
            emblem.localPosition = new Vector3(0f, 8.35f, -0.82f);

            if (emblemType == 2)
            {
                // Act 2 Workshop: Clockwork Brass Gear Crest + Glowing Teal Core
                SpawnPart(emblem, "Gear_Disc", PrimitiveType.Cylinder, nextTheme.DarkMat,
                    Vector3.zero, new Vector3(90f, 0f, 0f), new Vector3(1.85f, 0.14f, 1.85f), ref meshCount);
                SpawnPart(emblem, "Gear_Rim", PrimitiveType.Cylinder, nextTheme.AccentMat,
                    new Vector3(0f, 0f, -0.05f), new Vector3(90f, 0f, 0f), new Vector3(1.48f, 0.14f, 1.48f), ref meshCount);
                for (int t = 0; t < 8; t++)
                {
                    float ang = t * 45f;
                    float rad = ang * Mathf.Deg2Rad;
                    SpawnPart(emblem, $"Gear_Tooth_{t}", PrimitiveType.Cube, nextTheme.AccentMat,
                        new Vector3(Mathf.Cos(rad) * 1.02f, Mathf.Sin(rad) * 1.02f, -0.04f),
                        new Vector3(0f, 0f, ang), new Vector3(0.36f, 0.24f, 0.22f), ref meshCount);
                }
                SpawnPart(emblem, "Gear_CoreGlow", PrimitiveType.Sphere, nextTheme.GlowMat,
                    new Vector3(0f, 0f, -0.14f), Vector3.zero, new Vector3(0.52f, 0.52f, 0.25f), ref meshCount);
            }
            else if (emblemType == 3)
            {
                // Act 3 Archives: Layered Twilight Bell-Diamond Rose Crest
                SpawnPart(emblem, "Diamond_Outer", PrimitiveType.Cube, nextTheme.DarkMat,
                    Vector3.zero, new Vector3(0f, 0f, 45f), new Vector3(1.70f, 1.70f, 0.20f), ref meshCount);
                SpawnPart(emblem, "Diamond_Mid", PrimitiveType.Cube, nextTheme.AccentMat,
                    new Vector3(0f, 0f, -0.08f), new Vector3(0f, 0f, 0f), new Vector3(1.38f, 1.38f, 0.18f), ref meshCount);
                SpawnPart(emblem, "Diamond_Trim", PrimitiveType.Cube, nextTheme.TrimMat,
                    new Vector3(0f, 0f, -0.14f), new Vector3(0f, 0f, 45f), new Vector3(1.02f, 1.02f, 0.16f), ref meshCount);
                SpawnPart(emblem, "Archive_CoreGlow", PrimitiveType.Sphere, nextTheme.GlowMat,
                    new Vector3(0f, 0f, -0.20f), Vector3.zero, new Vector3(0.54f, 0.72f, 0.24f), ref meshCount);
            }
            else
            {
                // Act 4 Finale: Radiant Celestial 8-Point Star Crown Crest
                SpawnPart(emblem, "Star_Halo", PrimitiveType.Cylinder, nextTheme.AccentMat,
                    Vector3.zero, new Vector3(90f, 0f, 0f), new Vector3(2.15f, 0.14f, 2.15f), ref meshCount);
                SpawnPart(emblem, "Star_Ray_V", PrimitiveType.Cube, nextTheme.TrimMat,
                    new Vector3(0f, 0f, -0.08f), Vector3.zero, new Vector3(0.32f, 2.65f, 0.18f), ref meshCount);
                SpawnPart(emblem, "Star_Ray_H", PrimitiveType.Cube, nextTheme.TrimMat,
                    new Vector3(0f, 0f, -0.08f), Vector3.zero, new Vector3(2.65f, 0.32f, 0.18f), ref meshCount);
                SpawnPart(emblem, "Star_Ray_D1", PrimitiveType.Cube, nextTheme.TrimMat,
                    new Vector3(0f, 0f, -0.08f), new Vector3(0f, 0f, 45f), new Vector3(0.24f, 2.10f, 0.16f), ref meshCount);
                SpawnPart(emblem, "Star_Ray_D2", PrimitiveType.Cube, nextTheme.TrimMat,
                    new Vector3(0f, 0f, -0.08f), new Vector3(0f, 0f, -45f), new Vector3(0.24f, 2.10f, 0.16f), ref meshCount);
                SpawnPart(emblem, "Star_CoreGlow", PrimitiveType.Sphere, nextTheme.GlowMat,
                    new Vector3(0f, 0f, -0.18f), Vector3.zero, new Vector3(0.68f, 0.68f, 0.26f), ref meshCount);
            }

            // 6. Clean WorldSpace Chapter Plaque mounted above the arch lintel (faces Camera2D)
            CreateChapterPlaque(gate, plaqueTitle, plaqueSub, nextTheme);
        }

        private static void BuildSubRoomDivider(
            Transform parent, string name, float x, float fallbackY,
            ActThemeVisual theme, List<Collider> groundColliders, ref int meshCount)
        {
            float floorY = Sample2DFloorY(groundColliders, x, fallbackY);
            Transform div = CreateGroup(parent, name);
            div.position = new Vector3(x, floorY, World2DZ);

            // Sleek overhead cutaway stone partition beam (Y = 6.1..13.5m, slim 0.86m width so background stays open!)
            SpawnPart(div, "Cutaway_Header", PrimitiveType.Cube, theme.WallMat,
                new Vector3(0f, 9.80f, 0.55f), Vector3.zero, new Vector3(0.86f, 7.4f, 1.65f), ref meshCount);
            SpawnPart(div, "Cutaway_Cornice", PrimitiveType.Cube, theme.TrimMat,
                new Vector3(0f, 6.08f, 0.50f), Vector3.zero, new Vector3(1.24f, 0.28f, 1.82f), ref meshCount);
            SpawnPart(div, "Cutaway_AccentBand", PrimitiveType.Cube, theme.AccentMat,
                new Vector3(0f, 6.38f, 0.48f), Vector3.zero, new Vector3(1.06f, 0.18f, 1.88f), ref meshCount);

            // Slim back-plane fluted pilaster behind player (Z = +1.52, never blocks player or background buildings!)
            SpawnPart(div, "Back_Pilaster", PrimitiveType.Cube, theme.DarkMat,
                new Vector3(0f, 3.05f, 1.52f), Vector3.zero, new Vector3(0.62f, 6.2f, 0.58f), ref meshCount);
            SpawnPart(div, "Back_Pilaster_Trim", PrimitiveType.Cube, theme.TrimMat,
                new Vector3(0f, 3.05f, 1.28f), Vector3.zero, new Vector3(0.30f, 5.8f, 0.18f), ref meshCount);

            // Hanging Act-colored pennant & small glowing lantern gem behind player
            SpawnPart(div, "Room_Pennant", PrimitiveType.Cube, theme.AccentMat,
                new Vector3(0f, 4.55f, 1.15f), Vector3.zero, new Vector3(0.26f, 1.65f, 0.08f), ref meshCount);
            SpawnPart(div, "Room_Lantern", PrimitiveType.Sphere, theme.GlowMat,
                new Vector3(0f, 5.45f, 1.08f), Vector3.zero, new Vector3(0.24f, 0.24f, 0.20f), ref meshCount);

            // Sub-floor foundation pier
            SpawnPart(div, "Foundation_Pier", PrimitiveType.Cube, theme.DarkMat,
                new Vector3(0f, -3.15f, 0.55f), Vector3.zero, new Vector3(0.86f, 5.6f, 1.55f), ref meshCount);
        }

        private static void CreateChapterPlaque(Transform gate, string title, string subtitle, ActThemeVisual theme)
        {
            var go = new GameObject("Chapter_Plaque");
            go.transform.SetParent(gate, false);
            go.transform.localPosition = new Vector3(0f, 6.72f, -0.96f);

            var tm = go.AddComponent<TextMesh>();
            tm.text = $"{title}\n<size=18>{subtitle}</size>";
            tm.richText = true;
            tm.alignment = TextAlignment.Center;
            tm.anchor = TextAnchor.MiddleCenter;
            tm.characterSize = 0.085f;
            tm.fontSize = 36;
            tm.fontStyle = FontStyle.Bold;
            tm.color = new Color(1f, 0.98f, 0.93f, 0.96f);

            // Persistent OS Chinese font binder so plaque stays crisp after scene reload & in Play Mode
            go.AddComponent<Act2DPlaqueLabel>();
        }

        // =====================================================================
        // 5. Wire Camera2DActTheme onto Camera2D
        // =====================================================================

        private static bool WireCamera2DActTheme(Scene scene)
        {
            Camera2D cam2D = UnityEngine.Object.FindFirstObjectByType<Camera2D>(FindObjectsInactive.Include);
            Camera targetCam = null;

            if (cam2D != null)
            {
                targetCam = cam2D.GetComponent<Camera>();
                if (targetCam == null) targetCam = cam2D.GetComponentInChildren<Camera>(true);
            }

            if (targetCam == null)
            {
                foreach (var cam in UnityEngine.Object.FindObjectsByType<Camera>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                {
                    if (cam.orthographic || cam.name.IndexOf("2D", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        targetCam = cam;
                        break;
                    }
                }
            }

            if (targetCam == null) return false;

            targetCam.clearFlags = CameraClearFlags.SolidColor;
            var themeComp = targetCam.GetComponent<Camera2DActTheme>();
            if (themeComp == null)
            {
                themeComp = targetCam.gameObject.AddComponent<Camera2DActTheme>();
            }
            targetCam.backgroundColor = themeComp.EvaluateSkyColor(targetCam.transform.position.x);
            EditorUtility.SetDirty(targetCam);
            EditorUtility.SetDirty(themeComp);
            return true;
        }

        // =====================================================================
        // Helpers
        // =====================================================================

        private static GameObject SpawnPart(
            Transform parent, string name, PrimitiveType type, Material mat,
            Vector3 localPos, Vector3 localEuler, Vector3 localScale, ref int meshCount)
        {
            GameObject go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localEulerAngles = localEuler;
            go.transform.localScale = localScale;

            // Strictly ZERO colliders on visual dividers so 2D platforming is never affected!
            Collider col = go.GetComponent<Collider>();
            if (col != null) UnityEngine.Object.DestroyImmediate(col);

            MeshRenderer mr = go.GetComponent<MeshRenderer>();
            if (mr != null)
            {
                mr.sharedMaterial = mat;
                mr.shadowCastingMode = ShadowCastingMode.Off;
                mr.receiveShadows = false;
                mr.lightProbeUsage = LightProbeUsage.Off;
                mr.reflectionProbeUsage = ReflectionProbeUsage.Off;
            }

            // Preserve high FPS via Static Batching
            GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic);
            meshCount++;
            return go;
        }

        private static Transform CreateGroup(Transform parent, string name)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            return go.transform;
        }

        private static List<Collider> Collect2DGroundColliders(GameObject world2D)
        {
            var list = new List<Collider>();
            foreach (var col in world2D.GetComponentsInChildren<Collider>(false))
            {
                if (!col.enabled || col.isTrigger) continue;
                if (col.gameObject.layer != GroundLayer) continue;
                if (col is MeshCollider mc && mc.sharedMesh == null) continue;
                list.Add(col);
            }
            return list;
        }

        private static float Sample2DFloorY(List<Collider> groundColliders, float x, float fallbackY)
        {
            float bestY = fallbackY;
            float bestDiff = float.MaxValue;

            for (int i = 0; i < groundColliders.Count; i++)
            {
                Bounds b = groundColliders[i].bounds;
                if (x < b.min.x - 0.8f || x > b.max.x + 0.8f) continue;
                float topY = b.max.y;
                float diff = Mathf.Abs(topY - fallbackY);
                if (diff < 6.0f && diff < bestDiff)
                {
                    bestDiff = diff;
                    bestY = topY;
                }
            }

            return bestY;
        }

        private static GameObject FindRootByName(Scene scene, string name)
        {
            foreach (var root in scene.GetRootGameObjects())
            {
                if (root.name == name) return root;
            }
            return null;
        }

        private static Color Hex(string hex)
        {
            return ColorUtility.TryParseHtmlString(hex, out Color c) ? c : Color.white;
        }
    }
}
