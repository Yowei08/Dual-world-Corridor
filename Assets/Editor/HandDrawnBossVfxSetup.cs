using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace DualWorldCorridor.EditorTools
{
    /// <summary>
    /// Boss 2D 手绘攻击特效的接入工具。
    ///
    /// 把 Assets/Art/Boss/BossAttack/2D_HandDrawn 下由
    /// Tools/Assets/boss_attack_handdrawn.py 生成的 PNG 序列帧，
    /// 组装成与原始 2D 素材完全同构的三件套：AnimationClip / AnimatorController / Prefab。
    ///
    /// 世界尺寸与原版一致（可直接替换 BossVfxConfig 里的 2D 槽位）：
    ///   Attack1  2000x100 @ PPU 10  ->  200 x 10 单位（原 Attack1_2D 相同）
    ///   Attack2   600x600 @ PPU 10  ->   60 x 60 单位（原 Attack2_2D 相同）
    ///   Attack3   300x300 @ PPU 30  ->   10 x 10 单位（原 Attack3_2D 相同）
    ///
    /// 菜单：Tools/Boss手绘攻击特效一键接入
    /// </summary>
    public static class HandDrawnBossVfxSetup
    {
        private const string RootDir = "Assets/Art/Boss/BossAttack/2D_HandDrawn";
        private const string ClipsDir = RootDir + "/Clips";
        private const string PrefabsDir = "Assets/Art/Boss/BossAttack/Prefabs";
        private const string PreviewDir = "Tools/Assets/previews";
        private const int FrameCount = 6;
        private const int FrameRate = 14;

        private class Spec
        {
            public string Key;          // Attack1
            public float Ppu;           // 10
            public int SortingOrder;    // 与原 prefab 一致：200
            public float SpriteScale;   // 整体视觉大小微调（挂在子物体上）
        }

        private static readonly Spec[] Specs =
        {
            new Spec { Key = "Attack1", Ppu = 10f, SortingOrder = 200, SpriteScale = 1f },
            // 攻击2 的命中框是 30x30，贴图世界尺寸 60x60（沿用原版比例）会溢出整整一倍，
            // 收到 0.5 倍 = 30x30，正好等于命中框、不溢出
            new Spec { Key = "Attack2", Ppu = 10f, SortingOrder = 200, SpriteScale = 0.5f },
            // 攻击3 的命中框是 5x5，贴图世界尺寸 10x10 显得偏大，收到 0.8 倍（8x8 单位）
            new Spec { Key = "Attack3", Ppu = 30f, SortingOrder = 200, SpriteScale = 0.8f },
        };

        [MenuItem("Tools/Boss手绘攻击特效一键接入 (2D序列帧+动画+prefab)")]
        public static void RunFromMenu()
        {
            var report = BuildAll();
            // 不用模态弹窗：会阻塞编辑器主线程，自动化调用会卡住
            Debug.Log("[HandDrawnBossVfx] 完成\n" + report);
        }

        /// <summary>供命令行/其他工具调用：返回文字报告，不弹窗。</summary>
        public static string BuildAll()
        {
            var sb = new StringBuilder();
            EnsureFolder(ClipsDir);
            EnsureFolder(PrefabsDir);

            foreach (var spec in Specs)
            {
                sb.AppendLine("=== " + spec.Key + " ===");
                var dir = RootDir + "/" + spec.Key;
                if (!AssetDatabase.IsValidFolder(dir))
                {
                    sb.AppendLine("  [失败] 找不到序列帧目录 " + dir + "，先跑生成脚本");
                    continue;
                }

                ConfigureImporters(dir, spec, sb);

                var frames = new List<Sprite>();
                for (int i = 0; i < FrameCount; i++)
                {
                    var p = string.Format("{0}/{1}_HD_{2:D2}.png", dir, spec.Key, i);
                    var sp = AssetDatabase.LoadAssetAtPath<Sprite>(p);
                    if (sp == null)
                    {
                        sb.AppendLine("  [失败] 帧缺失或不是 Sprite: " + p);
                        break;
                    }
                    frames.Add(sp);
                }
                if (frames.Count != FrameCount)
                {
                    continue;
                }

                sb.AppendLine(string.Format("  帧: {0}/{1} 张, {2}x{3} px, PPU {4} -> {5:0.##}x{6:0.##} 单位",
                    frames.Count, FrameCount, frames[0].texture.width, frames[0].texture.height,
                    frames[0].pixelsPerUnit, frames[0].bounds.size.x, frames[0].bounds.size.y));

                var clip = BuildClip(spec, frames, sb);
                var ctrl = BuildController(spec, clip, sb);
                BuildPrefab(spec, frames[0], ctrl, sb);
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            // prefab 是"删了重建"，GUID 会变，所以必须重新挂一次槽位，否则配置里变断引用
            AssignConfig2D();
            sb.AppendLine(Verify());
            return sb.ToString();
        }

        // ---------------------------------------------------------------- 导入设置

        private static void ConfigureImporters(string dir, Spec spec, StringBuilder sb)
        {
            var guids = AssetDatabase.FindAssets("t:Texture2D", new[] { dir });
            int n = 0;
            foreach (var guid in guids)
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                var imp = AssetImporter.GetAtPath(path) as TextureImporter;
                if (imp == null)
                {
                    continue;
                }

                imp.textureType = TextureImporterType.Sprite;
                imp.spriteImportMode = SpriteImportMode.Single;
                imp.filterMode = FilterMode.Bilinear;
                imp.mipmapEnabled = false;
                imp.alphaIsTransparency = true;
                imp.wrapMode = TextureWrapMode.Clamp;
                imp.npotScale = TextureImporterNPOTScale.None;
                imp.maxTextureSize = 2048;
                // 手绘特效有大面积低对比度渐变，DXT/BC 压缩会出色带；体量很小，直接不压缩
                imp.textureCompression = TextureImporterCompression.Uncompressed;
                imp.sRGBTexture = true;

                var ts = new TextureImporterSettings();
                imp.ReadTextureSettings(ts);
                ts.spriteAlignment = (int)SpriteAlignment.Center;
                ts.spritePixelsPerUnit = spec.Ppu;
                ts.spriteMeshType = SpriteMeshType.FullRect;
                imp.SetTextureSettings(ts);

                imp.SaveAndReimport();
                n++;
            }
            sb.AppendLine("  导入设置: " + n + " 张贴图 -> Sprite, PPU " + spec.Ppu + ", 不压缩, 无 mipmap");
        }

        // ---------------------------------------------------------------- 动画

        private static AnimationClip BuildClip(Spec spec, List<Sprite> frames, StringBuilder sb)
        {
            var path = string.Format("{0}/{1}_HD_2D_Clip.anim", ClipsDir, spec.Key);
            AssetDatabase.DeleteAsset(path);

            var clip = new AnimationClip();
            clip.frameRate = FrameRate;
            clip.name = spec.Key + "_HD_2D_Clip";

            var binding = new EditorCurveBinding
            {
                type = typeof(SpriteRenderer),
                path = string.Empty,
                propertyName = "m_Sprite"
            };

            var keys = new ObjectReferenceKeyframe[frames.Count];
            for (int i = 0; i < frames.Count; i++)
            {
                keys[i] = new ObjectReferenceKeyframe
                {
                    time = (float)i / FrameRate,
                    value = frames[i]
                };
            }
            AnimationUtility.SetObjectReferenceCurve(clip, binding, keys);

            var settings = AnimationUtility.GetAnimationClipSettings(clip);
            settings.loopTime = true;
            AnimationUtility.SetAnimationClipSettings(clip, settings);
            clip.wrapMode = WrapMode.Loop;

            AssetDatabase.CreateAsset(clip, path);
            sb.AppendLine(string.Format("  Clip: {0}  ({1} 帧 @ {2}fps, 长 {3:0.###}s, {4})",
                path, frames.Count, FrameRate, clip.length, settings.loopTime ? "循环" : "单次"));
            return AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
        }

        private static RuntimeAnimatorController BuildController(Spec spec, AnimationClip clip, StringBuilder sb)
        {
            var path = string.Format("{0}/{1}_HD_2D.controller", ClipsDir, spec.Key);
            AssetDatabase.DeleteAsset(path);

            var ctrl = UnityEditor.Animations.AnimatorController.CreateAnimatorControllerAtPath(path);
            var sm = ctrl.layers[0].stateMachine;
            var state = sm.AddState(spec.Key);
            state.motion = clip;
            sm.defaultState = state;

            EditorUtility.SetDirty(ctrl);
            sb.AppendLine("  Controller: " + path + " (默认状态 " + spec.Key + ")");
            return ctrl;
        }

        private static void BuildPrefab(Spec spec, Sprite first, RuntimeAnimatorController ctrl, StringBuilder sb)
        {
            var path = string.Format("{0}/{1}_HD_2D.prefab", PrefabsDir, spec.Key);
            AssetDatabase.DeleteAsset(path);

            var go = new GameObject(spec.Key + "_HD_2D");
            // 贴图/动画挂子物体：BossAttack.SpawnVfx 会把根节点 localScale 强制设成
            // vfxScale(=1)，所以要微调整体大小只能缩子物体，缩根节点会被覆盖掉。
            var spriteGo = new GameObject("Sprite");
            spriteGo.transform.SetParent(go.transform, false);
            spriteGo.transform.localScale = Vector3.one * spec.SpriteScale;

            var sr = spriteGo.AddComponent<SpriteRenderer>();
            sr.sprite = first;
            sr.sortingOrder = spec.SortingOrder;

            var anim = spriteGo.AddComponent<Animator>();
            anim.runtimeAnimatorController = ctrl;
            anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;

            var prefab = PrefabUtility.SaveAsPrefabAsset(go, path);
            Object.DestroyImmediate(go);
            sb.AppendLine("  Prefab: " + path + " (SortingOrder " + spec.SortingOrder
                + ", 视觉缩放 " + spec.SpriteScale + ")");
            if (prefab == null)
            {
                sb.AppendLine("  [警告] Prefab 保存返回 null");
            }
        }

        // ---------------------------------------------------------------- 校验

        private static string Verify()
        {
            var sb = new StringBuilder();
            sb.AppendLine("=== 校验 ===");
            int ok = 0, bad = 0;

            foreach (var spec in Specs)
            {
                var prefabPath = string.Format("{0}/{1}_HD_2D.prefab", PrefabsDir, spec.Key);
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
                if (prefab == null)
                {
                    sb.AppendLine("  [×] " + spec.Key + " prefab 不存在");
                    bad++;
                    continue;
                }

                var sr = prefab.GetComponentInChildren<SpriteRenderer>(true);
                var anim = prefab.GetComponentInChildren<Animator>(true);
                var problems = new List<string>();
                if (sr == null || sr.sprite == null)
                {
                    problems.Add("SpriteRenderer/贴图为空");
                }
                if (anim == null || anim.runtimeAnimatorController == null)
                {
                    problems.Add("Animator/Controller 为空");
                }
                if (anim != null && anim.runtimeAnimatorController != null)
                {
                    var ctrl = anim.runtimeAnimatorController as UnityEditor.Animations.AnimatorController;
                    if (ctrl != null)
                    {
                        var st = ctrl.layers[0].stateMachine.defaultState;
                        if (st == null || st.motion == null)
                        {
                            problems.Add("默认状态没有 motion");
                        }
                        else
                        {
                            var c = st.motion as AnimationClip;
                            var b = new EditorCurveBinding
                            {
                                type = typeof(SpriteRenderer),
                                path = string.Empty,
                                propertyName = "m_Sprite"
                            };
                            var keys = AnimationUtility.GetObjectReferenceCurve(c, b);
                            if (keys == null || keys.Length != FrameCount)
                            {
                                problems.Add("关键帧数不是 " + FrameCount);
                            }
                        }
                    }
                }

                if (problems.Count == 0)
                {
                    sb.AppendLine(string.Format("  [√] {0}: SpriteRenderer 贴图 OK, Animator->{1}, 世界 {2:0.##}x{3:0.##}",
                        spec.Key, anim.runtimeAnimatorController.name,
                        sr.bounds.size.x, sr.bounds.size.y));
                    ok++;
                }
                else
                {
                    sb.AppendLine("  [×] " + spec.Key + ": " + string.Join(", ", problems.ToArray()));
                    bad++;
                }
            }

            long vram = 0;
            foreach (var spec in Specs)
            {
                for (int i = 0; i < FrameCount; i++)
                {
                    var p = string.Format("{0}/{1}/{1}_HD_{2:D2}.png", RootDir, spec.Key, i);
                    var sp = AssetDatabase.LoadAssetAtPath<Sprite>(p);
                    if (sp != null && sp.texture != null)
                    {
                        // RGBA32 未压缩
                        vram += (long)sp.texture.width * sp.texture.height * 4;
                    }
                }
            }
            sb.AppendLine(string.Format("  显存估算（未压缩 RGBA32，无 mipmap）: {0:0.0} MB", vram / 1048576f));
            sb.AppendLine(string.Format("  通过 {0} / 失败 {1}", ok, bad));
            return sb.ToString();
        }

        // ---------------------------------------------------------------- 槽位挂载

        /// <summary>把手绘 2D 版挂进 BossVfxConfig 的三个 2D 槽位（幂等，可重复执行）。</summary>
        [MenuItem("Tools/Boss特效槽位挂载 (2D手绘)")]
        public static void AssignConfig2D()
        {
            const string cfgPath = "Assets/Resources/BossVfxConfig.asset";
            var cfg = AssetDatabase.LoadAssetAtPath<BossVfxConfig>(cfgPath);
            if (cfg == null)
            {
                Debug.LogError("[HandDrawnBossVfx] 找不到 " + cfgPath);
                return;
            }

            cfg.attack1Vfx2D = LoadPrefab("Attack1_HD_2D");
            cfg.attack2Vfx2D = LoadPrefab("Attack2_HD_2D");
            cfg.attack3Vfx2D = LoadPrefab("Attack3_HD_2D");
            EditorUtility.SetDirty(cfg);
            AssetDatabase.SaveAssets();
            Debug.Log("[HandDrawnBossVfx] BossVfxConfig 三个 2D 槽位 -> 手绘版");
        }

        private static GameObject LoadPrefab(string name)
        {
            var p = PrefabsDir + "/" + name + ".prefab";
            var go = AssetDatabase.LoadAssetAtPath<GameObject>(p);
            if (go == null)
            {
                Debug.LogWarning("[HandDrawnBossVfx] 缺 prefab: " + p);
            }
            return go;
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
