using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace DualWorldCorridor.EditorTools
{
    /// <summary>
    /// Boss 三阶段护盾特效构建器（手绘 2D 序列帧 + 手绘 3D 球壳/粒子）。
    ///
    /// 契约（BossProtectConfig / Boss.RefreshProtect）：
    ///   三阶段 = 血量 3 绿 / 2 黄 / 1 红；
    ///   护盾直径 20 单位，prefab 以原点为球心；
    ///   实例化后代码设 localPosition=(0, heightOffset, 0)、localScale=scale(=1)。
    ///
    /// 2D：512x512 @ PPU 25.6 = 20 单位，8 帧 @ 12fps 循环，SortingOrder 10（沿用原版）
    /// 3D：直径 20 的球壳（六边形格栅 / 斜格网 / Fresnel 边缘光）+ 核心辉光 + 光尘粒子 + 点光
    ///
    /// 菜单：Tools/Boss手绘护盾特效一键构建
    /// </summary>
    public static class HandDrawnBossShieldBuilder
    {
        private const string RootDir = "Assets/Art/Boss/BossProtect_HandDrawn";
        private const string SpriteDir = RootDir + "/2D";
        private const string TexDir = RootDir + "/3D/Textures";
        private const string MatDir = RootDir + "/3D/Materials";
        private const string MeshDir = RootDir + "/3D/Meshes";
        private const string ClipDir = RootDir + "/Clips";
        private const string PrefabDir = RootDir + "/Prefabs";
        private const string ShaderName = "DualWorld/VFX/HandDrawn";

        private const int Frames2D = 8;
        private const int Fps2D = 12;
        private const float Ppu2D = 25.6f;   // 512 / 25.6 = 20 单位
        private const int SortingOrder2D = 10;
        private const float Diameter = 20f;

        private const float SRC_ALPHA = 5f;
        private const float ONE = 1f;

        private static readonly List<string> log = new List<string>();
        private static readonly Dictionary<string, Material> Mats = new Dictionary<string, Material>();

        private class Stage
        {
            public string Key;      // Green
            public string Health;   // 血量3
            public Color Body;
            public Color Hot;
            public Color Rim;
        }

        private static readonly Stage[] Stages =
        {
            // 色相要够饱和：三层球壳加法叠加会把颜色推向白，tint 偏淡就会变成薄荷色/奶黄色
            new Stage { Key = "Green",  Health = "血量3",
                        Body = new Color(0.12f, 0.72f, 0.26f), Hot = new Color(0.75f, 1.0f, 0.84f),
                        Rim = new Color(0.55f, 1.25f, 0.75f) },
            new Stage { Key = "Yellow", Health = "血量2",
                        Body = new Color(0.95f, 0.68f, 0.08f), Hot = new Color(1.0f, 0.92f, 0.66f),
                        Rim = new Color(1.35f, 1.05f, 0.45f) },
            new Stage { Key = "Red",    Health = "血量1",
                        Body = new Color(0.85f, 0.16f, 0.08f), Hot = new Color(1.0f, 0.71f, 0.58f),
                        Rim = new Color(1.45f, 0.62f, 0.42f) },
        };

        [MenuItem("Tools/Boss手绘护盾特效一键构建 (2D序列帧+3D球壳)")]
        public static void RunFromMenu()
        {
            Debug.Log("[HandDrawnBossShield] 完成\n" + BuildAll());
        }

        public static string BuildAll()
        {
            log.Clear();
            EnsureFolder(MatDir);
            EnsureFolder(MeshDir);
            EnsureFolder(ClipDir);
            EnsureFolder(PrefabDir);

            ConfigureSpriteImporters();
            Configure3DTextureImporters();
            CreateMaterials();
            var sphere = CreateSphereMesh();

            foreach (var st in Stages)
            {
                Build2D(st);
                Build3D(st, sphere);
            }

            AssignConfig();
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            return string.Join("\n", log.ToArray());
        }

        // ============================================================== 导入设置

        private static void ConfigureSpriteImporters()
        {
            int n = 0;
            foreach (var st in Stages)
            {
                var dir = SpriteDir + "/" + st.Key;
                if (!AssetDatabase.IsValidFolder(dir))
                {
                    log.Add("  [警告] 缺序列帧目录 " + dir);
                    continue;
                }
                foreach (var guid in AssetDatabase.FindAssets("t:Texture2D", new[] { dir }))
                {
                    var path = AssetDatabase.GUIDToAssetPath(guid);
                    var imp = AssetImporter.GetAtPath(path) as TextureImporter;
                    if (imp == null) continue;
                    imp.textureType = TextureImporterType.Sprite;
                    imp.spriteImportMode = SpriteImportMode.Single;
                    imp.filterMode = FilterMode.Bilinear;
                    imp.mipmapEnabled = false;
                    imp.alphaIsTransparency = true;
                    imp.wrapMode = TextureWrapMode.Clamp;
                    imp.npotScale = TextureImporterNPOTScale.None;
                    imp.maxTextureSize = 2048;
                    imp.textureCompression = TextureImporterCompression.Uncompressed;
                    imp.sRGBTexture = true;
                    var ts = new TextureImporterSettings();
                    imp.ReadTextureSettings(ts);
                    ts.spriteAlignment = (int)SpriteAlignment.Center;
                    ts.spritePixelsPerUnit = Ppu2D;
                    ts.spriteMeshType = SpriteMeshType.FullRect;
                    imp.SetTextureSettings(ts);
                    imp.SaveAndReimport();
                    n++;
                }
            }
            log.Add("2D 护盾贴图: " + n + " 张 -> Sprite, PPU " + Ppu2D + "（直径 " + Diameter + " 单位）");
        }

        private static void Configure3DTextureImporters()
        {
            string[] tiling = { "T_HD_ShieldHex", "T_HD_ShieldLattice" };
            int n = 0;
            foreach (var guid in AssetDatabase.FindAssets("t:Texture2D", new[] { TexDir }))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                var imp = AssetImporter.GetAtPath(path) as TextureImporter;
                if (imp == null) continue;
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
                imp.mipmapEnabled = true;
                imp.SaveAndReimport();
                n++;
            }
            log.Add("3D 护盾贴图: " + n + " 张（格栅类 Repeat+mipmap，柔光类 Clamp）");
        }

        // ============================================================== 材质

        private static Material Mat(string name, string tex, Color tint, Vector2 tiling,
                                    float intensity, Color rimColor, float rimIntensity,
                                    float rimAlpha, float rimPower, float baseAlpha)
        {
            var path = MatDir + "/" + name + ".mat";
            var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(TexDir + "/" + tex + ".png");
            var sh = Shader.Find(ShaderName);
            if (sh == null)
            {
                log.Add("  [错误] 找不到 shader " + ShaderName);
                return null;
            }
            var m = new Material(sh);
            m.name = name;
            if (texture != null) m.SetTexture("_BaseMap", texture);
            m.SetTextureScale("_BaseMap", tiling);
            var col = tint;
            col.a = baseAlpha;
            m.SetColor("_Color", col);
            m.SetVector("_Scroll", Vector4.zero);
            m.SetFloat("_Intensity", intensity);
            m.SetFloat("_AlphaPow", 1f);
            m.SetColor("_RimColor", rimColor);
            m.SetFloat("_RimIntensity", rimIntensity);
            m.SetFloat("_RimAlpha", rimAlpha);
            m.SetFloat("_RimPower", rimPower);
            m.SetFloat("_SrcBlend", SRC_ALPHA);
            m.SetFloat("_DstBlend", ONE);       // 护盾整体走加法发光
            m.renderQueue = 3000;
            m.SetOverrideTag("RenderType", "Transparent");

            AssetDatabase.DeleteAsset(path);
            AssetDatabase.CreateAsset(m, path);
            return m;
        }

        private static void CreateMaterials()
        {
            Mats.Clear();
            foreach (var st in Stages)
            {
                // 六边形主体：球壳上的手绘格栅（球体前后两面都会被画到，透明度要压低）
                Mats["Hex_" + st.Key] = Mat("M_HD_ShieldHex_" + st.Key, "T_HD_ShieldHex",
                    st.Body, new Vector2(3f, 2f), 0.75f, Color.black, 0f, 0f, 3f, 0.26f);
                // 斜格网：叠一层的细网
                Mats["Lattice_" + st.Key] = Mat("M_HD_ShieldLattice_" + st.Key, "T_HD_ShieldLattice",
                    st.Body, new Vector2(2f, 1f), 0.70f, Color.black, 0f, 0f, 3f, 0.18f);
                // 边缘光：几乎透明的球壳，靠 Fresnel 出"泡"的轮廓
                Mats["Rim_" + st.Key] = Mat("M_HD_ShieldRim_" + st.Key, "T_HD_ShieldSoft",
                    st.Body, new Vector2(1f, 1f), 0.55f, st.Rim, 1.6f, 0.55f, 2.4f, 0.03f);
                // 核心辉光
                Mats["Core_" + st.Key] = Mat("M_HD_ShieldCore_" + st.Key, "T_HD_ShieldSoft",
                    st.Hot, new Vector2(1f, 1f), 0.90f, Color.black, 0f, 0f, 3f, 0.12f);
                // 光尘
                Mats["Mote_" + st.Key] = Mat("M_HD_ShieldMote_" + st.Key, "T_HD_ShieldMote",
                    st.Hot, new Vector2(1f, 1f), 1.3f, Color.black, 0f, 0f, 3f, 1f);
            }
            log.Add("材质: " + Mats.Count + " 个（六边形 / 斜网 / Fresnel 边缘光 / 核心 / 光尘 × 3 色）");
        }

        // ============================================================== 网格

        /// <summary>UV 球：直径 20（半径 10），法线正确（Fresnel 要用）。</summary>
        private static Mesh CreateSphereMesh()
        {
            var path = MeshDir + "/SM_HD_ShieldSphere.asset";
            AssetDatabase.DeleteAsset(path);

            const int rings = 24;
            const int segs = 40;
            float radius = Diameter * 0.5f;

            var verts = new List<Vector3>();
            var normals = new List<Vector3>();
            var uvs = new List<Vector2>();
            var cols = new List<Color>();
            var tris = new List<int>();

            for (int y = 0; y <= rings; y++)
            {
                float v = (float)y / rings;
                float phi = v * Mathf.PI;
                for (int x = 0; x <= segs; x++)
                {
                    float u = (float)x / segs;
                    float theta = u * Mathf.PI * 2f;
                    var n = new Vector3(Mathf.Sin(phi) * Mathf.Cos(theta),
                                        Mathf.Cos(phi),
                                        Mathf.Sin(phi) * Mathf.Sin(theta));
                    verts.Add(n * radius);
                    normals.Add(n);
                    uvs.Add(new Vector2(u, 1f - v));
                    cols.Add(Color.white);
                }
            }
            int row = segs + 1;
            for (int y = 0; y < rings; y++)
            {
                for (int x = 0; x < segs; x++)
                {
                    int i0 = y * row + x;
                    int i1 = i0 + 1;
                    int i2 = i0 + row;
                    int i3 = i2 + 1;
                    tris.Add(i0); tris.Add(i2); tris.Add(i1);
                    tris.Add(i1); tris.Add(i2); tris.Add(i3);
                }
            }

            var mesh = new Mesh();
            mesh.name = "SM_HD_ShieldSphere";
            mesh.SetVertices(verts);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, uvs);
            mesh.SetColors(cols);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            AssetDatabase.CreateAsset(mesh, path);
            return AssetDatabase.LoadAssetAtPath<Mesh>(path);
        }

        // ============================================================== 2D

        private static void Build2D(Stage st)
        {
            var frames = new List<Sprite>();
            for (int i = 0; i < Frames2D; i++)
            {
                var p = string.Format("{0}/{1}/{1}_HD_{2:D2}.png", SpriteDir, st.Key, i);
                var sp = AssetDatabase.LoadAssetAtPath<Sprite>(p);
                if (sp == null)
                {
                    log.Add("  [警告] 缺帧 " + p);
                    return;
                }
                frames.Add(sp);
            }

            // clip
            var clipPath = string.Format("{0}/BossProtect_{1}_HD_2D_Clip.anim", ClipDir, st.Key);
            AssetDatabase.DeleteAsset(clipPath);
            var clip = new AnimationClip();
            clip.frameRate = Fps2D;
            clip.name = "BossProtect_" + st.Key + "_HD_2D_Clip";
            var binding = new EditorCurveBinding
            {
                type = typeof(SpriteRenderer),
                path = string.Empty,
                propertyName = "m_Sprite"
            };
            var keys = new ObjectReferenceKeyframe[frames.Count];
            for (int i = 0; i < frames.Count; i++)
            {
                keys[i] = new ObjectReferenceKeyframe { time = (float)i / Fps2D, value = frames[i] };
            }
            AnimationUtility.SetObjectReferenceCurve(clip, binding, keys);
            var cs = AnimationUtility.GetAnimationClipSettings(clip);
            cs.loopTime = true;
            AnimationUtility.SetAnimationClipSettings(clip, cs);
            clip.wrapMode = WrapMode.Loop;
            AssetDatabase.CreateAsset(clip, clipPath);

            // controller
            var ctrlPath = string.Format("{0}/BossProtect_{1}_HD_2D.controller", ClipDir, st.Key);
            AssetDatabase.DeleteAsset(ctrlPath);
            var ctrl = AnimatorController.CreateAnimatorControllerAtPath(ctrlPath);
            var sm = ctrl.layers[0].stateMachine;
            var state = sm.AddState("Protect_" + st.Key);
            state.motion = AssetDatabase.LoadAssetAtPath<AnimationClip>(clipPath);
            sm.defaultState = state;

            // prefab：根节点空 + 子物体挂 SpriteRenderer/Animator
            var prefabPath = string.Format("{0}/BossProtect_{1}_HD_2D.prefab", PrefabDir, st.Key);
            AssetDatabase.DeleteAsset(prefabPath);
            var go = new GameObject("BossProtect_" + st.Key + "_HD_2D");
            var spriteGo = new GameObject("Sprite");
            spriteGo.transform.SetParent(go.transform, false);
            var sr = spriteGo.AddComponent<SpriteRenderer>();
            sr.sprite = frames[0];
            sr.sortingOrder = SortingOrder2D;
            var anim = spriteGo.AddComponent<Animator>();
            anim.runtimeAnimatorController = ctrl;
            anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            anim.applyRootMotion = false;
            PrefabUtility.SaveAsPrefabAsset(go, prefabPath);
            Object.DestroyImmediate(go);

            log.Add(string.Format("  {0}({1}) 2D: {2} 帧 @ {3}fps，{4:0.##}x{5:0.##} 单位，SortingOrder {6}",
                st.Key, st.Health, frames.Count, Fps2D,
                frames[0].bounds.size.x, frames[0].bounds.size.y, SortingOrder2D));
        }

        // ============================================================== 3D

        private static void Build3D(Stage st, Mesh sphere)
        {
            var root = new GameObject("BossProtect_" + st.Key + "_HD_3D");

            // 三层球壳
            AddRenderer(root, "Shell_Hex", sphere, Mats["Hex_" + st.Key], 1.0f, 1);
            AddRenderer(root, "Shell_Lattice", sphere, Mats["Lattice_" + st.Key], 0.985f, 2);
            AddRenderer(root, "Shell_Rim", sphere, Mats["Rim_" + st.Key], 1.02f, 3);

            // 核心辉光：交叉卡片
            var core = new GameObject("Core");
            core.transform.SetParent(root.transform, false);
            var mf = core.AddComponent<MeshFilter>();
            mf.sharedMesh = CreateCoreCardMesh();
            var mr = core.AddComponent<MeshRenderer>();
            mr.sharedMaterial = Mats["Core_" + st.Key];
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            mr.sortingOrder = 0;
            core.transform.localScale = Vector3.one * (Diameter * 0.55f);

            // 光尘
            var moteGo = new GameObject("Motes");
            moteGo.transform.SetParent(root.transform, false);
            var ps = moteGo.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.duration = 3f;
            main.loop = true;
            main.prewarm = true;
            main.playOnAwake = true;
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            main.startLifetime = new ParticleSystem.MinMaxCurve(1.2f, 2.6f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.3f, 1.2f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.25f, 0.8f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, 6.2831f);
            main.startColor = new ParticleSystem.MinMaxGradient(st.Hot, st.Body);
            main.gravityModifier = -0.02f;
            main.maxParticles = 160;
            var em = ps.emission; em.enabled = true; em.rateOverTime = 34f;
            var shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = Diameter * 0.58f;
            shape.radiusThickness = 0.15f;
            var sol = ps.sizeOverLifetime;
            sol.enabled = true;
            sol.size = new ParticleSystem.MinMaxCurve(1f, Curve(0f, 0.2f, 0.3f, 1f, 1f, 0f));
            var vol = ps.velocityOverLifetime;
            vol.enabled = true;
            vol.space = ParticleSystemSimulationSpace.Local;
            vol.orbitalY = new ParticleSystem.MinMaxCurve(0.12f);
            vol.radial = new ParticleSystem.MinMaxCurve(0.15f);
            var psr = moteGo.GetComponent<ParticleSystemRenderer>();
            psr.sharedMaterial = Mats["Mote_" + st.Key];
            psr.renderMode = ParticleSystemRenderMode.Billboard;
            psr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            psr.receiveShadows = false;
            psr.sortingOrder = 5;

            // 点光
            var lightGo = new GameObject("ProtectLight");
            lightGo.transform.SetParent(root.transform, false);
            var l = lightGo.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = new Color(st.Body.r, st.Body.g, st.Body.b, 1f);
            l.intensity = 4.5f;
            l.range = 26f;
            l.shadows = LightShadows.None;

            // 动画：两层球壳反向自转 + 边缘光脉冲
            var clip = new AnimationClip();
            KeySpinY(clip, "Shell_Hex", 0f, 0f, 8f, 360f);
            KeySpinY(clip, "Shell_Lattice", 0f, 0f, 8f, -240f);
            KeyScaleUniform(clip, "Shell_Rim", new[] { 0f, 1.6f, 3.2f },
                            new[] { 1.02f, 1.045f, 1.02f });
            KeyScaleUniform(clip, "Core", new[] { 0f, 1.6f, 3.2f },
                            new[] { Diameter * 0.55f, Diameter * 0.60f, Diameter * 0.55f });
            BuildAnimator(st, clip, root);

            var prefabPath = string.Format("{0}/BossProtect_{1}_HD_3D.prefab", PrefabDir, st.Key);
            AssetDatabase.DeleteAsset(prefabPath);
            var prefab = PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
            Object.DestroyImmediate(root);
            int shell = prefab != null ? prefab.GetComponentsInChildren<MeshRenderer>(true).Length : 0;
            log.Add(string.Format("  {0}({1}) 3D: 直径 {2} 球壳 {3} 层 + 核心 + 光尘 + 点光",
                st.Key, st.Health, Diameter, shell));
        }

        private static Mesh CreateCoreCardMesh()
        {
            var path = MeshDir + "/SM_HD_ShieldCoreCard.asset";
            AssetDatabase.DeleteAsset(path);
            var verts = new List<Vector3>();
            var uvs = new List<Vector2>();
            var cols = new List<Color>();
            var tris = new List<int>();
            float h = 0.5f;
            // 三片正交卡片
            AddQuad(verts, uvs, cols, tris, new Vector3(-h, -h, 0), new Vector3(h, -h, 0),
                    new Vector3(h, h, 0), new Vector3(-h, h, 0));
            AddQuad(verts, uvs, cols, tris, new Vector3(-h, 0, -h), new Vector3(h, 0, -h),
                    new Vector3(h, 0, h), new Vector3(-h, 0, h));
            AddQuad(verts, uvs, cols, tris, new Vector3(0, -h, -h), new Vector3(0, -h, h),
                    new Vector3(0, h, h), new Vector3(0, h, -h));
            var m = new Mesh();
            m.SetVertices(verts); m.SetUVs(0, uvs); m.SetColors(cols);
            m.SetTriangles(tris, 0); m.RecalculateNormals(); m.RecalculateBounds();
            m.name = "SM_HD_ShieldCoreCard";
            AssetDatabase.CreateAsset(m, path);
            return AssetDatabase.LoadAssetAtPath<Mesh>(path);
        }

        private static void AddQuad(List<Vector3> v, List<Vector2> uv, List<Color> c, List<int> t,
                                    Vector3 a, Vector3 b, Vector3 cc, Vector3 d)
        {
            int i0 = v.Count;
            v.Add(a); v.Add(b); v.Add(cc); v.Add(d);
            uv.Add(new Vector2(0, 0)); uv.Add(new Vector2(1, 0));
            uv.Add(new Vector2(1, 1)); uv.Add(new Vector2(0, 1));
            for (int i = 0; i < 4; i++) c.Add(Color.white);
            t.Add(i0); t.Add(i0 + 1); t.Add(i0 + 2);
            t.Add(i0); t.Add(i0 + 2); t.Add(i0 + 3);
        }

        private static void AddRenderer(GameObject parent, string name, Mesh mesh, Material mat,
                                        float scale, int sortOrder)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent.transform, false);
            go.transform.localScale = Vector3.one * scale;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            mr.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
            mr.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
            mr.sortingOrder = sortOrder;
        }

        // ============================================================== 动画

        private static AnimationCurve Curve(params float[] pairs)
        {
            var c = new AnimationCurve();
            for (int i = 0; i + 1 < pairs.Length; i += 2) c.AddKey(pairs[i], pairs[i + 1]);
            return c;
        }

        private static void KeySpinY(AnimationClip clip, string path, float t0, float a0, float t1, float a1)
        {
            var b = new EditorCurveBinding
            {
                type = typeof(Transform),
                path = path,
                propertyName = "localEulerAnglesRaw.y"
            };
            var curve = new AnimationCurve();
            curve.AddKey(t0, a0);
            curve.AddKey(t1, a1);
            AnimationUtility.SetEditorCurve(clip, b, curve);
        }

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
                for (int i = 0; i < times.Length; i++) curve.AddKey(times[i], values[i]);
                AnimationUtility.SetEditorCurve(clip, b, curve);
            }
        }

        private static void BuildAnimator(Stage st, AnimationClip clip, GameObject root)
        {
            var clipPath = string.Format("{0}/BossProtect_{1}_HD_3D_Idle.anim", ClipDir, st.Key);
            var ctrlPath = string.Format("{0}/BossProtect_{1}_HD_3D.controller", ClipDir, st.Key);
            AssetDatabase.DeleteAsset(clipPath);
            AssetDatabase.DeleteAsset(ctrlPath);

            clip.name = "BossProtect_" + st.Key + "_HD_3D_Idle";
            var s = AnimationUtility.GetAnimationClipSettings(clip);
            s.loopTime = true;
            AnimationUtility.SetAnimationClipSettings(clip, s);
            clip.wrapMode = WrapMode.Loop;
            AssetDatabase.CreateAsset(clip, clipPath);

            var ctrl = AnimatorController.CreateAnimatorControllerAtPath(ctrlPath);
            var sm = ctrl.layers[0].stateMachine;
            var state = sm.AddState("Idle_" + st.Key);
            state.motion = AssetDatabase.LoadAssetAtPath<AnimationClip>(clipPath);
            sm.defaultState = state;

            var anim = root.AddComponent<Animator>();
            anim.runtimeAnimatorController = ctrl;
            anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            anim.applyRootMotion = false;
        }

        // ============================================================== 配置与校验

        private static void AssignConfig()
        {
            const string cfgPath = "Assets/Resources/BossProtectConfig.asset";
            var cfg = AssetDatabase.LoadAssetAtPath<BossProtectConfig>(cfgPath);
            if (cfg == null)
            {
                log.Add("[警告] 找不到 " + cfgPath);
                return;
            }
            cfg.green3D = Load("BossProtect_Green_HD_3D");
            cfg.green2D = Load("BossProtect_Green_HD_2D");
            cfg.yellow3D = Load("BossProtect_Yellow_HD_3D");
            cfg.yellow2D = Load("BossProtect_Yellow_HD_2D");
            cfg.red3D = Load("BossProtect_Red_HD_3D");
            cfg.red2D = Load("BossProtect_Red_HD_2D");
            EditorUtility.SetDirty(cfg);
            AssetDatabase.SaveAssets();
            log.Add("BossProtectConfig: 6 个槽位 -> 手绘版（绿/黄/红 × 2D/3D）");
        }

        private static GameObject Load(string name)
        {
            var p = PrefabDir + "/" + name + ".prefab";
            var go = AssetDatabase.LoadAssetAtPath<GameObject>(p);
            if (go == null) log.Add("[警告] 缺 prefab " + p);
            return go;
        }

        private static void EnsureFolder(string folder)
        {
            if (AssetDatabase.IsValidFolder(folder)) return;
            var parent = Path.GetDirectoryName(folder).Replace('\\', '/');
            var leaf = Path.GetFileName(folder);
            if (!AssetDatabase.IsValidFolder(parent)) EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, leaf);
        }

        // ============================================================== 渲染检查

        [MenuItem("Tools/Boss手绘护盾渲染检查图")]
        public static void RenderCheckFromMenu()
        {
            Debug.Log("[HandDrawnBossShield] 渲染检查\n" + RenderCheck());
        }

        /// <summary>
        /// 临时相机 + 专用 Layer 剔除，把三阶段 3D 护盾真渲染成 PNG，不碰当前场景。
        /// 每渲完一套立刻销毁实例，避免互相串进画面。
        /// </summary>
        public static string RenderCheck()
        {
            var sb = new StringBuilder();
            var outDir = Path.GetFullPath(Path.Combine(Application.dataPath, "../Tools/VfxGen/previews"));
            Directory.CreateDirectory(outDir);

            const int PreviewLayer = 31;
            var camGo = new GameObject("~HD_Shield_PreviewCam");
            var cam = camGo.AddComponent<Camera>();
            GameObject inst = null;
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

                for (int i = 0; i < Stages.Length; i++)
                {
                    var name = "BossProtect_" + Stages[i].Key + "_HD_3D";
                    var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabDir + "/" + name + ".prefab");
                    if (prefab == null) { sb.AppendLine("缺 prefab " + name); continue; }

                    inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
                    foreach (var t in inst.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = PreviewLayer;
                    foreach (var ps in inst.GetComponentsInChildren<ParticleSystem>(true))
                    {
                        ps.Clear(true);
                        ps.Simulate(2.2f, true, true);
                        ps.Play();
                    }

                    camGo.transform.position = new Vector3(3f, 5f, -34f);
                    camGo.transform.LookAt(Vector3.zero);

                    const int W = 620, H = 720;
                    var rt = new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
                    cam.targetTexture = rt;
                    cam.Render();
                    RenderTexture.active = rt;
                    var tex = new Texture2D(W, H, TextureFormat.RGB24, false, false);
                    tex.ReadPixels(new Rect(0, 0, W, H), 0, 0);
                    tex.Apply();
                    RenderTexture.active = null;
                    cam.targetTexture = null;

                    var fp = Path.Combine(outDir, "shield_check_" + Stages[i].Key + ".png");
                    File.WriteAllBytes(fp, tex.EncodeToPNG());
                    sb.AppendLine("渲染: " + fp);

                    Object.DestroyImmediate(tex);
                    rt.Release();
                    Object.DestroyImmediate(rt);
                    Object.DestroyImmediate(inst);
                    inst = null;
                }
            }
            finally
            {
                if (inst != null) Object.DestroyImmediate(inst);
                if (camGo != null) Object.DestroyImmediate(camGo);
                RenderSettings.fog = oldFog;
            }
            return sb.ToString();
        }
    }
}
