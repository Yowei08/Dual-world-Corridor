using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Timeworn.EditorTools.RoadDressing
{
    internal enum ActTheme
    {
        Act1Welcome = 0,
        Act2Workshop = 1,
        Act3Archives = 2,
        Act4Finale = 3
    }

    internal sealed class RoadMeshKit
    {
        public Mesh BeveledCurb;
        public Mesh SteppedPaver;
        public Mesh CarvedBollard;
        public Mesh BrokenBollard;
        public Mesh BridgeCorbel;
        public Mesh TrimRail;
        public Mesh CenterRunner;
        public Mesh LanternFinial;
        public Mesh RubbleA;
        public Mesh RubbleB;
        public Mesh MossTuft;
    }

    internal sealed class RoadMaterialSet
    {
        public Material CurbStone;
        public Material PaverAccent;
        public Material PillarStone;
        public Material RunnerCenter;
        public Material TrimMetal;
        public Material UndersideArch;
        public Material RubbleStone;
        public Material LanternGlow;
        public Material MossFoliage;
    }

    /// <summary>
    /// Generates and persists a lightweight beveled procedural mesh kit and
    /// 4-act x 2D/3D GPU-instanced material sets using the project's custom shaders.
    /// </summary>
    internal static class RoadDressingAssetFactory
    {
        public const string AssetRoot = "Assets/Art/RoadDressing";
        public const string MeshAssetPath = AssetRoot + "/RoadDressing_Meshes.asset";
        public const string MaterialAssetPath = AssetRoot + "/RoadDressing_Materials.asset";
        public const string FbxAssetPath = AssetRoot + "/FBX/RoadDressing_Kit.fbx";

        private const string RealityShaderName = "Timeworn/Reality Stone";
        private const string MiniatureShaderName = "Timeworn/Act1 Miniature";

        public static bool HasBlenderFbxKit()
        {
            return File.Exists(FbxAssetPath);
        }

        public static RoadMeshKit LoadOrCreateMeshKit(bool forceRebuild, bool preferBlenderFbx, out bool usingBlenderFbx)
        {
            usingBlenderFbx = false;
            if (preferBlenderFbx && TryLoadBlenderFbxKit(out RoadMeshKit fbxKit))
            {
                usingBlenderFbx = true;
                return fbxKit;
            }
            return LoadOrCreateProceduralMeshKit(forceRebuild);
        }

        public static RoadMeshKit LoadOrCreateMeshKit(bool forceRebuild = false)
        {
            return LoadOrCreateMeshKit(forceRebuild, true, out _);
        }

        private static bool TryLoadBlenderFbxKit(out RoadMeshKit kit)
        {
            kit = null;
            if (!File.Exists(FbxAssetPath)) return false;

            // Ensure clean ModelImporter settings for our Unity-baked Blender FBX
            var importer = AssetImporter.GetAtPath(FbxAssetPath) as ModelImporter;
            if (importer == null)
            {
                AssetDatabase.ImportAsset(FbxAssetPath, ImportAssetOptions.ForceSynchronousImport);
                importer = AssetImporter.GetAtPath(FbxAssetPath) as ModelImporter;
            }
            if (importer != null)
            {
                bool dirty = false;
                if (importer.materialImportMode != ModelImporterMaterialImportMode.None) { importer.materialImportMode = ModelImporterMaterialImportMode.None; dirty = true; }
                if (importer.importAnimation) { importer.importAnimation = false; dirty = true; }
                if (importer.importCameras) { importer.importCameras = false; dirty = true; }
                if (importer.importLights) { importer.importLights = false; dirty = true; }
                if (importer.addCollider) { importer.addCollider = false; dirty = true; }
                if (dirty)
                {
                    importer.SaveAndReimport();
                }
            }

            var fbxMeshes = LoadSubAssets<Mesh>(FbxAssetPath);
            Mesh FindMesh(string baseName)
            {
                if (fbxMeshes.TryGetValue(baseName, out Mesh exact)) return exact;
                foreach (var kv in fbxMeshes)
                {
                    if (kv.Key.StartsWith(baseName, StringComparison.OrdinalIgnoreCase)) return kv.Value;
                }
                return null;
            }

            var curb = FindMesh("RD_BeveledCurb");
            var paver = FindMesh("RD_SteppedPaver");
            var bollard = FindMesh("RD_CarvedBollard");
            var broken = FindMesh("RD_BrokenBollard");
            var corbel = FindMesh("RD_BridgeCorbel");
            var rail = FindMesh("RD_TrimRail");
            var runner = FindMesh("RD_CenterRunner");
            var lantern = FindMesh("RD_LanternFinial");
            var rubbleA = FindMesh("RD_RubbleA");
            var rubbleB = FindMesh("RD_RubbleB");
            var moss = FindMesh("RD_MossTuft");

            if (curb == null || paver == null || bollard == null || broken == null ||
                corbel == null || rail == null || runner == null || lantern == null ||
                rubbleA == null || rubbleB == null || moss == null)
            {
                return false;
            }

            kit = new RoadMeshKit
            {
                BeveledCurb = curb,
                SteppedPaver = paver,
                CarvedBollard = bollard,
                BrokenBollard = broken,
                BridgeCorbel = corbel,
                TrimRail = rail,
                CenterRunner = runner,
                LanternFinial = lantern,
                RubbleA = rubbleA,
                RubbleB = rubbleB,
                MossTuft = moss
            };
            return true;
        }

        private static RoadMeshKit LoadOrCreateProceduralMeshKit(bool forceRebuild = false)
        {
            EnsureFolder(AssetRoot);

            if (forceRebuild && File.Exists(MeshAssetPath))
            {
                AssetDatabase.DeleteAsset(MeshAssetPath);
            }

            var existing = LoadSubAssets<Mesh>(MeshAssetPath);
            if (!forceRebuild && existing.Count >= 11 &&
                existing.ContainsKey("RD_BeveledCurb") &&
                existing.ContainsKey("RD_SteppedPaver") &&
                existing.ContainsKey("RD_CarvedBollard") &&
                existing.ContainsKey("RD_BrokenBollard") &&
                existing.ContainsKey("RD_BridgeCorbel") &&
                existing.ContainsKey("RD_TrimRail") &&
                existing.ContainsKey("RD_CenterRunner") &&
                existing.ContainsKey("RD_LanternFinial") &&
                existing.ContainsKey("RD_RubbleA") &&
                existing.ContainsKey("RD_RubbleB") &&
                existing.ContainsKey("RD_MossTuft"))
            {
                return new RoadMeshKit
                {
                    BeveledCurb = existing["RD_BeveledCurb"],
                    SteppedPaver = existing["RD_SteppedPaver"],
                    CarvedBollard = existing["RD_CarvedBollard"],
                    BrokenBollard = existing["RD_BrokenBollard"],
                    BridgeCorbel = existing["RD_BridgeCorbel"],
                    TrimRail = existing["RD_TrimRail"],
                    CenterRunner = existing["RD_CenterRunner"],
                    LanternFinial = existing["RD_LanternFinial"],
                    RubbleA = existing["RD_RubbleA"],
                    RubbleB = existing["RD_RubbleB"],
                    MossTuft = existing["RD_MossTuft"]
                };
            }

            if (File.Exists(MeshAssetPath))
            {
                AssetDatabase.DeleteAsset(MeshAssetPath);
            }

            var kit = new RoadMeshKit
            {
                BeveledCurb = BuildBeveledCurb("RD_BeveledCurb"),
                SteppedPaver = BuildSteppedPaver("RD_SteppedPaver"),
                CarvedBollard = BuildCarvedBollard("RD_CarvedBollard"),
                BrokenBollard = BuildBrokenBollard("RD_BrokenBollard"),
                BridgeCorbel = BuildBridgeCorbel("RD_BridgeCorbel"),
                TrimRail = BuildTrimRail("RD_TrimRail"),
                CenterRunner = BuildCenterRunner("RD_CenterRunner"),
                LanternFinial = BuildLanternFinial("RD_LanternFinial"),
                RubbleA = BuildRubbleRock("RD_RubbleA", 11),
                RubbleB = BuildRubbleRock("RD_RubbleB", 47),
                MossTuft = BuildMossTuft("RD_MossTuft")
            };

            // Main asset name is always overwritten to the filename by AssetDatabase.CreateAsset,
            // so use a lightweight container mesh as main asset and attach all named kit meshes as sub-assets.
            var containerMesh = new Mesh { name = "RoadDressing_Meshes" };
            AssetDatabase.CreateAsset(containerMesh, MeshAssetPath);
            AddSubAsset(kit.BeveledCurb, MeshAssetPath);
            AddSubAsset(kit.SteppedPaver, MeshAssetPath);
            AddSubAsset(kit.CarvedBollard, MeshAssetPath);
            AddSubAsset(kit.BrokenBollard, MeshAssetPath);
            AddSubAsset(kit.BridgeCorbel, MeshAssetPath);
            AddSubAsset(kit.TrimRail, MeshAssetPath);
            AddSubAsset(kit.CenterRunner, MeshAssetPath);
            AddSubAsset(kit.LanternFinial, MeshAssetPath);
            AddSubAsset(kit.RubbleA, MeshAssetPath);
            AddSubAsset(kit.RubbleB, MeshAssetPath);
            AddSubAsset(kit.MossTuft, MeshAssetPath);

            AssetDatabase.SaveAssets();
            AssetDatabase.ImportAsset(MeshAssetPath, ImportAssetOptions.ForceSynchronousImport);
            return kit;
        }

        public static RoadMaterialSet GetMaterialSet(ActTheme act, bool is3D, bool forceRebuild = false)
        {
            EnsureFolder(AssetRoot);

            if (forceRebuild && File.Exists(MaterialAssetPath))
            {
                AssetDatabase.DeleteAsset(MaterialAssetPath);
            }

            var mats = LoadSubAssets<Material>(MaterialAssetPath);
            string prefix = $"RD_{(is3D ? "3D" : "2D")}_Act{(int)act + 1}_";

            if (forceRebuild || !HasCompleteMaterialSet(mats, prefix))
            {
                RebuildAllMaterialSets();
                mats = LoadSubAssets<Material>(MaterialAssetPath);
            }

            return new RoadMaterialSet
            {
                CurbStone = mats[prefix + "Curb"],
                PaverAccent = mats[prefix + "Paver"],
                PillarStone = mats[prefix + "Pillar"],
                RunnerCenter = mats[prefix + "Runner"],
                TrimMetal = mats[prefix + "Metal"],
                UndersideArch = mats[prefix + "Arch"],
                RubbleStone = mats[prefix + "Rubble"],
                LanternGlow = mats[prefix + "Glow"],
                MossFoliage = mats[prefix + "Moss"]
            };
        }

        private static bool HasCompleteMaterialSet(Dictionary<string, Material> mats, string prefix)
        {
            return mats.ContainsKey("RD_StyleV2_Marker") &&
                   mats.ContainsKey(prefix + "Curb") &&
                   mats.ContainsKey(prefix + "Paver") &&
                   mats.ContainsKey(prefix + "Pillar") &&
                   mats.ContainsKey(prefix + "Runner") &&
                   mats.ContainsKey(prefix + "Metal") &&
                   mats.ContainsKey(prefix + "Arch") &&
                   mats.ContainsKey(prefix + "Rubble") &&
                   mats.ContainsKey(prefix + "Glow") &&
                   mats.ContainsKey(prefix + "Moss");
        }

        private static void RebuildAllMaterialSets()
        {
            if (File.Exists(MaterialAssetPath))
            {
                AssetDatabase.DeleteAsset(MaterialAssetPath);
            }

            Shader realityShader = Shader.Find(RealityShaderName) ?? Shader.Find("Universal Render Pipeline/Lit");
            Shader miniatureShader = Shader.Find(MiniatureShaderName) ?? Shader.Find("Universal Render Pipeline/Lit");

            var created = new List<Material>();
            created.Add(new Material(realityShader) { name = "RD_StyleV2_Marker" });
            foreach (ActTheme act in Enum.GetValues(typeof(ActTheme)))
            {
                created.AddRange(BuildActMaterials(act, true, realityShader, miniatureShader));
                created.AddRange(BuildActMaterials(act, false, realityShader, miniatureShader));
            }

            // Main asset name is always overwritten to the filename by AssetDatabase.CreateAsset,
            // so use a dedicated container material and attach all named materials as sub-assets.
            var containerMat = new Material(realityShader) { name = "RoadDressing_Materials" };
            AssetDatabase.CreateAsset(containerMat, MaterialAssetPath);
            for (int i = 0; i < created.Count; i++)
            {
                AssetDatabase.AddObjectToAsset(created[i], MaterialAssetPath);
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.ImportAsset(MaterialAssetPath, ImportAssetOptions.ForceSynchronousImport);
        }

        private static List<Material> BuildActMaterials(ActTheme act, bool is3D, Shader realityShader, Shader miniatureShader)
        {
            string p = $"RD_{(is3D ? "3D" : "2D")}_Act{(int)act + 1}_";
            var list = new List<Material>();

            // Exact RGB palettes extracted from the game's original Act 1-4 Miniature/Workshop/Sanctum/Landmarks palettes:
            // - 3D Reality: Dreamy cerulean-slate blue stone + pale pearl-ice edges + seafoam-teal moss + antique brass + bright lavender-blue shadows
            // - 2D Past:    Luminous warm honey-peach sandstone + cream gold edges + coral-terracotta accents + pastel mint/cyan highlights
            Color curb, paver, pillar, runner, metal, arch, rubble, glow, moss, coolTint, mistTint;

            switch (act)
            {
                case ActTheme.Act1Welcome:
                    if (is3D)
                    {
                        curb     = new Color(0.47f, 0.60f, 0.69f); // Roof_Wall_Palette / R_Stone
                        paver    = new Color(0.55f, 0.68f, 0.76f); // R_TileEdge / Weathered blue stone
                        pillar   = new Color(0.72f, 0.82f, 0.86f); // RoofWall_R_Limestone / R_Edge
                        runner   = new Color(0.74f, 0.45f, 0.44f); // Faded coral-terracotta carpet matching R_Coral
                        metal    = new Color(0.78f, 0.60f, 0.38f); // R_Brass
                        arch     = new Color(0.35f, 0.44f, 0.55f); // RoofWall_R_Buttress
                        rubble   = new Color(0.45f, 0.58f, 0.67f); // R_Stone
                        glow     = new Color(0.95f, 0.82f, 0.52f); // Warm sunlit lantern
                        moss     = new Color(0.37f, 0.59f, 0.56f); // R_Moss (seafoam teal)
                        coolTint = new Color(0.79f, 0.85f, 0.95f); // Exact Landmarks Act1 _CoolColor
                        mistTint = new Color(0.68f, 0.78f, 0.90f);
                    }
                    else
                    {
                        curb     = new Color(0.94f, 0.77f, 0.59f); // RoofWall_P_Wall (warm honey-peach)
                        paver    = new Color(0.92f, 0.73f, 0.55f); // P_Path (apricot sandstone)
                        pillar   = new Color(1.00f, 0.94f, 0.83f); // RoofWall_P_Cream (luminous cream)
                        runner   = new Color(0.85f, 0.46f, 0.40f); // P_Coral (warm sunset coral carpet)
                        metal    = new Color(0.88f, 0.68f, 0.35f); // P_Gold
                        arch     = new Color(0.85f, 0.56f, 0.47f); // RoofWall_P_Pilaster
                        rubble   = new Color(0.74f, 0.50f, 0.49f); // P_Foundation
                        glow     = new Color(0.98f, 0.86f, 0.56f);
                        moss     = new Color(0.39f, 0.66f, 0.58f); // P_Leaf (pastel jade-mint)
                        coolTint = new Color(0.85f, 0.84f, 0.90f);
                        mistTint = new Color(0.84f, 0.86f, 0.90f);
                    }
                    break;

                case ActTheme.Act2Workshop:
                    if (is3D)
                    {
                        curb     = new Color(0.47f, 0.59f, 0.70f); // Workshop_R_Wall
                        paver    = new Color(0.56f, 0.68f, 0.76f); // Workshop_R_Stone
                        pillar   = new Color(0.83f, 0.88f, 0.89f); // Pearl landing edge
                        runner   = new Color(0.77f, 0.58f, 0.36f); // Workshop_R_Brass
                        metal    = new Color(0.86f, 0.67f, 0.42f); // Workshop_R_Gold
                        arch     = new Color(0.34f, 0.48f, 0.59f); // Workshop_R_Slate
                        rubble   = new Color(0.49f, 0.61f, 0.74f); // Workshop_R_RoofPale
                        glow     = new Color(0.45f, 0.84f, 0.86f); // Workshop_R_Cyan
                        moss     = new Color(0.37f, 0.59f, 0.56f); // Workshop_R_Moss
                        coolTint = new Color(0.77f, 0.87f, 0.85f); // Exact Landmarks Act2 _CoolColor
                        mistTint = new Color(0.66f, 0.78f, 0.86f);
                    }
                    else
                    {
                        // Act 2 2D Past: Celadon-Jade & Warm Brass Clockwork Workshop
                        curb     = new Color(0.56f, 0.76f, 0.71f); // Celadon stone wall
                        paver    = new Color(0.79f, 0.86f, 0.82f); // Pale jade-ivory floor
                        pillar   = new Color(0.92f, 0.95f, 0.90f); // Ivory-mint trim
                        runner   = new Color(0.84f, 0.62f, 0.28f); // Warm workshop brass runner
                        metal    = new Color(0.90f, 0.71f, 0.35f); // Polished antique brass
                        arch     = new Color(0.38f, 0.59f, 0.56f); // Deep verdigris pilaster
                        rubble   = new Color(0.67f, 0.80f, 0.75f); // Pale celadon masonry
                        glow     = new Color(0.42f, 0.88f, 0.88f); // Luminous teal lantern
                        moss     = new Color(0.45f, 0.74f, 0.62f); // Verdigris foliage
                        coolTint = new Color(0.75f, 0.87f, 0.85f);
                        mistTint = new Color(0.72f, 0.86f, 0.84f);
                    }
                    break;

                case ActTheme.Act3Archives:
                    if (is3D)
                    {
                        curb     = new Color(0.44f, 0.53f, 0.67f); // A3_R_Wall
                        paver    = new Color(0.55f, 0.62f, 0.74f); // A3_R_Stone
                        pillar   = new Color(0.81f, 0.87f, 0.91f); // A3_R_Edge
                        runner   = new Color(0.63f, 0.68f, 0.76f); // A3_R_Inlay
                        metal    = new Color(0.76f, 0.60f, 0.39f); // A3_R_Brass
                        arch     = new Color(0.39f, 0.48f, 0.62f); // A3_R_Buttress
                        rubble   = new Color(0.53f, 0.57f, 0.69f); // A3_R_Tile
                        glow     = new Color(0.48f, 0.85f, 0.89f); // A3_R_Cyan
                        moss     = new Color(0.39f, 0.55f, 0.59f); // A3_R_Moss
                        coolTint = new Color(0.82f, 0.81f, 0.94f); // Exact Landmarks Act3 _CoolColor
                        mistTint = new Color(0.70f, 0.76f, 0.90f);
                    }
                    else
                    {
                        // Act 3 2D Past: Twilight Lavender-Mauve & Dusk Rose Archives
                        curb     = new Color(0.72f, 0.61f, 0.77f); // Soft lavender-mauve stone
                        paver    = new Color(0.88f, 0.80f, 0.87f); // Pale lilac-ivory floor
                        pillar   = new Color(0.97f, 0.92f, 0.96f); // Moonlit pearl-rose edge
                        runner   = new Color(0.76f, 0.39f, 0.50f); // Dusk rose-crimson carpet
                        metal    = new Color(0.92f, 0.75f, 0.42f); // Champagne antique gold
                        arch     = new Color(0.53f, 0.41f, 0.62f); // Deep twilight violet arch
                        rubble   = new Color(0.80f, 0.63f, 0.72f); // Dusty rose masonry
                        glow     = new Color(0.94f, 0.66f, 0.78f); // Warm rose-lantern glow
                        moss     = new Color(0.56f, 0.72f, 0.75f); // Silver-teal archive leaf
                        coolTint = new Color(0.79f, 0.72f, 0.86f);
                        mistTint = new Color(0.76f, 0.68f, 0.84f);
                    }
                    break;

                default: // Act4Finale
                    if (is3D)
                    {
                        curb     = new Color(0.49f, 0.55f, 0.67f); // A4_R_Wall
                        paver    = new Color(0.55f, 0.62f, 0.74f); // A4_R_Stone
                        pillar   = new Color(0.81f, 0.87f, 0.91f); // A4_R_Edge
                        runner   = new Color(0.75f, 0.80f, 0.86f); // A4_R_InlayLight
                        metal    = new Color(0.83f, 0.64f, 0.41f); // Brass accent
                        arch     = new Color(0.39f, 0.48f, 0.62f); // A4_R_Buttress
                        rubble   = new Color(0.53f, 0.57f, 0.69f); // A4_R_Tile
                        glow     = new Color(0.48f, 0.85f, 0.89f); // A4_R_Cyan
                        moss     = new Color(0.39f, 0.55f, 0.59f); // A4_R_Moss
                        coolTint = new Color(0.77f, 0.82f, 0.95f); // Exact Landmarks Act4 _CoolColor
                        mistTint = new Color(0.68f, 0.76f, 0.91f);
                    }
                    else
                    {
                        // Act 4 2D Past: Celestial Pearl-Ivory, Royal Indigo & Radiant Gold
                        curb     = new Color(0.90f, 0.92f, 0.97f); // Luminous pearl-ivory marble
                        paver    = new Color(0.96f, 0.95f, 0.91f); // Gilded alabaster floor
                        pillar   = new Color(0.99f, 0.99f, 1.00f); // Pure starlight white trim
                        runner   = new Color(0.28f, 0.36f, 0.62f); // Royal celestial indigo carpet
                        metal    = new Color(0.97f, 0.79f, 0.32f); // Radiant sacred gold
                        arch     = new Color(0.34f, 0.43f, 0.68f); // Starlight indigo arch
                        rubble   = new Color(0.80f, 0.84f, 0.93f); // Silver-blue stone
                        glow     = new Color(0.99f, 0.88f, 0.46f); // Golden starlight glow
                        moss     = new Color(0.54f, 0.78f, 0.86f); // Ethereal sky-cyan foliage
                        coolTint = new Color(0.74f, 0.81f, 0.95f);
                        mistTint = new Color(0.68f, 0.76f, 0.92f);
                    }
                    break;
            }

            if (is3D)
            {
                // Soft painterly stylized-miniature settings matching RealityStone.shader
                list.Add(MakeRealityMat(p + "Curb",   realityShader, curb,   coolTint, mistTint, 0f,    0f,    0.045f, 0.52f, 0.24f, 0.24f, 0.32f, moss));
                list.Add(MakeRealityMat(p + "Paver",  realityShader, paver,  coolTint, mistTint, 0f,    0f,    0.050f, 0.50f, 0.26f, 0.28f, 0.30f, moss));
                list.Add(MakeRealityMat(p + "Pillar", realityShader, pillar, coolTint, mistTint, 0.04f, 0f,    0.040f, 0.62f, 0.20f, 0.20f, 0.36f, moss));
                list.Add(MakeRealityMat(p + "Runner", realityShader, runner, coolTint, mistTint, act == ActTheme.Act2Workshop ? 0.35f : 0.06f, 0f, 0.035f, 0.85f, 0.16f, 0.14f, 0.22f, moss));
                list.Add(MakeRealityMat(p + "Metal",  realityShader, metal,  coolTint, mistTint, 0.78f, 0f,    0.035f, 0.90f, 0.06f, 0.08f, 0.28f, moss));
                list.Add(MakeRealityMat(p + "Arch",   realityShader, arch,   coolTint, mistTint, 0f,    0f,    0.045f, 0.55f, 0.24f, 0.22f, 0.20f, moss));
                list.Add(MakeRealityMat(p + "Rubble", realityShader, rubble, coolTint, mistTint, 0f,    0f,    0.055f, 0.85f, 0.18f, 0.32f, 0.24f, moss));
                list.Add(MakeRealityMat(p + "Glow",   realityShader, glow,   coolTint, mistTint, 0.08f, 0.82f, 0.010f, 1.00f, 0.00f, 0.00f, 0.00f, moss));
                list.Add(MakeRealityMat(p + "Moss",   realityShader, moss,   coolTint, mistTint, 0f,    0f,    0.045f, 1.40f, 0.08f, 0.16f, 0.12f, moss));
            }
            else
            {
                // 2D Past World: _ShadeStrength = 0 preserves luminous warm peach/cream flat-storybook aesthetic
                list.Add(MakeMiniatureMat(p + "Curb",   miniatureShader, curb,   0f, 0.55f, 0.20f, 0.18f));
                list.Add(MakeMiniatureMat(p + "Paver",  miniatureShader, paver,  0f, 0.52f, 0.22f, 0.14f));
                list.Add(MakeMiniatureMat(p + "Pillar", miniatureShader, pillar, 0f, 0.60f, 0.16f, 0.18f));
                list.Add(MakeMiniatureMat(p + "Runner", miniatureShader, runner, 0f, 0.80f, 0.14f, 0.20f));
                list.Add(MakeMiniatureMat(p + "Metal",  miniatureShader, metal,  0f, 0.90f, 0.10f, 0.24f));
                list.Add(MakeMiniatureMat(p + "Arch",   miniatureShader, arch,   0f, 0.55f, 0.20f, 0.10f));
                list.Add(MakeMiniatureMat(p + "Rubble", miniatureShader, rubble, 0f, 0.70f, 0.18f, 0.12f));
                list.Add(MakeRealityMat(p + "Glow",     realityShader,   glow,   coolTint, mistTint, 0.04f, 0.84f, 0.01f, 1.0f, 0f, 0f, 0f, moss));
                list.Add(MakeMiniatureMat(p + "Moss",   miniatureShader, moss,   0f, 1.10f, 0.12f, 0.16f));
            }

            return list;
        }

        private static Material MakeRealityMat(
            string name, Shader shader, Color baseColor, Color coolTint, Color mistTint,
            float metal, float ember, float grain, float tileScale, float grout, float weather, float bevel, Color mossColor)
        {
            var m = new Material(shader) { name = name, enableInstancing = true };
            m.SetColor("_BaseColor", baseColor);
            if (m.HasProperty("_CoolColor")) m.SetColor("_CoolColor", coolTint);
            if (m.HasProperty("_MistColor")) m.SetColor("_MistColor", mistTint);
            if (m.HasProperty("_Metal")) m.SetFloat("_Metal", metal);
            if (m.HasProperty("_Ember")) m.SetFloat("_Ember", ember);
            if (m.HasProperty("_Grain")) m.SetFloat("_Grain", grain);
            if (m.HasProperty("_Mist")) m.SetFloat("_Mist", 0.58f);
            if (m.HasProperty("_Cloud")) m.SetFloat("_Cloud", 0f);
            if (m.HasProperty("_TileScale")) m.SetFloat("_TileScale", tileScale);
            if (m.HasProperty("_GroutStrength")) m.SetFloat("_GroutStrength", grout);
            if (m.HasProperty("_Weathering")) m.SetFloat("_Weathering", weather);
            if (m.HasProperty("_BevelHighlight")) m.SetFloat("_BevelHighlight", bevel);
            if (m.HasProperty("_MossColor")) m.SetColor("_MossColor", mossColor);
            if (m.HasProperty("_ShadowStrength")) m.SetFloat("_ShadowStrength", 0.42f);
            if (m.HasProperty("_AOStrength")) m.SetFloat("_AOStrength", 0.52f);
            return m;
        }

        private static Material MakeMiniatureMat(
            string name, Shader shader, Color baseColor,
            float shadeStrength, float tileScale, float patternStrength, float topRim)
        {
            var m = new Material(shader) { name = name, enableInstancing = true };
            m.SetColor("_BaseColor", baseColor);
            if (m.HasProperty("_ShadeStrength")) m.SetFloat("_ShadeStrength", shadeStrength);
            if (m.HasProperty("_TileScale")) m.SetFloat("_TileScale", tileScale);
            if (m.HasProperty("_PatternStrength")) m.SetFloat("_PatternStrength", patternStrength);
            if (m.HasProperty("_TopRimStrength")) m.SetFloat("_TopRimStrength", topRim);
            if (m.HasProperty("_ShadowStrength")) m.SetFloat("_ShadowStrength", 0.55f);
            if (m.HasProperty("_AOStrength")) m.SetFloat("_AOStrength", 0.70f);
            return m;
        }

        // =====================================================================
        // Procedural Beveled Mesh Kit (pivot at bottom-center Y=0 unless noted)
        // =====================================================================

        /// <summary>Unit-length (1m along X) chamfered stone curbstone, width ~0.42m (Z), height ~0.24m (Y).</summary>
        private static Mesh BuildBeveledCurb(string name)
        {
            var b = new FlatMeshBuilder();
            // Lower body
            b.AddPrismLayer(0f, 0.16f, 0.96f, 0.42f, 0.94f, 0.40f);
            // Beveled top crown
            b.AddPrismLayer(0.16f, 0.24f, 0.94f, 0.40f, 0.84f, 0.30f);
            return b.ToMesh(name);
        }

        /// <summary>Low-profile beveled accent flagstone (1m x 0.045m x 1m) to break flat road silhouettes.</summary>
        private static Mesh BuildSteppedPaver(string name)
        {
            var b = new FlatMeshBuilder();
            b.AddPrismLayer(0f, 0.025f, 1.00f, 1.00f, 0.98f, 0.98f);
            b.AddPrismLayer(0.025f, 0.052f, 0.98f, 0.98f, 0.88f, 0.88f);
            return b.ToMesh(name);
        }

        /// <summary>Architectural roadside bollard / pilaster (height ~1.05m, width ~0.46m).</summary>
        private static Mesh BuildCarvedBollard(string name)
        {
            var b = new FlatMeshBuilder();
            // Plinth base
            b.AddPrismLayer(0.00f, 0.16f, 0.48f, 0.48f, 0.44f, 0.44f);
            // Plinth bevel
            b.AddPrismLayer(0.16f, 0.24f, 0.44f, 0.44f, 0.34f, 0.34f);
            // Tapered octagonal-feel shaft
            b.AddPrismLayer(0.24f, 0.82f, 0.32f, 0.32f, 0.27f, 0.27f);
            // Neck collar
            b.AddPrismLayer(0.82f, 0.88f, 0.27f, 0.27f, 0.36f, 0.36f);
            // Capital cap
            b.AddPrismLayer(0.88f, 0.99f, 0.42f, 0.42f, 0.40f, 0.40f);
            b.AddPrismLayer(0.99f, 1.06f, 0.40f, 0.40f, 0.26f, 0.26f);
            return b.ToMesh(name);
        }

        /// <summary>Weathered fractured stone pillar stump (height ~0.55m, diagonal chipped top).</summary>
        private static Mesh BuildBrokenBollard(string name)
        {
            var b = new FlatMeshBuilder();
            b.AddPrismLayer(0.00f, 0.16f, 0.48f, 0.48f, 0.44f, 0.44f);
            b.AddPrismLayer(0.16f, 0.24f, 0.44f, 0.44f, 0.34f, 0.34f);
            // Chipped diagonal fracture shaft
            Vector3[] bot = {
                new Vector3(-0.16f, 0.24f, -0.16f),
                new Vector3( 0.16f, 0.24f, -0.16f),
                new Vector3( 0.16f, 0.24f,  0.16f),
                new Vector3(-0.16f, 0.24f,  0.16f)
            };
            Vector3[] top = {
                new Vector3(-0.14f, 0.62f, -0.14f),
                new Vector3( 0.13f, 0.44f, -0.13f),
                new Vector3( 0.14f, 0.36f,  0.14f),
                new Vector3(-0.13f, 0.56f,  0.13f)
            };
            b.AddQuadLoft(bot, top, true);
            return b.ToMesh(name);
        }

        /// <summary>Stepped stone corbel / arch bracket (pivot at top Y=0, hangs down to Y=-1.1m).</summary>
        private static Mesh BuildBridgeCorbel(string name)
        {
            var b = new FlatMeshBuilder();
            // Stepped cantilevered tiers tapering downward
            b.AddPrismLayer(-0.22f, 0.00f, 0.72f, 0.96f, 0.76f, 1.00f);
            b.AddPrismLayer(-0.52f, -0.22f, 0.56f, 0.76f, 0.70f, 0.92f);
            b.AddPrismLayer(-0.84f, -0.52f, 0.40f, 0.54f, 0.54f, 0.72f);
            b.AddPrismLayer(-1.12f, -0.84f, 0.22f, 0.30f, 0.38f, 0.50f);
            return b.ToMesh(name);
        }

        /// <summary>Chamfered horizontal railing/balustrade bar (unit length 1m along X, height 0.12m, thickness 0.12m).</summary>
        private static Mesh BuildTrimRail(string name)
        {
            var b = new FlatMeshBuilder();
            b.AddPrismLayer(-0.06f, 0.02f, 1.00f, 0.11f, 1.00f, 0.13f);
            b.AddPrismLayer(0.02f, 0.06f, 1.00f, 0.13f, 1.00f, 0.08f);
            return b.ToMesh(name);
        }

        /// <summary>Thin beveled central runner/carpet/inlay plaque (1m x 0.032m x 1m).</summary>
        private static Mesh BuildCenterRunner(string name)
        {
            var b = new FlatMeshBuilder();
            b.AddPrismLayer(0f, 0.018f, 1.00f, 1.00f, 0.99f, 0.98f);
            b.AddPrismLayer(0.018f, 0.032f, 0.99f, 0.98f, 0.97f, 0.90f);
            return b.ToMesh(name);
        }

        /// <summary>Faceted glowing lantern crystal diamond (pivot at base Y=0, height 0.34m).</summary>
        private static Mesh BuildLanternFinial(string name)
        {
            var b = new FlatMeshBuilder();
            b.AddOctagonLoft(0.00f, 0.12f, 0.07f, 0.14f, false, false);
            b.AddOctagonLoft(0.12f, 0.24f, 0.14f, 0.13f, false, false);
            b.AddOctagonLoft(0.24f, 0.35f, 0.13f, 0.01f, false, true);
            return b.ToMesh(name);
        }

        /// <summary>Irregular faceted fractured rubble stone chunk (radius ~0.24m, bottom at Y=0).</summary>
        private static Mesh BuildRubbleRock(string name, int seed)
        {
            var rng = new System.Random(seed);
            var b = new FlatMeshBuilder();

            const int sides = 6;
            Vector3[] r0 = new Vector3[sides];
            Vector3[] r1 = new Vector3[sides];
            Vector3[] r2 = new Vector3[sides];

            for (int i = 0; i < sides; i++)
            {
                float ang = (i / (float)sides) * Mathf.PI * 2f + ((float)rng.NextDouble() - 0.5f) * 0.28f;
                float radBase = 0.22f + (float)rng.NextDouble() * 0.10f;
                float radMid = radBase * (0.88f + (float)rng.NextDouble() * 0.22f);
                float radTop = radBase * (0.35f + (float)rng.NextDouble() * 0.25f);
                float hMid = 0.11f + (float)rng.NextDouble() * 0.07f;
                float hTop = 0.22f + (float)rng.NextDouble() * 0.09f;

                float c = Mathf.Cos(ang);
                float s = Mathf.Sin(ang);
                r0[i] = new Vector3(c * radBase, 0f, s * radBase);
                r1[i] = new Vector3(c * radMid, hMid, s * radMid);
                r2[i] = new Vector3(c * radTop, hTop, s * radTop);
            }

            b.AddRingLoft(r0, r1, false, false);
            b.AddRingLoft(r1, r2, false, true);
            return b.ToMesh(name);
        }

        /// <summary>Stylized low-poly moss / grass tuft cluster (3 overlapping pointed blades/mounds).</summary>
        private static Mesh BuildMossTuft(string name)
        {
            var b = new FlatMeshBuilder();
            AddBlade(b, new Vector3(0f, 0f, 0f), 0f, 0.28f, 0.14f, 0.12f);
            AddBlade(b, new Vector3(0.11f, 0f, 0.06f), 115f, 0.22f, 0.12f, 0.10f);
            AddBlade(b, new Vector3(-0.09f, 0f, 0.08f), 235f, 0.24f, 0.13f, 0.11f);
            return b.ToMesh(name);
        }

        private static void AddBlade(FlatMeshBuilder b, Vector3 offset, float yawDeg, float height, float width, float tilt)
        {
            Quaternion rot = Quaternion.Euler(0f, yawDeg, 0f);
            Vector3 p0 = offset + rot * new Vector3(-width * 0.5f, 0f, -width * 0.35f);
            Vector3 p1 = offset + rot * new Vector3( width * 0.5f, 0f, -width * 0.35f);
            Vector3 p2 = offset + rot * new Vector3( 0f, 0f, width * 0.55f);
            Vector3 tip = offset + rot * new Vector3(0f, height, tilt);

            b.AddTriangle(p0, tip, p1);
            b.AddTriangle(p1, tip, p2);
            b.AddTriangle(p2, tip, p0);
        }

        // =====================================================================
        // Helpers
        // =====================================================================

        private static void EnsureFolder(string assetPath)
        {
            if (AssetDatabase.IsValidFolder(assetPath)) return;
            string parent = Path.GetDirectoryName(assetPath)?.Replace("\\", "/");
            string name = Path.GetFileName(assetPath);
            if (!string.IsNullOrEmpty(parent) && !AssetDatabase.IsValidFolder(parent))
            {
                EnsureFolder(parent);
            }
            AssetDatabase.CreateFolder(parent, name);
        }

        private static void AddSubAsset(UnityEngine.Object obj, string path)
        {
            AssetDatabase.AddObjectToAsset(obj, path);
        }

        private static Dictionary<string, T> LoadSubAssets<T>(string path) where T : UnityEngine.Object
        {
            var map = new Dictionary<string, T>();
            if (!File.Exists(path)) return map;
            var all = AssetDatabase.LoadAllAssetsAtPath(path);
            foreach (var obj in all)
            {
                if (obj is T typed && !map.ContainsKey(typed.name))
                {
                    map[typed.name] = typed;
                }
            }
            return map;
        }

        private static Color Hex(string hex)
        {
            return ColorUtility.TryParseHtmlString(hex, out Color c) ? c : Color.white;
        }

        /// <summary>Builds flat-shaded crisp architectural meshes with clean hard normals.</summary>
        private sealed class FlatMeshBuilder
        {
            private readonly List<Vector3> verts = new List<Vector3>();
            private readonly List<Vector3> normals = new List<Vector3>();
            private readonly List<int> tris = new List<int>();

            public void AddTriangle(Vector3 a, Vector3 b, Vector3 c)
            {
                Vector3 n = Vector3.Cross(b - a, c - a);
                if (n.sqrMagnitude < 1e-8f) return;
                n.Normalize();
                int idx = verts.Count;
                verts.Add(a); verts.Add(b); verts.Add(c);
                normals.Add(n); normals.Add(n); normals.Add(n);
                tris.Add(idx); tris.Add(idx + 1); tris.Add(idx + 2);
            }

            public void AddQuad(Vector3 a, Vector3 b, Vector3 c, Vector3 d)
            {
                AddTriangle(a, b, c);
                AddTriangle(a, c, d);
            }

            public void AddPrismLayer(float yBot, float yTop, float wXBot, float wZBot, float wXTop, float wZTop)
            {
                float bx = wXBot * 0.5f, bz = wZBot * 0.5f;
                float tx = wXTop * 0.5f, tz = wZTop * 0.5f;

                Vector3[] bot = {
                    new Vector3(-bx, yBot, -bz),
                    new Vector3( bx, yBot, -bz),
                    new Vector3( bx, yBot,  bz),
                    new Vector3(-bx, yBot,  bz)
                };
                Vector3[] top = {
                    new Vector3(-tx, yTop, -tz),
                    new Vector3( tx, yTop, -tz),
                    new Vector3( tx, yTop,  tz),
                    new Vector3(-tx, yTop,  tz)
                };
                AddQuadLoft(bot, top, true);
            }

            public void AddQuadLoft(Vector3[] bot, Vector3[] top, bool capTop)
            {
                // Side faces (outward normals)
                AddQuad(bot[0], top[0], top[1], bot[1]); // -Z
                AddQuad(bot[1], top[1], top[2], bot[2]); // +X
                AddQuad(bot[2], top[2], top[3], bot[3]); // +Z
                AddQuad(bot[3], top[3], top[0], bot[0]); // -X
                if (capTop)
                {
                    AddQuad(top[0], top[3], top[2], top[1]); // +Y
                }
                AddQuad(bot[0], bot[1], bot[2], bot[3]); // -Y
            }

            public void AddOctagonLoft(float yBot, float yTop, float rBot, float rTop, bool capBot, bool capTop)
            {
                const int n = 8;
                Vector3[] bot = new Vector3[n];
                Vector3[] top = new Vector3[n];
                for (int i = 0; i < n; i++)
                {
                    float ang = (i / (float)n) * Mathf.PI * 2f + Mathf.PI / 8f;
                    float c = Mathf.Cos(ang);
                    float s = Mathf.Sin(ang);
                    bot[i] = new Vector3(c * rBot, yBot, s * rBot);
                    top[i] = new Vector3(c * rTop, yTop, s * rTop);
                }
                AddRingLoft(bot, top, capBot, capTop);
            }

            public void AddRingLoft(Vector3[] bot, Vector3[] top, bool capBot, bool capTop)
            {
                int n = bot.Length;
                for (int i = 0; i < n; i++)
                {
                    int next = (i + 1) % n;
                    AddQuad(bot[i], top[i], top[next], bot[next]);
                }

                if (capTop)
                {
                    Vector3 center = Vector3.zero;
                    for (int i = 0; i < n; i++) center += top[i];
                    center /= n;
                    for (int i = 0; i < n; i++)
                    {
                        int next = (i + 1) % n;
                        AddTriangle(center, top[next], top[i]);
                    }
                }

                if (capBot)
                {
                    Vector3 center = Vector3.zero;
                    for (int i = 0; i < n; i++) center += bot[i];
                    center /= n;
                    for (int i = 0; i < n; i++)
                    {
                        int next = (i + 1) % n;
                        AddTriangle(center, bot[i], bot[next]);
                    }
                }
            }

            public Mesh ToMesh(string name)
            {
                var mesh = new Mesh { name = name };
                mesh.SetVertices(verts);
                mesh.SetNormals(normals);
                mesh.SetTriangles(tris, 0);
                mesh.RecalculateBounds();
                return mesh;
            }
        }
    }
}
