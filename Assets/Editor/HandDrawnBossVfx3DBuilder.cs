using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace DualWorldCorridor.EditorTools
{
    /// <summary>
    /// Boss 攻击 3D 手绘特效构建器（手绘卡片 + 粒子）。
    ///
    /// 契约（与 BossAttack.cs 的 SpawnVfx 严格对齐）：
    ///   prefab 以原点为中心、localScale=1 摆放，尺寸等于判定框；
    ///   流动方向是本地 -X。
    ///   攻击1：200 x 10 x 10（沿世界 -X，不旋转）
    ///   攻击2： 30 x  30 x 30（场地中心）
    ///   攻击3：  5 x  5 x 50（沿本地 -X；脚本会把 -X 转到 -Z）
    ///
    /// 结构：手绘贴图卡片（MeshRenderer + DualWorld/VFX/HandDrawn）+ ParticleSystem 粒子
    ///       + Light 光斑 + Animator 循环脉冲（炮口/爆点/光环/方壳/圆环的缩放与旋转）。
    ///
    /// 菜单：Tools/Boss手绘3D特效一键构建
    /// </summary>
    public static class HandDrawnBossVfx3DBuilder
    {
        private const string RootDir = "Assets/Art/Boss/BossAttack/3D_HandDrawn";
        private const string TexDir = RootDir + "/Textures";
        private const string MatDir = RootDir + "/Materials";
        private const string MeshDir = RootDir + "/Meshes";
        private const string ClipDir = RootDir + "/Clips";
        private const string PrefabDir = "Assets/Art/Boss/BossAttack/Prefabs";
        private const string ShaderName = "DualWorld/VFX/HandDrawn";

        private const float SRC_ALPHA = 5f;
        private const float ONE = 1f;
        private const float ONE_MINUS_SRC_ALPHA = 10f;

        private static readonly List<string> log = new List<string>();

        [MenuItem("Tools/Boss手绘3D特效一键构建 (手绘卡片+粒子)")]
        public static void RunFromMenu()
        {
            var report = BuildAll();
            Debug.Log("[HandDrawnBossVfx3D] 完成\n" + report);
        }

        public static string BuildAll()
        {
            log.Clear();
            EnsureFolder(MatDir);
            EnsureFolder(MeshDir);
            EnsureFolder(ClipDir);
            EnsureFolder(PrefabDir);

            ConfigureTextures();
            CreateMaterials();
            CreateMeshes();

            BuildAttack1();
            BuildAttack2();
            BuildAttack3();

            AssignConfig();

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            return string.Join("\n", log.ToArray());
        }

        // ================================================================== 贴图

        private static void ConfigureTextures()
        {
            string[] tiling = { "T_HD_BeamCore", "T_HD_BeamEdge", "T_HD_BeamTear" };
            int n = 0;
            foreach (var guid in AssetDatabase.FindAssets("t:Texture2D", new[] { TexDir }))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                var imp = AssetImporter.GetAtPath(path) as TextureImporter;
                if (imp == null)
                {
                    continue;
                }
                var name = Path.GetFileNameWithoutExtension(path);
                bool isTiling = System.Array.IndexOf(tiling, name) >= 0;

                imp.textureType = TextureImporterType.Default;
                imp.sRGBTexture = true;
                imp.alphaIsTransparency = true;
                imp.filterMode = FilterMode.Bilinear;
                imp.wrapMode = isTiling ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;
                imp.npotScale = TextureImporterNPOTScale.None;
                imp.maxTextureSize = 2048;
                imp.textureCompression = TextureImporterCompression.Uncompressed;
                // 光束很长会被大幅缩小，开 mipmap 防远处闪烁（加法混合不怕 mip 压暗）
                imp.mipmapEnabled = isTiling;
                imp.SaveAndReimport();
                n++;
            }
            log.Add(string.Format("贴图: {0} 张按 3D VFX 用途配置（光束类 Repeat+mipmap，卡片类 Clamp）", n));
        }

        // ================================================================== 材质

        private static readonly Dictionary<string, Material> Mats = new Dictionary<string, Material>();

        private static Material Mat(string name, string tex, Color tint, Vector2 scroll,
                                    bool additive, float intensity = 1f, float alphaPow = 1f)
        {
            var path = MatDir + "/" + name + ".mat";
            var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(TexDir + "/" + tex + ".png");
            if (texture == null)
            {
                log.Add("  [警告] 缺贴图 " + tex);
            }

            var sh = Shader.Find(ShaderName);
            if (sh == null)
            {
                log.Add("  [错误] 找不到 shader " + ShaderName);
                return null;
            }

            var m = new Material(sh);
            m.name = name;
            if (texture != null)
            {
                m.SetTexture("_BaseMap", texture);
            }
            m.SetColor("_Color", tint);
            m.SetVector("_Scroll", new Vector4(scroll.x, scroll.y, 0f, 0f));
            m.SetFloat("_Intensity", intensity);
            m.SetFloat("_AlphaPow", alphaPow);
            m.SetFloat("_SrcBlend", SRC_ALPHA);
            m.SetFloat("_DstBlend", additive ? ONE : ONE_MINUS_SRC_ALPHA);
            m.renderQueue = 3000;
            m.SetOverrideTag("RenderType", "Transparent");

            AssetDatabase.DeleteAsset(path);
            AssetDatabase.CreateAsset(m, path);
            return m;
        }

        private static void CreateMaterials()
        {
            Mats.Clear();
            // 光束层（UV 沿 -X 滚动 -> 视觉上向 -X 流）
            Mats["BeamCore"] = Mat("M_HD_BeamCore", "T_HD_BeamCore", new Color(1.6f, 1.32f, 0.95f, 1f), new Vector2(0.55f, 0f), true, 1.25f);
            Mats["BeamHot"] = Mat("M_HD_BeamHot", "T_HD_BeamCore", new Color(2.1f, 1.9f, 1.7f, 1f), new Vector2(1.1f, 0f), true, 1.4f);
            Mats["BeamEdge"] = Mat("M_HD_BeamEdge", "T_HD_BeamEdge", new Color(1f, 0.85f, 0.7f, 1f), new Vector2(0.25f, 0f), false, 1f, 1.4f);
            Mats["BeamTear"] = Mat("M_HD_BeamTear", "T_HD_BeamTear", new Color(2.0f, 1.7f, 1.2f, 1f), new Vector2(1.6f, 0f), true, 1.2f);
            Mats["BeamGlow"] = Mat("M_HD_BeamGlow", "T_HD_BeamGlow", new Color(1.5f, 0.9f, 0.45f, 1f), new Vector2(0.22f, 0f), true, 1.1f);
            // 金色系（攻击3）：同一套贴图，靠染色变金
            Mats["BeamCoreGold"] = Mat("M_HD_BeamCoreGold", "T_HD_BeamCore", new Color(1.5f, 1.08f, 0.58f, 1f), new Vector2(0.5f, 0f), true, 1.25f);
            Mats["BeamHotGold"] = Mat("M_HD_BeamHotGold", "T_HD_BeamCore", new Color(2.05f, 1.8f, 1.2f, 1f), new Vector2(1.0f, 0f), true, 1.4f);
            Mats["BeamTearGold"] = Mat("M_HD_BeamTearGold", "T_HD_BeamTear", new Color(2.2f, 1.65f, 0.75f, 1f), new Vector2(1.5f, 0f), true, 1.2f);
            Mats["BeamGlowGold"] = Mat("M_HD_BeamGlowGold", "T_HD_BeamGlowGold", new Color(1.45f, 1.05f, 0.55f, 1f), new Vector2(0.2f, 0f), true, 0.9f);
            // 卡片层
            Mats["Muzzle"] = Mat("M_HD_Muzzle", "T_HD_Muzzle", new Color(1.9f, 1.5f, 1.0f, 1f), Vector2.zero, true, 1.3f);
            Mats["Impact"] = Mat("M_HD_Impact", "T_HD_Impact", new Color(1.9f, 1.35f, 0.8f, 1f), Vector2.zero, true, 1.3f);
            Mats["ImpactCool"] = Mat("M_HD_ImpactCool", "T_HD_ImpactCool", new Color(1.2f, 1.7f, 2.2f, 1f), Vector2.zero, true, 1.3f);
            Mats["Halo"] = Mat("M_HD_Halo", "T_HD_Halo", new Color(1.5f, 1.1f, 0.7f, 1f), Vector2.zero, true, 1.1f);
            Mats["HaloCool"] = Mat("M_HD_HaloCool", "T_HD_HaloCool", new Color(0.8f, 1.5f, 2.2f, 1f), Vector2.zero, true, 1.1f);
            Mats["HaloGold"] = Mat("M_HD_HaloGold", "T_HD_HaloGold", new Color(1.9f, 1.35f, 0.5f, 1f), Vector2.zero, true, 1.1f);
            Mats["Ring"] = Mat("M_HD_Ring", "T_HD_Ring", new Color(1.8f, 1.15f, 0.6f, 1f), Vector2.zero, true, 1.2f);
            Mats["RingCool"] = Mat("M_HD_RingCool", "T_HD_RingCool", new Color(1.7f, 2.3f, 2.6f, 1f), Vector2.zero, true, 1.2f);
            Mats["Cross"] = Mat("M_HD_Cross", "T_HD_Cross", new Color(1.7f, 1.36f, 0.72f, 1f), Vector2.zero, true, 1.25f);
            Mats["Matrix"] = Mat("M_HD_MatrixPanel", "T_HD_MatrixPanel", new Color(0.5f, 1.15f, 1.8f, 1f), Vector2.zero, true, 1.15f);
            // 粒子层
            Mats["Spark"] = Mat("M_HD_Spark", "T_HD_Spark", new Color(2.0f, 1.7f, 1.2f, 1f), Vector2.zero, true, 1.3f);
            Mats["Ember"] = Mat("M_HD_Ember", "T_HD_Ember", new Color(1.8f, 1.2f, 0.6f, 1f), Vector2.zero, true, 1.2f);
            Mats["EmberCool"] = Mat("M_HD_EmberCool", "T_HD_Ember", new Color(0.6f, 1.3f, 2.0f, 1f), Vector2.zero, true, 1.2f);
            Mats["InkDot"] = Mat("M_HD_InkDot", "T_HD_InkDot", new Color(0.12f, 0.05f, 0.03f, 1f), Vector2.zero, false, 1f, 1.5f);
            Mats["Smoke"] = Mat("M_HD_Smoke", "T_HD_Smoke", new Color(0.16f, 0.11f, 0.09f, 1f), Vector2.zero, false, 1f, 1.1f);
            Mats["Cell"] = Mat("M_HD_Cell", "T_HD_Cell", new Color(0.7f, 1.25f, 1.9f, 1f), Vector2.zero, true, 1.2f);
            log.Add("材质: " + Mats.Count + " 个（DualWorld/VFX/HandDrawn，加法/透明由材质参数决定）");
        }

        // ================================================================== 网格

        private static readonly Dictionary<string, Mesh> Meshes = new Dictionary<string, Mesh>();

        private static Mesh SaveMesh(string name, Mesh m)
        {
            var path = MeshDir + "/" + name + ".asset";
            AssetDatabase.DeleteAsset(path);
            m.name = name;
            AssetDatabase.CreateAsset(m, path);
            return AssetDatabase.LoadAssetAtPath<Mesh>(path);
        }

        private static void PushQuad(List<Vector3> verts, List<Vector2> uvs, List<Color> cols,
                                     List<int> tris, Vector3 a, Vector3 b, Vector3 c, Vector3 d)
        {
            int i0 = verts.Count;
            verts.Add(a); verts.Add(b); verts.Add(c); verts.Add(d);
            uvs.Add(new Vector2(0, 0)); uvs.Add(new Vector2(1, 0));
            uvs.Add(new Vector2(1, 1)); uvs.Add(new Vector2(0, 1));
            cols.Add(Color.white); cols.Add(Color.white); cols.Add(Color.white); cols.Add(Color.white);
            tris.Add(i0); tris.Add(i0 + 1); tris.Add(i0 + 2);
            tris.Add(i0); tris.Add(i0 + 2); tris.Add(i0 + 3);
        }

        private static Mesh FromQuads(string name, List<Vector3> verts, List<Vector2> uvs,
                                      List<Color> cols, List<int> tris)
        {
            var m = new Mesh();
            m.SetVertices(verts);
            m.SetUVs(0, uvs);
            m.SetColors(cols);
            m.SetTriangles(tris, 0);
            m.RecalculateNormals();
            m.RecalculateBounds();
            return SaveMesh(name, m);
        }

        /// <summary>沿 X 的两片交叉长条（XY 面 + XZ 面），UV 的 u 沿 X 展开，可直接滚动。</summary>
        private static Mesh BeamMesh(string name, float length, float width)
        {
            float hx = length * 0.5f, hw = width * 0.5f;
            var verts = new List<Vector3>();
            var uvs = new List<Vector2>();
            var cols = new List<Color>();
            var tris = new List<int>();
            PushQuad(verts, uvs, cols, tris,
                new Vector3(-hx, -hw, 0), new Vector3(hx, -hw, 0),
                new Vector3(hx, hw, 0), new Vector3(-hx, hw, 0));
            PushQuad(verts, uvs, cols, tris,
                new Vector3(-hx, 0, -hw), new Vector3(hx, 0, -hw),
                new Vector3(hx, 0, hw), new Vector3(-hx, 0, hw));
            return FromQuads(name, verts, uvs, cols, tris);
        }

        /// <summary>轴对齐交叉卡片：2 或 3 片正交平面，任何角度看都有体积感。</summary>
        private static Mesh CrossedCardMesh(string name, float size, int planes)
        {
            float h = size * 0.5f;
            var verts = new List<Vector3>();
            var uvs = new List<Vector2>();
            var cols = new List<Color>();
            var tris = new List<int>();
            PushQuad(verts, uvs, cols, tris,
                new Vector3(-h, -h, 0), new Vector3(h, -h, 0), new Vector3(h, h, 0), new Vector3(-h, h, 0));
            if (planes >= 2)
            {
                PushQuad(verts, uvs, cols, tris,
                    new Vector3(-h, 0, -h), new Vector3(h, 0, -h), new Vector3(h, 0, h), new Vector3(-h, 0, h));
            }
            if (planes >= 3)
            {
                PushQuad(verts, uvs, cols, tris,
                    new Vector3(0, -h, -h), new Vector3(0, -h, h), new Vector3(0, h, h), new Vector3(0, h, -h));
            }
            return FromQuads(name, verts, uvs, cols, tris);
        }

        /// <summary>立方壳：6 个面，每面 UV 0..1（整面铺一张矩阵面板）。</summary>
        private static Mesh BoxShellMesh(string name, float size)
        {
            float h = size * 0.5f;
            var verts = new List<Vector3>();
            var uvs = new List<Vector2>();
            var cols = new List<Color>();
            var tris = new List<int>();
            PushQuad(verts, uvs, cols, tris,
                new Vector3(-h, -h, h), new Vector3(h, -h, h), new Vector3(h, h, h), new Vector3(-h, h, h));
            PushQuad(verts, uvs, cols, tris,
                new Vector3(h, -h, -h), new Vector3(-h, -h, -h), new Vector3(-h, h, -h), new Vector3(h, h, -h));
            PushQuad(verts, uvs, cols, tris,
                new Vector3(h, -h, h), new Vector3(h, -h, -h), new Vector3(h, h, -h), new Vector3(h, h, h));
            PushQuad(verts, uvs, cols, tris,
                new Vector3(-h, -h, -h), new Vector3(-h, -h, h), new Vector3(-h, h, h), new Vector3(-h, h, -h));
            PushQuad(verts, uvs, cols, tris,
                new Vector3(-h, h, h), new Vector3(h, h, h), new Vector3(h, h, -h), new Vector3(-h, h, -h));
            PushQuad(verts, uvs, cols, tris,
                new Vector3(-h, -h, -h), new Vector3(h, -h, -h), new Vector3(h, -h, h), new Vector3(-h, -h, h));
            return FromQuads(name, verts, uvs, cols, tris);
        }

        private static Mesh FlatQuadMesh(string name, float w, float hgt)
        {
            float hx = w * 0.5f, hy = hgt * 0.5f;
            var verts = new List<Vector3>();
            var uvs = new List<Vector2>();
            var cols = new List<Color>();
            var tris = new List<int>();
            PushQuad(verts, uvs, cols, tris,
                new Vector3(-hx, -hy, 0), new Vector3(hx, -hy, 0),
                new Vector3(hx, hy, 0), new Vector3(-hx, hy, 0));
            return FromQuads(name, verts, uvs, cols, tris);
        }

        private static void CreateMeshes()
        {
            Meshes.Clear();
            Meshes["Beam200"] = BeamMesh("SM_HD_Beam200", 200f, 1f);
            Meshes["Beam50"] = BeamMesh("SM_HD_Beam50", 50f, 1f);
            Meshes["Card2"] = CrossedCardMesh("SM_HD_Card2", 1f, 2);
            Meshes["Card3"] = CrossedCardMesh("SM_HD_Card3", 1f, 3);
            Meshes["Box30"] = BoxShellMesh("SM_HD_Box30", 30f);
            Meshes["Quad"] = FlatQuadMesh("SM_HD_Quad", 1f, 1f);
            log.Add("网格: " + Meshes.Count + " 个（交叉长条 / 交叉卡片 / 立方壳 / 平面片）");
        }

        // ================================================================== 通用搭件

        private static GameObject Child(GameObject parent, string name, Mesh mesh, Material mat,
                                        Vector3 pos, Vector3 euler, Vector3 scale, int sortOrder)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent.transform, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = Quaternion.Euler(euler);
            go.transform.localScale = scale;

            var mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            mr.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
            mr.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
            mr.sortingOrder = sortOrder;
            return go;
        }

        private static GameObject Root(string name)
        {
            var go = new GameObject(name);
            go.transform.position = Vector3.zero;
            go.transform.rotation = Quaternion.identity;
            go.transform.localScale = Vector3.one;
            return go;
        }

        private static void AddLight(GameObject parent, string name, Vector3 pos, Color color,
                                     float intensity, float range)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent.transform, false);
            go.transform.localPosition = pos;
            var l = go.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = color;
            l.intensity = intensity;
            l.range = range;
            l.shadows = LightShadows.None;
            l.renderMode = LightRenderMode.Auto;
        }

        // ================================================================== 粒子

        private class PsCfg
        {
            public float lifetimeMin = 0.6f, lifetimeMax = 1.4f;
            public float speedMin, speedMax;
            public float sizeMin = 0.3f, sizeMax = 0.9f;
            public float gravity;
            public float rate = 40f;
            public int maxParticles = 400;
            public ParticleSystemShapeType shape = ParticleSystemShapeType.Box;
            public Vector3 shapeScale = new Vector3(1, 1, 1);
            public float shapeRadius = 1f;
            public float duration = 2f;
            public Color colorA = Color.white, colorB = Color.white;
            public AnimationCurve sizeOverLife;
            public Gradient colorOverLife;
            public Vector3 worldVel;
            public bool useWorldVel;
            public ParticleSystemRenderMode renderMode = ParticleSystemRenderMode.Billboard;
            public float velocityScale = 0.05f, lengthScale = 2f;
            public float rotationSpeed;
            public Material mat;
            public int sortingOrder = 10;
            public Vector3 emitterPos = Vector3.zero;
        }

        private static void CreatePs(GameObject parent, string name, PsCfg c)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent.transform, false);
            go.transform.localPosition = c.emitterPos;

            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.duration = c.duration;
            main.loop = true;
            main.prewarm = true;
            main.playOnAwake = true;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.scalingMode = ParticleSystemScalingMode.Hierarchy;
            main.startLifetime = new ParticleSystem.MinMaxCurve(c.lifetimeMin, c.lifetimeMax);
            main.startSpeed = new ParticleSystem.MinMaxCurve(c.speedMin, c.speedMax);
            main.startSize = new ParticleSystem.MinMaxCurve(c.sizeMin, c.sizeMax);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, 6.2831f);
            main.startColor = new ParticleSystem.MinMaxGradient(c.colorA, c.colorB);
            main.gravityModifier = c.gravity;
            main.maxParticles = c.maxParticles;

            var em = ps.emission;
            em.enabled = true;
            em.rateOverTime = c.rate;

            var sh = ps.shape;
            sh.enabled = true;
            sh.shapeType = c.shape;
            sh.scale = c.shapeScale;
            sh.radius = c.shapeRadius;

            if (c.sizeOverLife != null)
            {
                var sol = ps.sizeOverLifetime;
                sol.enabled = true;
                sol.size = new ParticleSystem.MinMaxCurve(1f, c.sizeOverLife);
            }

            if (c.colorOverLife != null)
            {
                var col = ps.colorOverLifetime;
                col.enabled = true;
                col.color = new ParticleSystem.MinMaxGradient(c.colorOverLife);
            }

            if (c.useWorldVel)
            {
                var vol = ps.velocityOverLifetime;
                vol.enabled = true;
                vol.space = ParticleSystemSimulationSpace.World;
                vol.x = new ParticleSystem.MinMaxCurve(c.worldVel.x);
                vol.y = new ParticleSystem.MinMaxCurve(c.worldVel.y);
                vol.z = new ParticleSystem.MinMaxCurve(c.worldVel.z);
            }

            if (Mathf.Abs(c.rotationSpeed) > 0.001f)
            {
                var rol = ps.rotationOverLifetime;
                rol.enabled = true;
                rol.z = new ParticleSystem.MinMaxCurve(-c.rotationSpeed, c.rotationSpeed);
            }

            var psr = go.GetComponent<ParticleSystemRenderer>();
            if (psr == null)
            {
                psr = go.AddComponent<ParticleSystemRenderer>();
            }
            psr.sharedMaterial = c.mat;
            psr.renderMode = c.renderMode;
            psr.velocityScale = c.velocityScale;
            psr.lengthScale = c.lengthScale;
            psr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            psr.receiveShadows = false;
            psr.sortingOrder = c.sortingOrder;
            psr.alignment = ParticleSystemRenderSpace.View;
        }

        /// <summary>用 [t0,v0, t1,v1, ...] 造一条曲线。</summary>
        private static AnimationCurve Curve(params float[] pairs)
        {
            var c = new AnimationCurve();
            for (int i = 0; i + 1 < pairs.Length; i += 2)
            {
                c.AddKey(pairs[i], pairs[i + 1]);
            }
            return c;
        }

        private static Gradient Grad(Color[] colors, float[] colorTimes, float[] alphas, float[] alphaTimes)
        {
            var g = new Gradient();
            var ck = new GradientColorKey[colors.Length];
            for (int i = 0; i < colors.Length; i++)
            {
                ck[i] = new GradientColorKey(colors[i], colorTimes[i]);
            }
            var ak = new GradientAlphaKey[alphas.Length];
            for (int i = 0; i < alphas.Length; i++)
            {
                ak[i] = new GradientAlphaKey(alphas[i], alphaTimes[i]);
            }
            g.SetKeys(ck, ak);
            return g;
        }

        // ================================================================== Animator

        private static void BuildPulseAnimator(string ctrlName, string clipName,
                                               AnimationClip clip, GameObject root)
        {
            var clipPath = ClipDir + "/" + clipName + ".anim";
            var ctrlPath = ClipDir + "/" + ctrlName + ".controller";
            AssetDatabase.DeleteAsset(clipPath);
            AssetDatabase.DeleteAsset(ctrlPath);

            clip.name = clipName;
            var settings = AnimationUtility.GetAnimationClipSettings(clip);
            settings.loopTime = true;
            AnimationUtility.SetAnimationClipSettings(clip, settings);
            clip.wrapMode = WrapMode.Loop;
            AssetDatabase.CreateAsset(clip, clipPath);

            var ctrl = AnimatorController.CreateAnimatorControllerAtPath(ctrlPath);
            var sm = ctrl.layers[0].stateMachine;
            var st = sm.AddState(clipName);
            st.motion = AssetDatabase.LoadAssetAtPath<AnimationClip>(clipPath);
            sm.defaultState = st;

            var anim = root.AddComponent<Animator>();
            anim.runtimeAnimatorController = ctrl;
            anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            anim.applyRootMotion = false;
        }

        /// <summary>给某个子物体打 uniform 缩放关键帧（x/y/z 同值）。</summary>
        private static void KeyScaleUniform(AnimationClip clip, string path, float[] times, float[] values)
        {
            string[] props = { "m_LocalScale.x", "m_LocalScale.y", "m_LocalScale.z" };
            for (int axis = 0; axis < 3; axis++)
            {
                var b = new EditorCurveBinding
                {
                    type = typeof(Transform),
                    path = path,
                    propertyName = props[axis]
                };
                var curve = new AnimationCurve();
                for (int i = 0; i < times.Length; i++)
                {
                    curve.AddKey(times[i], values[i]);
                }
                AnimationUtility.SetEditorCurve(clip, b, curve);
            }
        }

        private static void KeySpin(AnimationClip clip, string path, float t0, float a0, float t1, float a1)
        {
            var b = new EditorCurveBinding
            {
                type = typeof(Transform),
                path = path,
                propertyName = "localEulerAnglesRaw.x"
            };
            var curve = new AnimationCurve();
            curve.AddKey(t0, a0);
            curve.AddKey(t1, a1);
            AnimationUtility.SetEditorCurve(clip, b, curve);
        }

        // ================================================================== 攻击1：粗激光

        private static void BuildAttack1()
        {
            var root = Root("BossAttack1_HD_3D");
            var beam = Meshes["Beam200"];
            var card2 = Meshes["Card2"];
            var card3 = Meshes["Card3"];

            // 光束五层：柔光壳 / 墨边 / 主体 / 撕裂 / 白热芯
            Child(root, "BeamGlow", beam, Mats["BeamGlow"], Vector3.zero, Vector3.zero,
                  new Vector3(1f, 17f, 17f), 0);
            Child(root, "BeamEdge", beam, Mats["BeamEdge"], Vector3.zero, Vector3.zero,
                  new Vector3(1f, 7.8f, 7.8f), 4);
            Child(root, "BeamCore", beam, Mats["BeamCore"], Vector3.zero, Vector3.zero,
                  new Vector3(1f, 7.0f, 7.0f), 2);
            Child(root, "BeamTear", beam, Mats["BeamTear"], Vector3.zero, Vector3.zero,
                  new Vector3(1f, 8.2f, 8.2f), 3);
            Child(root, "BeamHot", beam, Mats["BeamHot"], Vector3.zero, Vector3.zero,
                  new Vector3(1f, 3.0f, 3.0f), 1);

            Child(root, "Muzzle", card2, Mats["Muzzle"], new Vector3(99f, 0f, 0f),
                  Vector3.zero, Vector3.one * 13f, 5);
            Child(root, "Impact", card3, Mats["Impact"], new Vector3(-98f, 0f, 0f),
                  Vector3.zero, Vector3.one * 20f, 5);
            Child(root, "Halo", card3, Mats["Halo"], new Vector3(-95f, 0f, 0f),
                  Vector3.zero, Vector3.one * 30f, 0);

            AddLight(root, "LaserLight", new Vector3(-92f, 0f, 0f), new Color(1f, 0.62f, 0.32f), 6f, 40f);

            CreatePs(root, "Streaks", new PsCfg
            {
                mat = Mats["Spark"], rate = 90f, maxParticles = 300,
                lifetimeMin = 0.25f, lifetimeMax = 0.7f,
                sizeMin = 0.35f, sizeMax = 1.1f,
                shape = ParticleSystemShapeType.Box,
                shapeScale = new Vector3(180f, 3.5f, 3.5f),
                colorA = new Color(1f, 0.85f, 0.6f, 1f), colorB = new Color(1f, 0.45f, 0.2f, 1f),
                worldVel = new Vector3(-70f, 0f, 0f), useWorldVel = true,
                renderMode = ParticleSystemRenderMode.Stretch,
                velocityScale = 0.06f, lengthScale = 3.5f, sortingOrder = 6,
                sizeOverLife = Curve(0f, 1f, 1f, 0.05f)
            });

            CreatePs(root, "Embers", new PsCfg
            {
                mat = Mats["Ember"], rate = 55f, maxParticles = 260,
                lifetimeMin = 0.9f, lifetimeMax = 2.0f,
                sizeMin = 0.25f, sizeMax = 0.9f,
                gravity = 0.35f,
                shape = ParticleSystemShapeType.Box,
                shapeScale = new Vector3(180f, 7f, 7f),
                colorA = new Color(1f, 0.8f, 0.5f, 1f), colorB = new Color(1f, 0.4f, 0.15f, 1f),
                worldVel = new Vector3(-6f, 1.2f, 0f), useWorldVel = true,
                colorOverLife = Grad(new[] { new Color(1f, 0.75f, 0.4f), new Color(0.9f, 0.25f, 0.1f) },
                                     new[] { 0f, 1f },
                                     new[] { 1f, 0.9f, 0f }, new[] { 0f, 0.35f, 1f }),
                sizeOverLife = Curve(0f, 1f, 0.6f, 0.7f, 1f, 0.1f), sortingOrder = 7
            });

            CreatePs(root, "InkFleck", new PsCfg
            {
                mat = Mats["InkDot"], rate = 26f, maxParticles = 160,
                lifetimeMin = 0.5f, lifetimeMax = 1.3f,
                sizeMin = 0.12f, sizeMax = 0.45f,
                gravity = 0.6f,
                shape = ParticleSystemShapeType.Box,
                shapeScale = new Vector3(170f, 5f, 5f),
                colorA = new Color(1f, 1f, 1f, 0.9f), colorB = new Color(1f, 1f, 1f, 0.55f),
                worldVel = new Vector3(-14f, 2f, 0f), useWorldVel = true,
                renderMode = ParticleSystemRenderMode.Stretch,
                velocityScale = 0.04f, lengthScale = 2f, sortingOrder = 9
            });

            CreatePs(root, "SmokePuff", new PsCfg
            {
                mat = Mats["Smoke"], rate = 12f, maxParticles = 80,
                lifetimeMin = 1.0f, lifetimeMax = 2.2f,
                sizeMin = 2.5f, sizeMax = 6.5f, speedMin = 1.5f, speedMax = 5f,
                shape = ParticleSystemShapeType.Sphere, shapeRadius = 5f,
                emitterPos = new Vector3(-94f, 0f, 0f),
                colorA = new Color(1f, 1f, 1f, 0.5f), colorB = new Color(1f, 1f, 1f, 0.25f),
                sizeOverLife = Curve(0f, 0.35f, 1f, 1.6f), sortingOrder = 11,
                rotationSpeed = 0.4f
            });

            var clip = new AnimationClip();
            KeyScaleUniform(clip, "Muzzle", new[] { 0f, 0.18f, 0.42f, 0.7f },
                            new[] { 13f, 15.5f, 12.2f, 13f });
            KeyScaleUniform(clip, "Impact", new[] { 0f, 0.16f, 0.4f, 0.66f },
                            new[] { 20f, 24f, 17.5f, 20f });
            KeyScaleUniform(clip, "Halo", new[] { 0f, 0.34f, 0.8f },
                            new[] { 30f, 35f, 30f });
            KeySpin(clip, "Impact", 0f, 0f, 0.7f, 90f);
            BuildPulseAnimator("BossAttack1_HD_3D", "BossAttack1_HD_3D_Pulse", clip, root);

            SavePrefab(root, "BossAttack1_HD_3D");
            log.Add("攻击1 3D: 200x10x10，光束4层 + 炮口/爆点/光晕 + 4 组粒子 + 点光 + 脉冲动画");
        }

        // ================================================================== 攻击2：方形矩阵爆炸

        private static void BuildAttack2()
        {
            var root = Root("BossAttack2_HD_3D");
            var box = Meshes["Box30"];
            var card3 = Meshes["Card3"];
            var quad = Meshes["Quad"];

            Child(root, "MatrixShell", box, Mats["Matrix"], Vector3.zero, Vector3.zero,
                  Vector3.one, 3);
            Child(root, "Core", card3, Mats["ImpactCool"], Vector3.zero, Vector3.zero,
                  Vector3.one * 12f, 5);
            Child(root, "CoreHalo", card3, Mats["HaloCool"], Vector3.zero, Vector3.zero,
                  Vector3.one * 26f, 1);

            Child(root, "ShockRingH", quad, Mats["RingCool"], Vector3.zero,
                  new Vector3(90f, 0f, 0f), Vector3.one * 34f, 6);
            Child(root, "ShockRingV", quad, Mats["RingCool"], Vector3.zero,
                  Vector3.zero, Vector3.one * 30f, 6);

            AddLight(root, "BlastLight", Vector3.zero, new Color(0.45f, 0.8f, 1f), 8f, 45f);

            var iceCol = Grad(new[] { new Color(0.75f, 0.95f, 1f), new Color(0.3f, 0.6f, 1f) },
                              new[] { 0f, 1f },
                              new[] { 1f, 0.85f, 0f }, new[] { 0f, 0.5f, 1f });

            CreatePs(root, "Fragments", new PsCfg
            {
                mat = Mats["Cell"], rate = 70f, maxParticles = 300,
                lifetimeMin = 0.7f, lifetimeMax = 1.6f,
                sizeMin = 0.6f, sizeMax = 2.0f,
                speedMin = 12f, speedMax = 26f, gravity = 0.18f,
                shape = ParticleSystemShapeType.Sphere, shapeRadius = 6f,
                colorA = new Color(1f, 1f, 1f, 1f), colorB = new Color(0.7f, 0.9f, 1f, 1f),
                colorOverLife = iceCol,
                rotationSpeed = 2.2f, sortingOrder = 8
            });

            CreatePs(root, "Sparks", new PsCfg
            {
                mat = Mats["Spark"], rate = 80f, maxParticles = 260,
                lifetimeMin = 0.3f, lifetimeMax = 0.8f,
                sizeMin = 0.3f, sizeMax = 0.9f,
                speedMin = 18f, speedMax = 34f, gravity = 0.4f,
                shape = ParticleSystemShapeType.Sphere, shapeRadius = 8f,
                colorA = new Color(0.85f, 1f, 1f, 1f), colorB = new Color(0.4f, 0.75f, 1f, 1f),
                renderMode = ParticleSystemRenderMode.Stretch,
                velocityScale = 0.05f, lengthScale = 3f, sortingOrder = 9,
                sizeOverLife = Curve(0f, 1f, 1f, 0.05f)
            });

            CreatePs(root, "Embers", new PsCfg
            {
                mat = Mats["EmberCool"], rate = 60f, maxParticles = 240,
                lifetimeMin = 1.0f, lifetimeMax = 2.2f,
                sizeMin = 0.25f, sizeMax = 0.9f, gravity = -0.08f,
                shape = ParticleSystemShapeType.Sphere, shapeRadius = 10f,
                colorA = new Color(0.7f, 0.95f, 1f, 1f), colorB = new Color(0.25f, 0.55f, 1f, 1f),
                colorOverLife = iceCol, sizeOverLife = Curve(0f, 1f, 1f, 0.1f), sortingOrder = 7
            });

            CreatePs(root, "InkSmoke", new PsCfg
            {
                mat = Mats["Smoke"], rate = 14f, maxParticles = 90,
                lifetimeMin = 1.2f, lifetimeMax = 2.6f,
                sizeMin = 4f, sizeMax = 11f, speedMin = 2f, speedMax = 7f,
                shape = ParticleSystemShapeType.Sphere, shapeRadius = 8f,
                colorA = new Color(1f, 1f, 1f, 0.42f), colorB = new Color(1f, 1f, 1f, 0.2f),
                sizeOverLife = Curve(0f, 0.4f, 1f, 1.5f), sortingOrder = 12, rotationSpeed = 0.5f
            });

            var clip = new AnimationClip();
            KeyScaleUniform(clip, "MatrixShell", new[] { 0f, 0.22f, 0.6f, 1f },
                            new[] { 0.28f, 1.0f, 1.02f, 0.28f });
            KeyScaleUniform(clip, "Core", new[] { 0f, 0.5f, 1f }, new[] { 12f, 16f, 12f });
            KeyScaleUniform(clip, "CoreHalo", new[] { 0f, 0.5f, 1f }, new[] { 26f, 32f, 26f });
            KeyScaleUniform(clip, "ShockRingH", new[] { 0f, 0.55f, 1f }, new[] { 12f, 40f, 12f });
            KeyScaleUniform(clip, "ShockRingV", new[] { 0f, 0.5f, 1f }, new[] { 12f, 34f, 12f });
            KeySpin(clip, "ShockRingV", 0f, 0f, 1f, 120f);
            BuildPulseAnimator("BossAttack2_HD_3D", "BossAttack2_HD_3D_Pulse", clip, root);

            SavePrefab(root, "BossAttack2_HD_3D");
            log.Add("攻击2 3D: 30x30x30，矩阵方壳 + 核心 + 双冲击环 + 4 组粒子 + 点光 + 脉冲动画");
        }

        // ================================================================== 攻击3：金色激光横截面

        private static void BuildAttack3()
        {
            var root = Root("BossAttack3_HD_3D");
            var beam = Meshes["Beam50"];
            var card2 = Meshes["Card2"];

            // 金色系：同一套光束贴图靠染色变金
            Child(root, "BeamGlow", beam, Mats["BeamGlowGold"], Vector3.zero, Vector3.zero,
                  new Vector3(1f, 7.0f, 7.0f), 0);
            Child(root, "BeamEdge", beam, Mats["BeamEdge"], Vector3.zero, Vector3.zero,
                  new Vector3(1f, 3.8f, 3.8f), 4);
            Child(root, "BeamCore", beam, Mats["BeamCoreGold"], Vector3.zero, Vector3.zero,
                  new Vector3(1f, 3.4f, 3.4f), 2);
            Child(root, "BeamTear", beam, Mats["BeamTearGold"], Vector3.zero, Vector3.zero,
                  new Vector3(1f, 4.0f, 4.0f), 3);
            Child(root, "BeamHot", beam, Mats["BeamHotGold"], Vector3.zero, Vector3.zero,
                  new Vector3(1f, 1.5f, 1.5f), 1);

            Child(root, "Muzzle", card2, Mats["Muzzle"], new Vector3(23f, 0f, 0f),
                  Vector3.zero, Vector3.one * 6.5f, 5);
            Child(root, "CrossSection", card2, Mats["Cross"], new Vector3(-24f, 0f, 0f),
                  Vector3.zero, Vector3.one * 5f, 6);
            Child(root, "CrossHalo", card2, Mats["HaloGold"], new Vector3(-23f, 0f, 0f),
                  Vector3.zero, Vector3.one * 7f, 0);

            AddLight(root, "GoldLight", new Vector3(-22f, 0f, 0f), new Color(1f, 0.78f, 0.32f), 4f, 18f);

            var goldCol = Grad(new[] { new Color(1f, 0.9f, 0.6f), new Color(1f, 0.6f, 0.15f) },
                               new[] { 0f, 1f },
                               new[] { 1f, 0.8f, 0f }, new[] { 0f, 0.45f, 1f });

            CreatePs(root, "Crackle", new PsCfg
            {
                mat = Mats["Spark"], rate = 70f, maxParticles = 220,
                lifetimeMin = 0.2f, lifetimeMax = 0.6f,
                sizeMin = 0.18f, sizeMax = 0.7f,
                shape = ParticleSystemShapeType.Box,
                shapeScale = new Vector3(44f, 2.2f, 2.2f),
                colorA = new Color(1f, 0.92f, 0.65f, 1f), colorB = new Color(1f, 0.55f, 0.12f, 1f),
                worldVel = new Vector3(-26f, 0f, 0f), useWorldVel = true,
                renderMode = ParticleSystemRenderMode.Stretch,
                velocityScale = 0.05f, lengthScale = 3f, sortingOrder = 6,
                sizeOverLife = Curve(0f, 1f, 1f, 0.05f)
            });

            CreatePs(root, "Embers", new PsCfg
            {
                mat = Mats["Ember"], rate = 45f, maxParticles = 180,
                lifetimeMin = 0.6f, lifetimeMax = 1.6f,
                sizeMin = 0.15f, sizeMax = 0.55f, gravity = 0.25f,
                shape = ParticleSystemShapeType.Box,
                shapeScale = new Vector3(46f, 3f, 3f),
                colorA = new Color(1f, 0.85f, 0.5f, 1f), colorB = new Color(1f, 0.5f, 0.1f, 1f),
                worldVel = new Vector3(-4f, 0.8f, 0f), useWorldVel = true,
                colorOverLife = goldCol, sizeOverLife = Curve(0f, 1f, 1f, 0.1f), sortingOrder = 7
            });

            CreatePs(root, "InkFleck", new PsCfg
            {
                mat = Mats["InkDot"], rate = 18f, maxParticles = 90,
                lifetimeMin = 0.4f, lifetimeMax = 1.0f,
                sizeMin = 0.1f, sizeMax = 0.35f, gravity = 0.5f,
                shape = ParticleSystemShapeType.Box,
                shapeScale = new Vector3(42f, 2.5f, 2.5f),
                colorA = new Color(1f, 1f, 1f, 0.8f), colorB = new Color(1f, 1f, 1f, 0.4f),
                worldVel = new Vector3(-9f, 1.5f, 0f), useWorldVel = true, sortingOrder = 9
            });

            var clip = new AnimationClip();
            KeyScaleUniform(clip, "Muzzle", new[] { 0f, 0.2f, 0.5f, 0.8f },
                            new[] { 6.5f, 7.6f, 6.0f, 6.5f });
            KeyScaleUniform(clip, "CrossSection", new[] { 0f, 0.3f, 0.62f, 0.9f },
                            new[] { 5f, 5.5f, 4.7f, 5f });
            KeySpin(clip, "CrossSection", 0f, 0f, 1f, 30f);
            BuildPulseAnimator("BossAttack3_HD_3D", "BossAttack3_HD_3D_Pulse", clip, root);

            SavePrefab(root, "BossAttack3_HD_3D");
            log.Add("攻击3 3D: 5x5x50，光束4层 + 炮口/横截面 + 3 组粒子 + 点光 + 脉冲动画");
        }

        // ================================================================== 收尾

        private static void SavePrefab(GameObject root, string name)
        {
            var path = PrefabDir + "/" + name + ".prefab";
            AssetDatabase.DeleteAsset(path);
            var prefab = PrefabUtility.SaveAsPrefabAsset(root, path);
            Object.DestroyImmediate(root);
            if (prefab == null)
            {
                log.Add("  [错误] prefab 保存失败: " + path);
                return;
            }
            int meshes = prefab.GetComponentsInChildren<MeshRenderer>(true).Length;
            var psAll = prefab.GetComponentsInChildren<ParticleSystem>(true);
            int maxP = 0;
            foreach (var p in psAll)
            {
                maxP += p.main.maxParticles;
            }
            log.Add(string.Format("  -> {0}: MeshRenderer {1} 个, ParticleSystem {2} 个, 粒子上限合计 {3}",
                name, meshes, psAll.Length, maxP));
        }

        private static void AssignConfig()
        {
            const string cfgPath = "Assets/Resources/BossVfxConfig.asset";
            var cfg = AssetDatabase.LoadAssetAtPath<BossVfxConfig>(cfgPath);
            if (cfg == null)
            {
                log.Add("[警告] 找不到 " + cfgPath);
                return;
            }
            cfg.attack1Vfx3D = Load("BossAttack1_HD_3D");
            cfg.attack2Vfx3D = Load("BossAttack2_HD_3D");
            cfg.attack3Vfx3D = Load("BossAttack3_HD_3D");
            EditorUtility.SetDirty(cfg);
            AssetDatabase.SaveAssets();
            log.Add("BossVfxConfig: 三个 3D 槽位 -> 手绘版");
        }

        private static GameObject Load(string name)
        {
            var p = PrefabDir + "/" + name + ".prefab";
            var go = AssetDatabase.LoadAssetAtPath<GameObject>(p);
            if (go == null)
            {
                log.Add("[警告] 缺 prefab " + p);
            }
            return go;
        }

        // ================================================================== 渲染检查

        /// <summary>
        /// 把三套 3D prefab 放进一个"预览附加场景"里真渲染成 PNG，用来肉眼看质量。
        /// 用附加场景 + 关闭后丢弃，不碰当前正在编辑的场景。
        /// </summary>
        [MenuItem("Tools/Boss手绘特效渲染检查图 (3D)")]
        public static void RenderCheckFromMenu()
        {
            Debug.Log("[HandDrawnBossVfx3D] 渲染检查\n" + RenderCheck());
        }

        public static string RenderCheck()
        {
            var sb = new StringBuilder();
            var outDir = Path.GetFullPath(Path.Combine(Application.dataPath, "../Tools/VfxGen/previews"));
            Directory.CreateDirectory(outDir);

            // 用"临时相机 + 专用 Layer 剔除"渲染：把实例临时放到第 31 层，相机只渲染这一层，
            // 场景里其它东西全部被剔掉。比 PreviewRenderUtility 稳，也比新场景安全。
            const int PreviewLayer = 31;
            var camGo = new GameObject("~HD_VFX_PreviewCam");
            var cam = camGo.AddComponent<Camera>();
            var spawned = new List<GameObject>();
            bool oldFog = RenderSettings.fog;
            try
            {
                RenderSettings.fog = false;
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = new Color(0.035f, 0.04f, 0.055f, 1f);
                cam.cullingMask = 1 << PreviewLayer;
                cam.fieldOfView = 42f;
                cam.nearClipPlane = 0.1f;
                cam.farClipPlane = 3000f;
                cam.allowHDR = true;
                cam.allowMSAA = true;

                string[] names = { "BossAttack1_HD_3D", "BossAttack2_HD_3D", "BossAttack3_HD_3D" };
                Vector3[] camPos =
                {
                    new Vector3(48f, 62f, -196f),
                    new Vector3(46f, 30f, -56f),
                    new Vector3(34f, 20f, -42f)
                };
                int[] ws = { 1600, 620, 900 };
                int[] hs = { 620, 720, 720 };
                float[] fov = { 42f, 42f, 42f };

                for (int i = 0; i < names.Length; i++)
                {
                    var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabDir + "/" + names[i] + ".prefab");
                    if (prefab == null)
                    {
                        sb.AppendLine("缺 prefab " + names[i]);
                        continue;
                    }

                    var inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
                    spawned.Add(inst);
                    foreach (var t in inst.GetComponentsInChildren<Transform>(true))
                    {
                        t.gameObject.layer = PreviewLayer;
                    }

                    // 编辑模式粒子不会自己跑，手动推进到稳态
                    foreach (var ps in inst.GetComponentsInChildren<ParticleSystem>(true))
                    {
                        ps.Clear(true);
                        ps.Simulate(1.7f, true, true);
                        ps.Play();
                    }

                    cam.fieldOfView = fov[i];
                    camGo.transform.position = camPos[i];
                    camGo.transform.LookAt(Vector3.zero);

                    var w = ws[i];
                    var h = hs[i];
                    var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
                    cam.targetTexture = rt;
                    cam.Render();
                    RenderTexture.active = rt;
                    var tex = new Texture2D(w, h, TextureFormat.RGB24, false, false);
                    tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
                    tex.Apply();
                    RenderTexture.active = null;
                    cam.targetTexture = null;

                    var fp = Path.Combine(outDir, "3d_check_A" + (i + 1) + ".png");
                    File.WriteAllBytes(fp, tex.EncodeToPNG());
                    sb.AppendLine("渲染: " + fp + "  (" + w + "x" + h + ")");

                    Object.DestroyImmediate(tex);
                    rt.Release();
                    Object.DestroyImmediate(rt);

                    // 每张图渲染完立刻清掉实例，否则后面的图会把前面几套一起渲染进来
                    spawned.Remove(inst);
                    Object.DestroyImmediate(inst);
                }
            }
            finally
            {
                foreach (var go in spawned)
                {
                    if (go != null)
                    {
                        Object.DestroyImmediate(go);
                    }
                }
                if (camGo != null)
                {
                    Object.DestroyImmediate(camGo);
                }
                RenderSettings.fog = oldFog;
            }
            return sb.ToString();
        }

        private static void EnsureFolder(string folder)
        {
            if (AssetDatabase.IsValidFolder(folder))
            {
                return;
            }
            var parent = Path.GetDirectoryName(folder).Replace('\\', '/');
            var leaf = Path.GetFileName(folder);
            if (!AssetDatabase.IsValidFolder(parent))
            {
                EnsureFolder(parent);
            }
            AssetDatabase.CreateFolder(parent, leaf);
        }
    }
}
