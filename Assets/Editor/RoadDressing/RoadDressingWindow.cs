using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Timeworn.EditorTools.RoadDressing
{
    /// <summary>
    /// Level designer tool: adds non-colliding beveled architectural road dressing
    /// (curbstones, bollards, rails, central runners, relief pavers, underside corbels,
    /// wayfinding lanterns, and 3D weathered rubble/moss) without touching gameplay Colliders or Import3D.
    /// Open via: Tools -> 道路结构去方块化
    /// </summary>
    internal sealed class RoadDressingWindow : EditorWindow
    {
        private const string GeneratedRootName = "RoadDressing_Auto";
        private const int GroundLayer = 6;
        private const float MaxWalkableSlopeDeg = 46f;

        private enum ScopeMode
        {
            SelectedObjects = 0,
            SingleAct = 1,
            WholeLevel = 2
        }

        private enum WorldFilter
        {
            Both = 0,
            Reality3DOnly = 1,
            Past2DOnly = 2
        }

        private static readonly string[] ScopeLabels = { "当前选中物体", "按幕批量生成", "全图 900m 一键生成" };
        private static readonly string[] WorldLabels = { "2D + 3D 双世界", "仅 3D 现实世界", "仅 2D 过去世界" };
        private static readonly string[] ActLabels = { "第一幕 · 迎宾", "第二幕 · 工坊", "第三幕 · 档案", "第四幕 · 终局" };

        private static readonly string[] SkipNameKeywords =
        {
            "Living_Tree_Ramp",
            "Sanctum_Tree_Ramp",
            "Watering_Can",
            "Sprout",
            "Player",
            "Boss_",
            "Sentinel",
            "Laser_Eye",
            "Counterweight"
        };

        [SerializeField] private ScopeMode scopeMode = ScopeMode.SingleAct;
        [SerializeField] private WorldFilter worldFilter = WorldFilter.Both;
        [SerializeField] private ActTheme selectedAct = ActTheme.Act1Welcome;

        [Header("Dressing Toggles")]
        [SerializeField] private bool addCurbstones = true;
        [SerializeField] private bool addReliefPavers = true;
        [SerializeField] private bool addCenterRunner = true;
        [SerializeField] private bool addBollardsAndRails = true;
        [SerializeField] private bool addWayfindingLanterns = true;
        [SerializeField] private bool addUndersideCorbels = true;
        [SerializeField] private bool addRealityRubbleAndMoss = true;
        [SerializeField] private bool skipSpecialMechanismSurfaces = true;

        [Header("Style & Density")]
        [SerializeField] private bool preferBlenderFbx = true;
        [SerializeField] private float density = 1.0f;
        [SerializeField] private float weathering3D = 0.55f;
        [SerializeField] private int randomSeed = 2026;

        private Vector2 scroll;
        private string lastReport = "准备就绪。生成的全部构件均位于独立根节点 RoadDressing_Auto 下，无碰撞体，随时可一键清理或 Ctrl+Z 撤销。";

        [MenuItem("Tools/道路结构去方块化")]
        private static void Open()
        {
            var win = GetWindow<RoadDressingWindow>("道路结构去方块化");
            win.minSize = new Vector2(400, 540);
        }

        private void OnGUI()
        {
            scroll = EditorGUILayout.BeginScrollView(scroll);

            EditorGUILayout.LabelField("《时痕拼图》道路结构去方块化工具", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox(
                "只生成纯视觉子物体（Layer 0，无 Collider），绝不修改原道路碰撞体、Layer 和 Import3D 切换引用。\n" +
                "• 3D 现实世界：倒角路缘石、起伏石板、中轴步道、残破矮柱/护栏、桥底石拱、碎石与苔藓。\n" +
                "• 2D 过去世界：前景石缘与华丽镶边、桥底托拱，以及位于玩家后景的完整雕花护栏与暖灯。",
                MessageType.Info);

            EditorGUILayout.Space(6);
            EditorGUILayout.LabelField("1. 选择作用范围", EditorStyles.boldLabel);
            scopeMode = (ScopeMode)GUILayout.SelectionGrid((int)scopeMode, ScopeLabels, 3);
            worldFilter = (WorldFilter)EditorGUILayout.Popup("目标世界", (int)worldFilter, WorldLabels);
            if (scopeMode == ScopeMode.SingleAct)
            {
                selectedAct = (ActTheme)EditorGUILayout.Popup("目标幕", (int)selectedAct, ActLabels);
            }
            else if (scopeMode == ScopeMode.SelectedObjects)
            {
                int selCount = Selection.gameObjects != null ? Selection.gameObjects.Length : 0;
                EditorGUILayout.LabelField($"当前已选中：{selCount} 个场景对象（会自动扫描其子级中的 Ground 道路）", EditorStyles.miniLabel);
            }

            EditorGUILayout.Space(8);
            EditorGUILayout.LabelField("2. 构件模块开关", EditorStyles.boldLabel);
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                addCurbstones = EditorGUILayout.ToggleLeft("两侧倒角路缘石（Curbstones）", addCurbstones);
                addReliefPavers = EditorGUILayout.ToggleLeft("路面微起伏石板（打破平整白模顶面）", addReliefPavers);
                addCenterRunner = EditorGUILayout.ToggleLeft("中轴引导装饰（红毯 / 黄铜轨 / 星纹神道）", addCenterRunner);
                addBollardsAndRails = EditorGUILayout.ToggleLeft("路边石柱与护栏（3D 自动混入断柱缺口）", addBollardsAndRails);
                addWayfindingLanterns = EditorGUILayout.ToggleLeft("关键节点发光小灯（配合 HDR Bloom 引导视线）", addWayfindingLanterns);
                addUndersideCorbels = EditorGUILayout.ToggleLeft("桥底 / 悬挑平台石拱托架（消除漂浮薄板感）", addUndersideCorbels);
                addRealityRubbleAndMoss = EditorGUILayout.ToggleLeft("3D 专属路边碎石块与低模苔藓丛", addRealityRubbleAndMoss);
                EditorGUILayout.Space(3);
                skipSpecialMechanismSurfaces = EditorGUILayout.ToggleLeft("自动跳过树桥等特殊动态机关表面（推荐）", skipSpecialMechanismSurfaces);
            }

            EditorGUILayout.Space(8);
            EditorGUILayout.LabelField("3. 模型来源与密度参数", EditorStyles.boldLabel);
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                bool hasFbx = RoadDressingAssetFactory.HasBlenderFbxKit();
                preferBlenderFbx = EditorGUILayout.ToggleLeft(
                    hasFbx
                        ? "优先使用 Blender 精模 FBX（已检测到 RoadDressing_Kit.fbx）"
                        : "优先使用 Blender 精模 FBX（未检测到 FBX，将回退到内置几何体）",
                    preferBlenderFbx);
                density = EditorGUILayout.Slider("装饰密度", density, 0.5f, 1.5f);
                weathering3D = EditorGUILayout.Slider("3D 破损 / 苔藓程度", weathering3D, 0f, 1f);
                randomSeed = EditorGUILayout.IntField("随机种子", randomSeed);
            }

            EditorGUILayout.Space(10);
            using (new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode))
            {
                GUI.backgroundColor = new Color(0.55f, 0.88f, 0.65f);
                if (GUILayout.Button("生成 / 刷新道路结构", GUILayout.Height(36)))
                {
                    GenerateDressing();
                }
                GUI.backgroundColor = Color.white;

                EditorGUILayout.Space(4);
                using (new EditorGUILayout.HorizontalScope())
                {
                    if (GUILayout.Button("清理当前范围生成物", GUILayout.Height(26)))
                    {
                        ClearScopedDressing();
                    }
                    if (GUILayout.Button("一键清空全图生成物", GUILayout.Height(26)))
                    {
                        ClearAllDressing();
                    }
                }

                EditorGUILayout.Space(4);
                if (GUILayout.Button("重建构件模型与四幕材质库（Assets/Art/RoadDressing）"))
                {
                    RoadDressingAssetFactory.LoadOrCreateMeshKit(forceRebuild: true);
                    RoadDressingAssetFactory.GetMaterialSet(ActTheme.Act1Welcome, true, forceRebuild: true);
                    lastReport = "已重新生成 RoadDressing_Meshes.asset 和 RoadDressing_Materials.asset。";
                }
            }

            EditorGUILayout.Space(8);
            EditorGUILayout.HelpBox(lastReport, MessageType.None);
            EditorGUILayout.EndScrollView();
        }

        // =====================================================================
        // Generation Pipeline
        // =====================================================================

        private void GenerateDressing()
        {
            Scene scene = SceneManager.GetActiveScene();
            if (!scene.IsValid() || !scene.isLoaded)
            {
                lastReport = "没有已加载的活动场景，请先打开 Map1_Whitebox_Flow_v2。";
                return;
            }

            var kit = RoadDressingAssetFactory.LoadOrCreateMeshKit(false, preferBlenderFbx, out bool usedFbx);
            // Ensure material asset exists before Undo group
            RoadDressingAssetFactory.GetMaterialSet(ActTheme.Act1Welcome, true);

            var targets3D = new List<Collider>();
            var targets2D = new List<Collider2D>();
            CollectTargets(scene, targets3D, targets2D);

            if (targets3D.Count == 0 && targets2D.Count == 0)
            {
                lastReport = "当前范围内没有找到可处理的 Layer 6 (Ground) 道路碰撞体。";
                return;
            }

            Undo.IncrementCurrentGroup();
            int undoGroup = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName("Generate Road Dressing");

            GameObject root = GetOrCreateGeneratedRoot(scene);
            int totalPieces = 0;
            int dressed3D = 0;
            int dressed2D = 0;

            try
            {
                if (targets3D.Count > 0)
                {
                    for (int i = 0; i < targets3D.Count; i++)
                    {
                        var col = targets3D[i];
                        if (i % 8 == 0)
                        {
                            EditorUtility.DisplayProgressBar("正在生成 3D 道路结构...", col.name, (float)i / Mathf.Max(1, targets3D.Count + targets2D.Count));
                        }

                        ActTheme act = DetectAct(col.transform);
                        var mats = RoadDressingAssetFactory.GetMaterialSet(act, true);
                        Transform bucket = GetOrCreateBucket(root.transform, true, act);
                        string segName = MakeSegmentName(col.gameObject);
                        RemoveExistingChild(bucket, segName);

                        var seg = CreateChild(bucket, segName);
                        int count = DressPlatform3D(col, act, kit, mats, seg.transform);
                        if (count == 0)
                        {
                            Undo.DestroyObjectImmediate(seg);
                        }
                        else
                        {
                            dressed3D++;
                            totalPieces += count;
                        }
                    }
                }

                if (targets2D.Count > 0)
                {
                    for (int i = 0; i < targets2D.Count; i++)
                    {
                        var col2D = targets2D[i];
                        if (i % 8 == 0)
                        {
                            EditorUtility.DisplayProgressBar("正在生成 2D 道路结构...", col2D.name, (float)(targets3D.Count + i) / Mathf.Max(1, targets3D.Count + targets2D.Count));
                        }

                        ActTheme act = DetectAct(col2D.transform);
                        var mats = RoadDressingAssetFactory.GetMaterialSet(act, false);
                        Transform bucket = GetOrCreateBucket(root.transform, false, act);
                        string segName = MakeSegmentName(col2D.gameObject);
                        RemoveExistingChild(bucket, segName);

                        var seg = CreateChild(bucket, segName);
                        int count = DressPlatform2D(col2D, act, kit, mats, seg.transform);
                        if (count == 0)
                        {
                            Undo.DestroyObjectImmediate(seg);
                        }
                        else
                        {
                            dressed2D++;
                            totalPieces += count;
                        }
                    }
                }
            }
            finally
            {
                EditorUtility.ClearProgressBar();
            }

            Undo.CollapseUndoOperations(undoGroup);
            EditorSceneManager.MarkSceneDirty(scene);
            string kitSource = usedFbx ? "Blender 精模 FBX" : "内置程序化网格";
            lastReport = $"生成完成（使用：{kitSource}）！已处理 3D 路段 {dressed3D} 段、2D 路段 {dressed2D} 段，共生成 {totalPieces} 个无碰撞体构件（支持 Ctrl+Z 撤销）。";
        }

        private void ClearScopedDressing()
        {
            Scene scene = SceneManager.GetActiveScene();
            GameObject root = FindGeneratedRoot(scene);
            if (root == null)
            {
                lastReport = "场景中当前没有 RoadDressing_Auto 生成物。";
                return;
            }

            Undo.IncrementCurrentGroup();
            int undoGroup = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName("Clear Scoped Road Dressing");

            int removed = 0;
            if (scopeMode == ScopeMode.WholeLevel && worldFilter == WorldFilter.Both)
            {
                Undo.DestroyObjectImmediate(root);
                removed = 1;
            }
            else if (scopeMode == ScopeMode.SelectedObjects)
            {
                var t3 = new List<Collider>();
                var t2 = new List<Collider2D>();
                CollectTargets(scene, t3, t2);
                foreach (var c in t3)
                {
                    Transform b = root.transform.Find(BucketName(true, DetectAct(c.transform)));
                    if (b != null && RemoveExistingChild(b, MakeSegmentName(c.gameObject))) removed++;
                }
                foreach (var c in t2)
                {
                    Transform b = root.transform.Find(BucketName(false, DetectAct(c.transform)));
                    if (b != null && RemoveExistingChild(b, MakeSegmentName(c.gameObject))) removed++;
                }
            }
            else
            {
                foreach (ActTheme act in Enum.GetValues(typeof(ActTheme)))
                {
                    if (scopeMode == ScopeMode.SingleAct && act != selectedAct) continue;
                    if (worldFilter != WorldFilter.Past2DOnly)
                    {
                        Transform b = root.transform.Find(BucketName(true, act));
                        if (b != null) { Undo.DestroyObjectImmediate(b.gameObject); removed++; }
                    }
                    if (worldFilter != WorldFilter.Reality3DOnly)
                    {
                        Transform b = root.transform.Find(BucketName(false, act));
                        if (b != null) { Undo.DestroyObjectImmediate(b.gameObject); removed++; }
                    }
                }
            }

            Undo.CollapseUndoOperations(undoGroup);
            EditorSceneManager.MarkSceneDirty(scene);
            lastReport = removed > 0 ? $"已清理所选范围内的道路装饰（移除 {removed} 组）。" : "所选范围内没有可清理的生成物。";
        }

        private void ClearAllDressing()
        {
            Scene scene = SceneManager.GetActiveScene();
            GameObject root = FindGeneratedRoot(scene);
            if (root == null)
            {
                lastReport = "场景中当前没有 RoadDressing_Auto 生成物。";
                return;
            }

            Undo.DestroyObjectImmediate(root);
            EditorSceneManager.MarkSceneDirty(scene);
            lastReport = "已清空全图 RoadDressing_Auto 道路生成物。";
        }

        // =====================================================================
        // Target Collection
        // =====================================================================

        private void CollectTargets(Scene scene, List<Collider> out3D, List<Collider2D> out2D)
        {
            var seen3D = new HashSet<Collider>();
            var seen2D = new HashSet<Collider2D>();
            var roots = new List<Transform>();

            if (scopeMode == ScopeMode.SelectedObjects)
            {
                if (Selection.gameObjects != null)
                {
                    foreach (var go in Selection.gameObjects)
                    {
                        if (go != null && go.scene == scene) roots.Add(go.transform);
                    }
                }
            }
            else
            {
                foreach (var r in scene.GetRootGameObjects())
                {
                    if (r.name == "3DWorld" && worldFilter != WorldFilter.Past2DOnly) roots.Add(r.transform);
                    else if (r.name == "2DWorld" && worldFilter != WorldFilter.Reality3DOnly) roots.Add(r.transform);
                }
            }

            foreach (var r in roots)
            {
                if (worldFilter != WorldFilter.Past2DOnly)
                {
                    foreach (var col in r.GetComponentsInChildren<Collider>(false))
                    {
                        if (!IsEligible3D(col)) continue;
                        if (scopeMode == ScopeMode.SingleAct && DetectAct(col.transform) != selectedAct) continue;
                        if (seen3D.Add(col)) out3D.Add(col);
                    }
                }

                if (worldFilter != WorldFilter.Reality3DOnly)
                {
                    foreach (var col2D in r.GetComponentsInChildren<Collider2D>(false))
                    {
                        if (!IsEligible2D(col2D)) continue;
                        if (scopeMode == ScopeMode.SingleAct && DetectAct(col2D.transform) != selectedAct) continue;
                        if (seen2D.Add(col2D)) out2D.Add(col2D);
                    }
                }
            }
        }

        private bool IsEligible3D(Collider col)
        {
            if (col == null || !col.enabled || col.isTrigger) return false;
            if (col is MeshCollider mc && mc.sharedMesh == null) return false;
            if (col.gameObject.layer != GroundLayer) return false;
            if (IsUnderGeneratedRoot(col.transform)) return false;
            if (ShouldSkipByName(col.name)) return false;
            if (!IsUnderWorld(col.transform, "3DWorld") && scopeMode != ScopeMode.SelectedObjects) return false;
            if (col.bounds.size.x < 0.8f || col.bounds.size.z < 0.6f) return false;
            // Skip pure tall walls mistakenly placed on Ground layer
            if (col.bounds.size.y > col.bounds.size.x * 2.5f && col.bounds.size.y > col.bounds.size.z * 2.5f) return false;
            return true;
        }

        private bool IsEligible2D(Collider2D col)
        {
            if (col == null || !col.enabled || col.isTrigger) return false;
            if (col.gameObject.layer != GroundLayer) return false;
            if (IsUnderGeneratedRoot(col.transform)) return false;
            if (ShouldSkipByName(col.name)) return false;
            if (!IsUnderWorld(col.transform, "2DWorld") && scopeMode != ScopeMode.SelectedObjects) return false;
            if (col.bounds.size.x < 0.8f) return false;
            return true;
        }

        private bool ShouldSkipByName(string objName)
        {
            if (string.IsNullOrEmpty(objName)) return true;
            // Skip purely decorative thin edge strips if they happen to have colliders
            if (objName.EndsWith("_Edge", StringComparison.OrdinalIgnoreCase) ||
                objName.EndsWith("_Crown", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
            if (!skipSpecialMechanismSurfaces) return false;
            for (int i = 0; i < SkipNameKeywords.Length; i++)
            {
                if (objName.IndexOf(SkipNameKeywords[i], StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return true;
                }
            }
            return false;
        }

        // =====================================================================
        // 3D Reality Road Dressing (Raycast-fitted to exact slopes & terraces)
        // =====================================================================

        private int DressPlatform3D(Collider col, ActTheme act, RoadMeshKit kit, RoadMaterialSet mats, Transform parent)
        {
            Bounds b = col.bounds;
            float spanX = b.size.x;
            float spanZ = b.size.z;
            int pieces = 0;

            var rng = new System.Random(unchecked(randomSeed * 397 ^ col.name.GetHashCode() ^ Mathf.RoundToInt(b.center.x * 10f)));

            bool isTinyPad = spanX < 4.2f || spanZ < 2.2f;
            bool isBridge = !isTinyPad && spanZ < 5.6f;
            bool isWideCourt = !isTinyPad && spanZ >= 5.6f;

            float edgeInsetZ = Mathf.Clamp(spanZ * 0.08f, 0.20f, 0.45f);
            float zMinEdge = b.min.z + edgeInsetZ;
            float zMaxEdge = b.max.z - edgeInsetZ;
            float zMid = b.center.z;

            // 1. Beveled Curbstones along both Z sides (follows slopes via collider.Raycast)
            if (addCurbstones)
            {
                float curbStep = Mathf.Clamp(1.35f / Mathf.Max(0.6f, density), 1.0f, 1.85f);
                float[] zSides = { zMinEdge, zMaxEdge };

                for (int s = 0; s < zSides.Length; s++)
                {
                    float z = zSides[s];
                    float sideSign = s == 0 ? -1f : 1f;
                    int count = Mathf.Max(1, Mathf.FloorToInt((spanX - 0.35f) / curbStep));
                    float actualStep = (spanX - 0.35f) / count;

                    for (int i = 0; i < count; i++)
                    {
                        // In 3D reality, occasionally leave a weathered chipped gap in curbstones on long stretches
                        if (!isTinyPad && i > 0 && i < count - 1 && rng.NextDouble() < weathering3D * 0.14)
                        {
                            continue;
                        }

                        float x = b.min.x + 0.175f + (i + 0.5f) * actualStep;
                        if (!TrySampleCollider3D(col, x, z, out Vector3 hitPos, out Vector3 hitNormal))
                        {
                            continue;
                        }

                        float lenX = actualStep * (0.94f - (float)rng.NextDouble() * 0.05f);
                        float heightScale = 0.85f + (float)rng.NextDouble() * 0.35f;
                        float widthScale = isTinyPad ? 0.72f : 1.05f;

                        Quaternion rot = Quaternion.FromToRotation(Vector3.up, hitNormal);
                        // Subtle weathered tilt in 3D
                        float tiltZ = ((float)rng.NextDouble() - 0.5f) * 3.8f * weathering3D;
                        float yaw = ((float)rng.NextDouble() - 0.5f) * 3.0f * weathering3D;
                        rot *= Quaternion.Euler(0f, yaw, tiltZ);

                        Vector3 pos = hitPos - hitNormal * 0.03f + new Vector3(0f, 0f, sideSign * 0.03f);
                        SpawnPiece(parent, "Curb", kit.BeveledCurb, mats.CurbStone, pos, rot, new Vector3(lenX, heightScale, widthScale));
                        pieces++;
                    }
                }
            }

            // 2. Central Ceremonial Runner / Brass Track / Astral Inlay (guides player forward along X)
            if (addCenterRunner && spanX >= 4.2f && spanZ >= 2.8f)
            {
                float runnerStep = 2.4f;
                int count = Mathf.Max(1, Mathf.FloorToInt((spanX - 0.9f) / runnerStep));
                float actualStep = (spanX - 0.9f) / count;
                float runnerWidth = Mathf.Clamp(spanZ * 0.24f, 1.15f, 2.35f);

                for (int i = 0; i < count; i++)
                {
                    // Occasional weathered break in 3D carpet/inlay
                    if (i > 0 && i < count - 1 && rng.NextDouble() < weathering3D * 0.18)
                    {
                        continue;
                    }

                    float x = b.min.x + 0.45f + (i + 0.5f) * actualStep;
                    if (!TrySampleCollider3D(col, x, zMid, out Vector3 hitPos, out Vector3 hitNormal))
                    {
                        continue;
                    }

                    Quaternion rot = Quaternion.FromToRotation(Vector3.up, hitNormal);
                    Vector3 pos = hitPos + hitNormal * 0.004f;
                    SpawnPiece(parent, "Runner", kit.CenterRunner, mats.RunnerCenter, pos, rot,
                        new Vector3(actualStep * 0.94f, 1.0f, runnerWidth));
                    pieces++;

                    // Add thin gleaming brass / metal side trim bars flanking the runner on wide courts
                    if (isWideCourt && (act == ActTheme.Act1Welcome || act == ActTheme.Act2Workshop || act == ActTheme.Act4Finale))
                    {
                        float borderOffset = runnerWidth * 0.52f;
                        SpawnPiece(parent, "RunnerTrimL", kit.TrimRail, mats.TrimMetal,
                            pos + new Vector3(0f, 0.015f, -borderOffset), rot, new Vector3(actualStep * 0.92f, 0.35f, 0.75f));
                        SpawnPiece(parent, "RunnerTrimR", kit.TrimRail, mats.TrimMetal,
                            pos + new Vector3(0f, 0.015f, borderOffset), rot, new Vector3(actualStep * 0.92f, 0.35f, 0.75f));
                        pieces += 2;
                    }
                }
            }

            // 3. Staggered Relief Paver Slabs (subtle 2-4cm height variation breaking flat slab monotony)
            if (addReliefPavers && spanX >= 3.5f && spanZ >= 2.6f)
            {
                int paverBudget = Mathf.Clamp(Mathf.RoundToInt((spanX * spanZ) * 0.045f * density), 2, 26);
                for (int i = 0; i < paverBudget; i++)
                {
                    float x = Mathf.Lerp(b.min.x + 0.8f, b.max.x - 0.8f, (float)rng.NextDouble());
                    float z = Mathf.Lerp(zMinEdge + 0.5f, zMaxEdge - 0.5f, (float)rng.NextDouble());
                    if (!TrySampleCollider3D(col, x, z, out Vector3 hitPos, out Vector3 hitNormal))
                    {
                        continue;
                    }

                    float sx = 1.05f + (float)rng.NextDouble() * 1.15f;
                    float sz = 0.75f + (float)rng.NextDouble() * 0.95f;
                    float sy = 0.45f + (float)rng.NextDouble() * 0.45f;
                    Quaternion rot = Quaternion.FromToRotation(Vector3.up, hitNormal)
                                   * Quaternion.Euler(0f, ((float)rng.NextDouble() - 0.5f) * 8f * weathering3D, 0f);

                    SpawnPiece(parent, "Paver", kit.SteppedPaver, mats.PaverAccent,
                        hitPos - hitNormal * 0.008f, rot, new Vector3(sx, sy, sz));
                    pieces++;
                }
            }

            // 4. Roadside Carved/Broken Bollards, Connecting Railings & Wayfinding Lanterns
            if (addBollardsAndRails && !isTinyPad && spanX >= 4.5f)
            {
                float postSpacing = Mathf.Clamp((isBridge ? 4.4f : 5.6f) / Mathf.Max(0.6f, density), 3.4f, 7.5f);
                int postCount = Mathf.Max(2, Mathf.FloorToInt((spanX - 1.0f) / postSpacing) + 1);
                float actualPostStep = (spanX - 1.0f) / Mathf.Max(1, postCount - 1);
                float[] zSides = { zMinEdge, zMaxEdge };

                for (int s = 0; s < zSides.Length; s++)
                {
                    float z = zSides[s];
                    Vector3? prevIntactTop = null;

                    for (int i = 0; i < postCount; i++)
                    {
                        float x = b.min.x + 0.5f + i * actualPostStep;
                        if (!TrySampleCollider3D(col, x, z, out Vector3 hitPos, out Vector3 hitNormal))
                        {
                            prevIntactTop = null;
                            continue;
                        }

                        bool isBroken = rng.NextDouble() < weathering3D * 0.34;
                        float postScale = isWideCourt ? 1.12f : 0.96f;
                        Quaternion postRot = Quaternion.Euler(
                            ((float)rng.NextDouble() - 0.5f) * (isBroken ? 10f : 3f) * weathering3D,
                            (float)rng.NextDouble() * 360f,
                            ((float)rng.NextDouble() - 0.5f) * (isBroken ? 10f : 3f) * weathering3D);

                        Mesh postMesh = isBroken ? kit.BrokenBollard : kit.CarvedBollard;
                        SpawnPiece(parent, isBroken ? "BrokenBollard" : "Bollard", postMesh, mats.PillarStone,
                            hitPos - Vector3.up * 0.04f, postRot, Vector3.one * postScale);
                        pieces++;

                        if (!isBroken)
                        {
                            Vector3 railAnchor = hitPos + Vector3.up * (0.74f * postScale);

                            // Connect intact adjacent bollards with a stone/brass rail (higher break chance in weathered 3D)
                            if (prevIntactTop.HasValue && rng.NextDouble() > weathering3D * 0.42)
                            {
                                Vector3 a = prevIntactTop.Value;
                                Vector3 c = railAnchor;
                                Vector3 delta = c - a;
                                float dist = delta.magnitude;
                                if (dist > 0.6f && dist < actualPostStep * 1.45f)
                                {
                                    Vector3 mid = (a + c) * 0.5f;
                                    Quaternion railRot = Quaternion.FromToRotation(Vector3.right, delta.normalized);
                                    Material railMat = act == ActTheme.Act2Workshop ? mats.TrimMetal : mats.CurbStone;
                                    SpawnPiece(parent, "Rail", kit.TrimRail, railMat, mid, railRot,
                                        new Vector3(dist - 0.24f, 0.95f, 0.95f));
                                    pieces++;
                                }
                            }
                            prevIntactTop = railAnchor;

                            // Selective glowing wayfinding crystal lantern on alternating intact posts
                            if (addWayfindingLanterns && (i % 2 == 0) && (s == 0 || isWideCourt))
                            {
                                Vector3 topPos = hitPos + Vector3.up * (1.01f * postScale);
                                SpawnPiece(parent, "Lantern", kit.LanternFinial, mats.LanternGlow,
                                    topPos, Quaternion.identity, Vector3.one * (0.85f * postScale));
                                pieces++;
                            }
                        }
                        else
                        {
                            prevIntactTop = null;
                        }
                    }
                }
            }

            // 5. Underside Stone Corbels / Arch Brackets (grounds floating bridges & jump platforms)
            if (addUndersideCorbels)
            {
                float corbelStep = isTinyPad ? Mathf.Max(spanX, 1.5f) : Mathf.Clamp(4.8f / Mathf.Max(0.6f, density), 3.4f, 6.5f);
                int cCount = isTinyPad ? 1 : Mathf.Max(2, Mathf.FloorToInt((spanX - 1.2f) / corbelStep) + 1);
                float cStep = cCount > 1 ? (spanX - 1.2f) / (cCount - 1) : 0f;

                for (int i = 0; i < cCount; i++)
                {
                    float x = isTinyPad ? b.center.x : (b.min.x + 0.6f + i * cStep);
                    if (isTinyPad)
                    {
                        Vector3 pos = new Vector3(x, b.min.y + 0.06f, zMid);
                        Vector3 scale = new Vector3(Mathf.Clamp(spanX * 0.65f, 0.9f, 2.2f), 0.72f, Mathf.Clamp(spanZ * 0.72f, 0.9f, 2.0f));
                        SpawnPiece(parent, "Corbel", kit.BridgeCorbel, mats.UndersideArch, pos, Quaternion.identity, scale);
                        pieces++;
                    }
                    else
                    {
                        float[] zSides = { b.min.z + 0.45f, b.max.z - 0.45f };
                        for (int s = 0; s < zSides.Length; s++)
                        {
                            if (!TrySampleCollider3D(col, x, zSides[s], out Vector3 topHit, out _)) continue;
                            float underY = Mathf.Min(topHit.y - 0.38f, b.min.y + 0.14f);
                            Vector3 pos = new Vector3(x, underY, zSides[s]);
                            SpawnPiece(parent, "Corbel", kit.BridgeCorbel, mats.UndersideArch, pos, Quaternion.identity,
                                new Vector3(1.15f, isBridge ? 1.15f : 0.95f, 1.10f));
                            pieces++;
                        }
                    }
                }
            }

            // 6. 3D Reality Weathered Edge Rubble & Low-Poly Moss Tufts
            if (addRealityRubbleAndMoss && weathering3D > 0.05f)
            {
                int clusterCount = Mathf.Clamp(Mathf.RoundToInt(spanX * 0.35f * density * weathering3D), 1, 18);
                for (int i = 0; i < clusterCount; i++)
                {
                    float x = Mathf.Lerp(b.min.x + 0.3f, b.max.x - 0.3f, (float)rng.NextDouble());
                    bool nearMinZ = rng.NextDouble() < 0.5;
                    float z = nearMinZ
                        ? zMinEdge + (float)rng.NextDouble() * 0.55f
                        : zMaxEdge - (float)rng.NextDouble() * 0.55f;

                    if (!TrySampleCollider3D(col, x, z, out Vector3 hitPos, out Vector3 hitNormal))
                    {
                        continue;
                    }

                    Quaternion baseRot = Quaternion.FromToRotation(Vector3.up, hitNormal)
                                       * Quaternion.Euler(0f, (float)rng.NextDouble() * 360f, 0f);

                    // Rock chunk
                    Mesh rockMesh = rng.NextDouble() < 0.5 ? kit.RubbleA : kit.RubbleB;
                    float rockScale = 0.55f + (float)rng.NextDouble() * 0.75f;
                    SpawnPiece(parent, "Rubble", rockMesh, mats.RubbleStone,
                        hitPos - hitNormal * 0.03f, baseRot,
                        new Vector3(rockScale * 1.15f, rockScale * 0.72f, rockScale));
                    pieces++;

                    // Companion moss tuft
                    if (rng.NextDouble() < 0.65)
                    {
                        Vector3 mossOffset = new Vector3(((float)rng.NextDouble() - 0.5f) * 0.45f, -0.02f, ((float)rng.NextDouble() - 0.5f) * 0.45f);
                        float mossScale = 0.75f + (float)rng.NextDouble() * 0.65f;
                        SpawnPiece(parent, "MossTuft", kit.MossTuft, mats.MossFoliage,
                            hitPos + mossOffset,
                            Quaternion.FromToRotation(Vector3.up, hitNormal) * Quaternion.Euler(0f, (float)rng.NextDouble() * 360f, 0f),
                            Vector3.one * mossScale);
                        pieces++;
                    }
                }
            }

            return pieces;
        }

        // =====================================================================
        // 2D Past World Road Dressing (Front cornice/arches + Background rails)
        // =====================================================================

        private int DressPlatform2D(Collider2D col2D, ActTheme act, RoadMeshKit kit, RoadMaterialSet mats, Transform parent)
        {
            var segments = ExtractTopSegments2D(col2D);
            if (segments.Count == 0) return 0;

            float baseZ = col2D.transform.position.z;
            // Camera2D looks along +Z, so smaller Z is foreground and larger Z is background (behind the player)
            float frontZ = baseZ - 0.16f;
            float backZ = baseZ + 0.36f;
            int pieces = 0;

            var rng = new System.Random(unchecked(randomSeed * 911 ^ col2D.name.GetHashCode() ^ Mathf.RoundToInt(col2D.bounds.center.x * 10f)));

            foreach (var seg in segments)
            {
                Vector2 dir = seg.End - seg.Start;
                float length = dir.magnitude;
                if (length < 0.75f) continue;

                Vector2 tangent = dir / length;
                Vector2 normal2D = new Vector2(-tangent.y, tangent.x);
                if (normal2D.y < 0f) normal2D = -normal2D;
                float slopeAngle = Mathf.Atan2(tangent.y, tangent.x) * Mathf.Rad2Deg;
                Quaternion slopeRot = Quaternion.Euler(0f, 0f, slopeAngle);

                bool isTinyPad = length < 3.8f;

                // 1. Clean intact beveled front lip curbstones along the walkable top edge
                if (addCurbstones)
                {
                    float step = Mathf.Clamp(1.45f / Mathf.Max(0.6f, density), 1.05f, 1.9f);
                    int count = Mathf.Max(1, Mathf.FloorToInt(length / step));
                    float actualStep = length / count;

                    for (int i = 0; i < count; i++)
                    {
                        float t = (i + 0.5f) / count;
                        Vector2 p2 = Vector2.Lerp(seg.Start, seg.End, t);
                        float hVar = 0.54f + (float)rng.NextDouble() * 0.08f;
                        Vector3 pos = new Vector3(p2.x, p2.y - 0.12f, frontZ);
                        SpawnPiece(parent, "Curb2D", kit.BeveledCurb, mats.CurbStone, pos, slopeRot,
                            new Vector3(actualStep * 0.96f, hVar, 0.42f));
                        pieces++;
                    }
                }

                // 2. Warm ornamental fascia runner ribbon just below the walkable edge (Red carpet / Brass / Gold)
                if (addCenterRunner && length >= 2.6f)
                {
                    Vector2 mid = (seg.Start + seg.End) * 0.5f;
                    Vector3 pos = new Vector3(mid.x, mid.y - 0.02f, frontZ - 0.06f);
                    SpawnPiece(parent, "TrimRibbon2D", kit.TrimRail, mats.RunnerCenter, pos, slopeRot,
                        new Vector3(length * 0.97f, 0.75f, 0.55f));
                    pieces++;
                }

                // 3. Background intact carved balustrade & glowing lanterns (placed at +Z behind player so never blocks view!)
                if (addBollardsAndRails && !isTinyPad && length >= 4.2f)
                {
                    float postSpacing = Mathf.Clamp(4.6f / Mathf.Max(0.6f, density), 3.4f, 6.8f);
                    int postCount = Mathf.Max(2, Mathf.FloorToInt((length - 0.9f) / postSpacing) + 1);

                    Vector3? prevRail = null;
                    for (int i = 0; i < postCount; i++)
                    {
                        float t = postCount == 1 ? 0.5f : Mathf.Lerp(0.45f / length, 1f - 0.45f / length, i / (float)(postCount - 1));
                        Vector2 p2 = Vector2.Lerp(seg.Start, seg.End, t);
                        Vector3 postPos = new Vector3(p2.x, p2.y - 0.03f, backZ);

                        SpawnPiece(parent, "Bollard2D", kit.CarvedBollard, mats.PillarStone, postPos, Quaternion.identity,
                            new Vector3(0.88f, 0.92f, 0.62f));
                        pieces++;

                        Vector3 railAnchor = postPos + Vector3.up * 0.68f;
                        if (prevRail.HasValue)
                        {
                            Vector3 a = prevRail.Value;
                            Vector3 c = railAnchor;
                            Vector3 delta = c - a;
                            float dist = delta.magnitude;
                            if (dist > 0.5f)
                            {
                                Quaternion rRot = Quaternion.FromToRotation(Vector3.right, delta.normalized);
                                Material railMat = act == ActTheme.Act2Workshop || act == ActTheme.Act4Finale ? mats.TrimMetal : mats.CurbStone;
                                SpawnPiece(parent, "Rail2D", kit.TrimRail, railMat, (a + c) * 0.5f, rRot,
                                    new Vector3(dist - 0.2f, 0.85f, 0.55f));
                                pieces++;
                            }
                        }
                        prevRail = railAnchor;

                        if (addWayfindingLanterns && i % 2 == 0)
                        {
                            SpawnPiece(parent, "Lantern2D", kit.LanternFinial, mats.LanternGlow,
                                postPos + Vector3.up * 0.93f, Quaternion.identity, Vector3.one * 0.78f);
                            pieces++;
                        }
                    }
                }

                // 4. Underside storybook architectural corbels
                if (addUndersideCorbels)
                {
                    float corbelStep = isTinyPad ? length : Mathf.Clamp(4.6f / Mathf.Max(0.6f, density), 3.4f, 6.2f);
                    int cCount = isTinyPad ? 1 : Mathf.Max(2, Mathf.FloorToInt((length - 0.8f) / corbelStep) + 1);
                    for (int i = 0; i < cCount; i++)
                    {
                        float t = cCount == 1 ? 0.5f : Mathf.Lerp(0.45f / length, 1f - 0.45f / length, i / (float)(cCount - 1));
                        Vector2 p2 = Vector2.Lerp(seg.Start, seg.End, t);
                        float underY = Mathf.Min(p2.y - 0.28f, col2D.bounds.min.y + 0.14f);
                        Vector3 pos = new Vector3(p2.x, underY, baseZ - 0.04f);
                        SpawnPiece(parent, "Corbel2D", kit.BridgeCorbel, mats.UndersideArch, pos, Quaternion.identity,
                            new Vector3(isTinyPad ? Mathf.Clamp(length * 0.6f, 0.8f, 1.8f) : 1.05f, 0.85f, 0.45f));
                        pieces++;
                    }
                }
            }

            return pieces;
        }

        // =====================================================================
        // Geometry Sampling & Utility Helpers
        // =====================================================================

        private struct Segment2D
        {
            public Vector2 Start;
            public Vector2 End;
        }

        private static bool TrySampleCollider3D(Collider col, float x, float z, out Vector3 hitPos, out Vector3 hitNormal)
        {
            Bounds b = col.bounds;
            float rayStartY = b.max.y + 0.6f;
            float rayLen = b.size.y + 1.4f;
            var ray = new Ray(new Vector3(x, rayStartY, z), Vector3.down);
            if (col.Raycast(ray, out RaycastHit hit, rayLen))
            {
                if (Vector3.Angle(hit.normal, Vector3.up) <= MaxWalkableSlopeDeg)
                {
                    hitPos = hit.point;
                    hitNormal = hit.normal;
                    return true;
                }
            }
            hitPos = default;
            hitNormal = Vector3.up;
            return false;
        }

        private static List<Segment2D> ExtractTopSegments2D(Collider2D col2D)
        {
            var result = new List<Segment2D>();

            if (col2D is BoxCollider2D box)
            {
                Vector2 half = box.size * 0.5f;
                Vector2 c = box.offset;
                Vector3 tl = box.transform.TransformPoint(new Vector3(c.x - half.x, c.y + half.y, 0f));
                Vector3 tr = box.transform.TransformPoint(new Vector3(c.x + half.x, c.y + half.y, 0f));
                Vector2 a = new Vector2(tl.x, tl.y);
                Vector2 b = new Vector2(tr.x, tr.y);
                if (a.x > b.x) (a, b) = (b, a);
                Vector2 dir = (b - a).normalized;
                Vector2 n = new Vector2(-dir.y, dir.x);
                if (Vector2.Angle(n, Vector2.up) <= MaxWalkableSlopeDeg)
                {
                    result.Add(new Segment2D { Start = a, End = b });
                }
                return result;
            }

            if (col2D is PolygonCollider2D poly)
            {
                Vector2 off = poly.offset;
                for (int p = 0; p < poly.pathCount; p++)
                {
                    Vector2[] pts = poly.GetPath(p);
                    if (pts == null || pts.Length < 2) continue;

                    // Compute signed area in world space to know outward normal direction
                    Vector2[] w = new Vector2[pts.Length];
                    for (int i = 0; i < pts.Length; i++)
                    {
                        Vector3 wp = poly.transform.TransformPoint(pts[i] + off);
                        w[i] = new Vector2(wp.x, wp.y);
                    }

                    float area = 0f;
                    for (int i = 0; i < w.Length; i++)
                    {
                        Vector2 p1 = w[i];
                        Vector2 p2 = w[(i + 1) % w.Length];
                        area += (p1.x * p2.y - p2.x * p1.y);
                    }
                    bool ccw = area > 0f;

                    for (int i = 0; i < w.Length; i++)
                    {
                        Vector2 p1 = w[i];
                        Vector2 p2 = w[(i + 1) % w.Length];
                        Vector2 edge = p2 - p1;
                        if (edge.magnitude < 0.65f) continue;

                        // Outward normal for CCW polygon is (edge.y, -edge.x); for CW is (-edge.y, edge.x)
                        Vector2 n = ccw
                            ? new Vector2(edge.y, -edge.x).normalized
                            : new Vector2(-edge.y, edge.x).normalized;

                        if (n.y > 0.1f && Vector2.Angle(n, Vector2.up) <= MaxWalkableSlopeDeg)
                        {
                            Vector2 s = p1.x <= p2.x ? p1 : p2;
                            Vector2 e = p1.x <= p2.x ? p2 : p1;
                            result.Add(new Segment2D { Start = s, End = e });
                        }
                    }
                }
                return result;
            }

            // Generic fallback for EdgeCollider2D / CompositeCollider2D
            Bounds bnd = col2D.bounds;
            result.Add(new Segment2D
            {
                Start = new Vector2(bnd.min.x, bnd.max.y),
                End = new Vector2(bnd.max.x, bnd.max.y)
            });
            return result;
        }

        private static void SpawnPiece(
            Transform parent, string name, Mesh mesh, Material mat,
            Vector3 worldPos, Quaternion worldRot, Vector3 scale)
        {
            var go = new GameObject(name);
            go.layer = 0; // Default layer: never interferes with Ground (6) or Wall (8) probes
            go.isStatic = true;
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(worldPos, worldRot);
            go.transform.localScale = scale;

            var mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
        }

        private static ActTheme DetectAct(Transform tr)
        {
            Transform cur = tr;
            while (cur != null)
            {
                string n = cur.name;
                if (n.IndexOf("Act_01", StringComparison.OrdinalIgnoreCase) >= 0) return ActTheme.Act1Welcome;
                if (n.IndexOf("Act_02", StringComparison.OrdinalIgnoreCase) >= 0) return ActTheme.Act2Workshop;
                if (n.IndexOf("Act_03", StringComparison.OrdinalIgnoreCase) >= 0) return ActTheme.Act3Archives;
                if (n.IndexOf("Act_04", StringComparison.OrdinalIgnoreCase) >= 0) return ActTheme.Act4Finale;
                cur = cur.parent;
            }

            float x = tr.position.x;
            if (x < 228f) return ActTheme.Act1Welcome;
            if (x < 540f) return ActTheme.Act2Workshop;
            if (x < 662f) return ActTheme.Act3Archives;
            return ActTheme.Act4Finale;
        }

        private static bool IsUnderWorld(Transform tr, string worldRootName)
        {
            Transform cur = tr;
            while (cur != null)
            {
                if (cur.name == worldRootName) return true;
                cur = cur.parent;
            }
            return false;
        }

        private static bool IsUnderGeneratedRoot(Transform tr)
        {
            Transform cur = tr;
            while (cur != null)
            {
                if (cur.name == GeneratedRootName) return true;
                cur = cur.parent;
            }
            return false;
        }

        private static GameObject FindGeneratedRoot(Scene scene)
        {
            foreach (var r in scene.GetRootGameObjects())
            {
                if (r.name == GeneratedRootName) return r;
            }
            return null;
        }

        private static GameObject GetOrCreateGeneratedRoot(Scene scene)
        {
            GameObject existing = FindGeneratedRoot(scene);
            if (existing != null) return existing;
            var go = new GameObject(GeneratedRootName);
            SceneManager.MoveGameObjectToScene(go, scene);
            Undo.RegisterCreatedObjectUndo(go, "Create RoadDressing_Auto");
            return go;
        }

        private static string BucketName(bool is3D, ActTheme act)
        {
            return $"{(is3D ? "3D" : "2D")}_Act{(int)act + 1}";
        }

        private static Transform GetOrCreateBucket(Transform root, bool is3D, ActTheme act)
        {
            string name = BucketName(is3D, act);
            Transform t = root.Find(name);
            if (t != null) return t;
            return CreateChild(root, name).transform;
        }

        private static GameObject CreateChild(Transform parent, string name)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            Undo.RegisterCreatedObjectUndo(go, "Create " + name);
            return go;
        }

        private static bool RemoveExistingChild(Transform parent, string name)
        {
            Transform existing = parent.Find(name);
            if (existing == null) return false;
            Undo.DestroyObjectImmediate(existing.gameObject);
            return true;
        }

        private static string MakeSegmentName(GameObject target)
        {
            Vector3 p = target.transform.position;
            return $"{target.name}_{p.x:F1}_{p.y:F1}_{p.z:F1}";
        }
    }
}
