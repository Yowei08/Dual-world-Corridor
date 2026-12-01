using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Timeworn.EditorTools.RoadDressing
{
    /// <summary>
    /// Level designer tool: encloses each indoor chamber tightly on all 4 sides
    /// (front/back archway walls + left/right perimeter side walls + corner piers)
    /// while automatically avoiding overlap with existing scene models.
    /// - 3D Reality World: crumbling ruined archways, jagged broken walls, center breaches, weathered piers.
    /// - 2D Past World: pristine intact archway cutaways and ornate twin-arch chamber background walls.
    /// Open via: Tools -> 关卡房间隔断墙
    /// </summary>
    internal sealed class RoomPartitionWindow : EditorWindow
    {
        private const string GeneratedRootName = "RoomPartitions_Auto";
        private const string RoadDressingRootName = "RoadDressing_Auto";
        private const string FbxAssetPath = RoadDressingAssetFactory.AssetRoot + "/FBX/RoomPartition_Kit.fbx";
        private const int GroundLayer = 6;
        private const int WallLayer = 8;

        private sealed class PartitionMeshes
        {
            // Intact (2D Past + optional doors/screens)
            public Mesh IntactArchway;
            public Mesh IntactHeader;
            public Mesh IntactWingWall;
            public Mesh IntactSideWall2D;
            public Mesh AjarDoorLeaf;
            public Mesh VestibuleScreen;

            // Ruined (3D Reality)
            public Mesh RuinedArchway3D;
            public Mesh RuinedHeader3D;
            public Mesh RuinedWallHigh3D;
            public Mesh RuinedWallBreach3D;
            public Mesh RuinedCornerPier3D;
        }

        [Serializable]
        private struct RoomZone
        {
            public bool Enabled;
            public string Label;
            public ActTheme Act;
            public float StartX;
            public float EndX;
            public float FallbackY;
            public bool EncloseSides;
            public bool BuildStartDivider;
            public bool BuildEndDivider;
            public bool UseSightlineScreen;
            public bool UseAjarDoors;
            public float MaxHalfWidthZ;

            public RoomZone(
                string label, ActTheme act, float startX, float endX, float y,
                bool encloseSides, bool buildStart, bool buildEnd,
                bool screen, bool doors, float maxHalfWidthZ = 14.5f)
            {
                Enabled = true;
                Label = label;
                Act = act;
                StartX = startX;
                EndX = endX;
                FallbackY = y;
                EncloseSides = encloseSides;
                BuildStartDivider = buildStart;
                BuildEndDivider = buildEnd;
                UseSightlineScreen = screen;
                UseAjarDoors = doors;
                MaxHalfWidthZ = maxHalfWidthZ;
            }
        }

        private sealed class SceneOverlapChecker
        {
            private readonly List<Bounds> smallBoxes = new List<Bounds>();
            private readonly List<Vector3> largeMeshSampleVerts = new List<Vector3>();
            private readonly List<Bounds> largeMeshBounds = new List<Bounds>();

            public SceneOverlapChecker(Scene scene)
            {
                foreach (var root in scene.GetRootGameObjects())
                {
                    if (root.name == GeneratedRootName || root.name == RoadDressingRootName || root.name == "Center")
                    {
                        continue;
                    }

                    foreach (var mr in root.GetComponentsInChildren<MeshRenderer>(false))
                    {
                        if (!mr.enabled) continue;
                        if (mr.gameObject.layer == GroundLayer) continue;

                        string n = mr.name;
                        if (n.IndexOf("Player", StringComparison.OrdinalIgnoreCase) >= 0 ||
                            n.IndexOf("Cloud", StringComparison.OrdinalIgnoreCase) >= 0 ||
                            n.IndexOf("Sky", StringComparison.OrdinalIgnoreCase) >= 0 ||
                            n.IndexOf("Horizon", StringComparison.OrdinalIgnoreCase) >= 0 ||
                            n.IndexOf("Sun", StringComparison.OrdinalIgnoreCase) >= 0 ||
                            n.IndexOf("Mist", StringComparison.OrdinalIgnoreCase) >= 0)
                        {
                            continue;
                        }

                        Bounds b = mr.bounds;
                        if (b.size.x < 0.25f && b.size.y < 0.25f && b.size.z < 0.25f) continue;

                        // Separate small/medium individual props from huge combined multi-room meshes
                        if (b.size.x <= 22f && b.size.z <= 22f)
                        {
                            smallBoxes.Add(b);
                        }
                        else if (mr.TryGetComponent<MeshFilter>(out var mf) && mf.sharedMesh != null && mf.sharedMesh.isReadable)
                        {
                            largeMeshBounds.Add(b);
                            Vector3[] verts = mf.sharedMesh.vertices;
                            Transform tr = mr.transform;
                            int stride = Mathf.Max(1, verts.Length / 1800);
                            for (int i = 0; i < verts.Length; i += stride)
                            {
                                largeMeshSampleVerts.Add(tr.TransformPoint(verts[i]));
                            }
                        }
                    }
                }
            }

            /// <summary>
            /// Checks if a proposed wall volume (raised above floorY + 0.9m) collides with any
            /// original non-ground scene architecture, gate, pillar, or mechanism.
            /// </summary>
            public bool OverlapsExistingModel(Bounds proposedWorldBounds, float floorY, float clearanceShrink)
            {
                // Ignore floor contact zone so resting on ground slabs never triggers a false overlap
                float minY = Mathf.Max(proposedWorldBounds.min.y, floorY + 0.95f);
                if (minY >= proposedWorldBounds.max.y - 0.2f) return false;

                Vector3 min = new Vector3(
                    proposedWorldBounds.min.x + clearanceShrink,
                    minY,
                    proposedWorldBounds.min.z + clearanceShrink);
                Vector3 max = new Vector3(
                    proposedWorldBounds.max.x - clearanceShrink,
                    proposedWorldBounds.max.y - clearanceShrink,
                    proposedWorldBounds.max.z - clearanceShrink);
                if (min.x >= max.x || min.y >= max.y || min.z >= max.z) return false;

                var test = new Bounds();
                test.SetMinMax(min, max);

                for (int i = 0; i < smallBoxes.Count; i++)
                {
                    if (test.Intersects(smallBoxes[i]))
                    {
                        return true;
                    }
                }

                // Quick reject against large combined meshes, then test sampled world vertices
                bool nearLarge = false;
                for (int i = 0; i < largeMeshBounds.Count; i++)
                {
                    if (test.Intersects(largeMeshBounds[i]))
                    {
                        nearLarge = true;
                        break;
                    }
                }
                if (!nearLarge) return false;

                int hitVerts = 0;
                for (int i = 0; i < largeMeshSampleVerts.Count; i++)
                {
                    if (test.Contains(largeMeshSampleVerts[i]))
                    {
                        hitVerts++;
                        if (hitVerts >= 2) return true;
                    }
                }

                return false;
            }
        }

        private RoomZone[] rooms;

        [SerializeField] private bool generate3D = true;
        [SerializeField] private bool generate2D = true;
        [SerializeField] private bool avoidExistingModels = true;
        [SerializeField] private bool addWingWallColliders = true;
        [SerializeField] private bool enableAjarDoors = true;
        [SerializeField] private bool enableSightlineScreens = true;
        [SerializeField] private float breachChance3D = 0.35f;
        [SerializeField] private float doorOpenAngleDeg = 66f;
        [SerializeField] private float wallPaddingZ = 0.45f;
        [SerializeField] private float overlapMargin = 0.22f;
        [SerializeField] private int randomSeed = 404;

        private Vector2 scroll;
        private string lastReport = "准备就绪。工具会按每个小房间地面实际宽度紧紧围合（3D 破损残垣 / 2D 完好拱廊内墙），并自动跳过会与原有模型重合的位置。";

        [MenuItem("Tools/关卡房间隔断墙")]
        private static void Open()
        {
            var win = GetWindow<RoomPartitionWindow>("关卡房间隔断墙");
            win.minSize = new Vector2(490, 610);
        }

        private void OnEnable()
        {
            if (rooms == null || rooms.Length == 0)
            {
                ResetDefaultRooms();
            }
        }

        private void ResetDefaultRooms()
        {
            rooms = new[]
            {
                // Act 1 · Welcome (indoor chambers tightly enclosed, skybridge/conservatory left open)
                new RoomZone("1-1 迎宾入口前厅",   ActTheme.Act1Welcome,  -33.5f, -11.9f, -0.6f, true,  false, true,  false, true,  10.5f),
                new RoomZone("1-2 红毯中庭",       ActTheme.Act1Welcome,  -11.9f,  16.0f, -0.6f, true,  false, true,  false, false, 11.5f),
                new RoomZone("1-3 生态树桥庭",     ActTheme.Act1Welcome,   16.0f,  47.5f,  0.5f, true,  false, true,  true,  true,  11.5f),
                new RoomZone("1-4 守卫中庭",       ActTheme.Act1Welcome,   47.5f,  77.5f,  3.5f, true,  false, true,  false, true,  13.5f),
                new RoomZone("1-5 观景长廊与齿轮厅", ActTheme.Act1Welcome, 77.5f, 139.5f,  3.5f, true,  false, true,  false, false, 15.5f),

                // Act 2 · Workshop (chambers enclosed; cloud leaps 380-432 and cliff suspension 465-539 stay open!)
                new RoomZone("2-1 配重砍链大厅",   ActTheme.Act2Workshop, 230.0f, 252.0f,  5.6f, true,  true,  true,  false, true,  12.5f),
                new RoomZone("2-2 回响钟庭",       ActTheme.Act2Workshop, 252.0f, 296.0f,  6.4f, true,  false, true,  true,  true,  14.5f),
                new RoomZone("2-3 装配与棱镜画廊", ActTheme.Act2Workshop, 296.0f, 380.0f,  6.5f, true,  false, true,  false, true,  13.5f),
                new RoomZone("2-4 残影踏板厅",     ActTheme.Act2Workshop, 432.0f, 465.0f, 10.2f, true,  true,  true,  false, false, 12.5f),

                // Act 3 · Archives
                new RoomZone("3-1 激光与树桥圣殿", ActTheme.Act3Archives, 539.5f, 581.5f, 15.0f, true,  true,  true,  true,  true,  12.5f),
                new RoomZone("3-2 档案阅览与封印厅", ActTheme.Act3Archives, 581.5f, 659.0f, 18.5f, true,  false, true,  false, false, 14.5f),

                // Act 4 · Finale (prep hall & final altar enclosed; Boss bell arena & star leaps stay grand open!)
                new RoomZone("4-1 终局前庭",       ActTheme.Act4Finale,   659.0f, 696.0f, 18.5f, true,  false, true,  false, true,  11.5f),
                new RoomZone("4-2 星坛终局圣殿",   ActTheme.Act4Finale,   860.5f, 900.0f, 24.0f, true,  true,  false, false, false, 11.5f),
            };
        }

        private void OnGUI()
        {
            if (rooms == null || rooms.Length == 0) ResetDefaultRooms();

            scroll = EditorGUILayout.BeginScrollView(scroll);

            EditorGUILayout.LabelField("《时痕拼图》小房间四面围合 & 隔断墙工具", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox(
                "• 贴合房间真实宽度：自动测量每个小房间内 Ground 地面的实际 Z 范围，横墙不再超宽悬空。\n" +
                "• 3D 破败 vs 2D 完好：3D 使用崩裂拱门 + 锯齿残墙 + 中部塌方缺口墙 + 崩角转角柱；2D 使用完好双拱内墙 + 完好顶部剖面过梁。\n" +
                "• 自动防重合：生成前扫描原有建筑、门框与柱子，凡会重叠的墙段自动跳过，避免穿模与闪面。",
                MessageType.Info);

            bool hasFbx = File.Exists(FbxAssetPath);
            if (!hasFbx)
            {
                EditorGUILayout.HelpBox("未找到 Assets/Art/RoadDressing/FBX/RoomPartition_Kit.fbx。", MessageType.Error);
            }

            EditorGUILayout.Space(6);
            EditorGUILayout.LabelField("1. 全局风格与安全选项", EditorStyles.boldLabel);
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    generate3D = EditorGUILayout.ToggleLeft("生成 3D 破损残垣房间", generate3D);
                    generate2D = EditorGUILayout.ToggleLeft("生成 2D 完好绘本房间", generate2D);
                }
                avoidExistingModels = EditorGUILayout.ToggleLeft("自动防重合：跳过与原有建筑/门框/柱子重叠的墙块（强烈推荐）", avoidExistingModels);
                addWingWallColliders = EditorGUILayout.ToggleLeft("给 3D 实心墙体加 Wall 层碰撞体（门洞通道保持畅通）", addWingWallColliders);
                enableAjarDoors = EditorGUILayout.ToggleLeft("关键房间入口加半开仪式双门", enableAjarDoors);
                enableSightlineScreens = EditorGUILayout.ToggleLeft("宽厅入口加 3D 玄关屏风（彻底打断直望终点）", enableSightlineScreens);

                EditorGUILayout.Space(3);
                breachChance3D = EditorGUILayout.Slider("3D 侧墙塌方大缺口比例", breachChance3D, 0f, 0.8f);
                doorOpenAngleDeg = EditorGUILayout.Slider("半开门扇角度 (°)", doorOpenAngleDeg, 52f, 82f);
                wallPaddingZ = EditorGUILayout.Slider("侧墙外扩留边 (m)", wallPaddingZ, 0f, 2.0f);
                overlapMargin = EditorGUILayout.Slider("防重合收缩容差 (m)", overlapMargin, 0.05f, 0.6f);
                randomSeed = EditorGUILayout.IntField("随机种子", randomSeed);
            }

            EditorGUILayout.Space(8);
            using (new EditorGUILayout.HorizontalScope())
            {
                EditorGUILayout.LabelField("2. 室内小房间围合清单（自动避开天桥/云海/Boss大场）", EditorStyles.boldLabel);
                if (GUILayout.Button("全选", GUILayout.Width(42))) SetAllEnabled(true);
                if (GUILayout.Button("全不选", GUILayout.Width(52))) SetAllEnabled(false);
                if (GUILayout.Button("重置", GUILayout.Width(42))) ResetDefaultRooms();
            }

            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                for (int i = 0; i < rooms.Length; i++)
                {
                    var r = rooms[i];
                    using (new EditorGUILayout.HorizontalScope())
                    {
                        r.Enabled = EditorGUILayout.Toggle(r.Enabled, GUILayout.Width(18));
                        EditorGUILayout.LabelField(r.Label, GUILayout.Width(135));
                        EditorGUILayout.LabelField("X:", GUILayout.Width(16));
                        r.StartX = EditorGUILayout.FloatField(r.StartX, GUILayout.Width(48));
                        EditorGUILayout.LabelField("~", GUILayout.Width(12));
                        r.EndX = EditorGUILayout.FloatField(r.EndX, GUILayout.Width(48));
                        r.EncloseSides = GUILayout.Toggle(r.EncloseSides, "侧墙", "Button", GUILayout.Width(38));
                        r.UseSightlineScreen = GUILayout.Toggle(r.UseSightlineScreen, "屏风", "Button", GUILayout.Width(38));
                        if (GUILayout.Button("看", GUILayout.Width(28)))
                        {
                            FocusPosition((r.StartX + r.EndX) * 0.5f, r.FallbackY + 2f, generate3D ? 0f : 200f);
                        }
                    }
                    rooms[i] = r;
                }
            }

            EditorGUILayout.Space(10);
            using (new EditorGUI.DisabledScope(!hasFbx || EditorApplication.isPlayingOrWillChangePlaymode))
            {
                GUI.backgroundColor = new Color(0.55f, 0.90f, 0.62f);
                if (GUILayout.Button("一键修复手动调墙后的碰撞体（清理空气墙 & 绑定到当前墙位）", GUILayout.Height(36)))
                {
                    SyncCollidersToCurrentWalls();
                }
                GUI.backgroundColor = new Color(0.55f, 0.86f, 0.96f);
                EditorGUILayout.Space(4);
                if (GUILayout.Button("一键生成 / 刷新全部小房间围墙与隔断", GUILayout.Height(30)))
                {
                    Scene cur = SceneManager.GetActiveScene();
                    if (FindGeneratedRoot(cur) == null ||
                        EditorUtility.DisplayDialog(
                            "确认覆盖现有隔墙？",
                            "场景中已存在 RoomPartitions_Auto。重新生成会清空你手动调整过的墙壁位置，确认继续吗？\n\n（如果只是想修复手动挪动后的碰撞体，请点上方绿色按钮）",
                            "确认重新生成", "取消"))
                    {
                        GenerateAllRooms();
                    }
                }
                GUI.backgroundColor = Color.white;

                EditorGUILayout.Space(4);
                using (new EditorGUILayout.HorizontalScope())
                {
                    if (GUILayout.Button("仅在当前选中位置加一道紧凑隔墙", GUILayout.Height(26)))
                    {
                        AddCompactDividerAtSelection();
                    }
                    if (GUILayout.Button("一键清空全部隔墙", GUILayout.Height(26), GUILayout.Width(135)))
                    {
                        if (EditorUtility.DisplayDialog("确认清空全部隔墙？", "将删除整个 RoomPartitions_Auto（支持 Ctrl+Z 撤销）。", "确认清空", "取消"))
                        {
                            ClearAllPartitions();
                        }
                    }
                }
            }

            EditorGUILayout.Space(8);
            EditorGUILayout.HelpBox(lastReport, MessageType.None);
            EditorGUILayout.EndScrollView();
        }

        private void SetAllEnabled(bool val)
        {
            for (int i = 0; i < rooms.Length; i++)
            {
                var r = rooms[i];
                r.Enabled = val;
                rooms[i] = r;
            }
        }

        // =====================================================================
        // Generation Orchestration
        // =====================================================================

        private void GenerateAllRooms()
        {
            Scene scene = SceneManager.GetActiveScene();
            if (!scene.IsValid() || !scene.isLoaded)
            {
                lastReport = "请先打开 Map1_Whitebox_Flow_v2 场景。";
                return;
            }

            if (!TryLoadPartitionMeshes(out PartitionMeshes meshes))
            {
                lastReport = "加载 RoomPartition_Kit.fbx 失败，请等待 Unity 完成最新 FBX 导入后再点一次。";
                return;
            }

            RoadDressingAssetFactory.GetMaterialSet(ActTheme.Act1Welcome, true);
            var groundColliders3D = Collect3DGroundColliders(scene);
            SceneOverlapChecker overlap = avoidExistingModels ? new SceneOverlapChecker(scene) : null;

            Undo.IncrementCurrentGroup();
            int undoGroup = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName("Generate Room Enclosures");

            GameObject existing = FindGeneratedRoot(scene);
            if (existing != null)
            {
                Undo.DestroyObjectImmediate(existing);
            }

            var root = new GameObject(GeneratedRootName);
            SceneManager.MoveGameObjectToScene(root, scene);
            Undo.RegisterCreatedObjectUndo(root, "Create RoomPartitions_Auto");

            int builtPieces = 0;
            int skippedOverlaps = 0;
            int roomCount = 0;
            var builtDividerXs3D = new HashSet<int>();
            var builtDividerXs2D = new HashSet<int>();

            try
            {
                for (int i = 0; i < rooms.Length; i++)
                {
                    var r = rooms[i];
                    if (!r.Enabled) continue;

                    EditorUtility.DisplayProgressBar("正在围合小房间...", r.Label, (float)i / rooms.Length);
                    roomCount++;

                    // Measure exact tight Z width of this room from its real Ground colliders!
                    MeasureRoomWidthZ(groundColliders3D, r.StartX, r.EndX, r.MaxHalfWidthZ, out float roomMinZ, out float roomMaxZ);
                    roomMinZ -= wallPaddingZ;
                    roomMaxZ += wallPaddingZ;

                    var roomGo = new GameObject($"Room_{i + 1:00}_{SanitizeName(r.Label)}");
                    roomGo.transform.SetParent(root.transform, false);
                    Undo.RegisterCreatedObjectUndo(roomGo, "Create " + roomGo.name);

                    var rng = new System.Random(unchecked(randomSeed * 313 ^ i * 97));

                    // --- 3D REALITY WORLD (Ruined, crumbling, tightly fitted) ---
                    if (generate3D)
                    {
                        var mats3D = RoadDressingAssetFactory.GetMaterialSet(r.Act, true);
                        var g3D = new GameObject("3D_RuinedEnclosure");
                        g3D.transform.SetParent(roomGo.transform, false);

                        if (r.BuildStartDivider && builtDividerXs3D.Add(Mathf.RoundToInt(r.StartX)))
                        {
                            BuildTransverseWall3D(g3D.transform, "StartDivider", r.StartX, r.FallbackY, roomMinZ, roomMaxZ,
                                r.Act, r.UseAjarDoors, r.UseSightlineScreen, meshes, mats3D, overlap, rng, ref builtPieces, ref skippedOverlaps);
                        }

                        if (r.BuildEndDivider && builtDividerXs3D.Add(Mathf.RoundToInt(r.EndX)))
                        {
                            BuildTransverseWall3D(g3D.transform, "EndDivider", r.EndX, r.FallbackY, roomMinZ, roomMaxZ,
                                r.Act, r.UseAjarDoors, r.UseSightlineScreen, meshes, mats3D, overlap, rng, ref builtPieces, ref skippedOverlaps);
                        }

                        if (r.EncloseSides)
                        {
                            BuildSideWalls3D(g3D.transform, r.StartX, r.EndX, r.FallbackY, roomMinZ, roomMaxZ,
                                meshes, mats3D, overlap, rng, ref builtPieces, ref skippedOverlaps);
                        }
                    }

                    // --- 2D PAST WORLD (Pristine, intact, ornate illustrated chamber!) ---
                    if (generate2D)
                    {
                        var mats2D = RoadDressingAssetFactory.GetMaterialSet(r.Act, false);
                        var g2D = new GameObject("2D_IntactChamber");
                        g2D.transform.SetParent(roomGo.transform, false);

                        if (r.BuildStartDivider && builtDividerXs2D.Add(Mathf.RoundToInt(r.StartX)))
                        {
                            BuildDivider2D(g2D.transform, "StartDivider2D", r.StartX, r.FallbackY, meshes, mats2D, overlap, ref builtPieces, ref skippedOverlaps);
                        }

                        if (r.BuildEndDivider && builtDividerXs2D.Add(Mathf.RoundToInt(r.EndX)))
                        {
                            BuildDivider2D(g2D.transform, "EndDivider2D", r.EndX, r.FallbackY, meshes, mats2D, overlap, ref builtPieces, ref skippedOverlaps);
                        }

                        if (r.EncloseSides)
                        {
                            BuildBackWall2D(g2D.transform, r.StartX, r.EndX, r.FallbackY, meshes, mats2D, overlap, ref builtPieces, ref skippedOverlaps);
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
            lastReport = $"完成！已围合 {roomCount} 个小房间，共生成 {builtPieces} 块墙体（3D 破败残垣 / 2D 完好内墙），防重合系统自动避让跳过了 {skippedOverlaps} 处原有模型区域。";
        }

        private void AddCompactDividerAtSelection()
        {
            Scene scene = SceneManager.GetActiveScene();
            GameObject sel = Selection.activeGameObject;
            if (sel == null || sel.scene != scene)
            {
                lastReport = "请先在 Hierarchy 或 Scene 里选中一个对象。";
                return;
            }

            if (!TryLoadPartitionMeshes(out PartitionMeshes meshes))
            {
                lastReport = "加载 RoomPartition_Kit.fbx 失败。";
                return;
            }

            RoadDressingAssetFactory.GetMaterialSet(ActTheme.Act1Welcome, true);
            var grounds = Collect3DGroundColliders(scene);
            SceneOverlapChecker overlap = avoidExistingModels ? new SceneOverlapChecker(scene) : null;
            Vector3 pos = sel.transform.position;
            ActTheme act = DetectActByX(pos.x);
            MeasureRoomWidthZ(grounds, pos.x - 6f, pos.x + 6f, 13f, out float minZ, out float maxZ);

            Undo.IncrementCurrentGroup();
            int undoGroup = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName("Add Compact Divider");

            GameObject root = FindGeneratedRoot(scene);
            if (root == null)
            {
                root = new GameObject(GeneratedRootName);
                SceneManager.MoveGameObjectToScene(root, scene);
                Undo.RegisterCreatedObjectUndo(root, "Create RoomPartitions_Auto");
            }

            int built = 0, skipped = 0;
            var rng = new System.Random(randomSeed ^ Mathf.RoundToInt(pos.x));
            if (generate3D)
            {
                var mats3D = RoadDressingAssetFactory.GetMaterialSet(act, true);
                BuildTransverseWall3D(root.transform, $"Custom3D_{sel.name}_{Mathf.RoundToInt(pos.x)}",
                    pos.x, pos.y, minZ - wallPaddingZ, maxZ + wallPaddingZ,
                    act, enableAjarDoors, enableSightlineScreens, meshes, mats3D, overlap, rng, ref built, ref skipped);
            }
            if (generate2D)
            {
                var mats2D = RoadDressingAssetFactory.GetMaterialSet(act, false);
                BuildDivider2D(root.transform, $"Custom2D_{sel.name}_{Mathf.RoundToInt(pos.x)}",
                    pos.x, pos.y, meshes, mats2D, overlap, ref built, ref skipped);
            }

            Undo.CollapseUndoOperations(undoGroup);
            EditorSceneManager.MarkSceneDirty(scene);
            lastReport = $"已在 {sel.name} (X={pos.x:F1}) 添加紧凑隔墙（宽 Z={minZ:F1}~{maxZ:F1}m），生成 {built} 块，避让跳过 {skipped} 处重叠。";
        }

        private void ClearAllPartitions()
        {
            Scene scene = SceneManager.GetActiveScene();
            GameObject root = FindGeneratedRoot(scene);
            if (root == null)
            {
                lastReport = "场景中当前没有 RoomPartitions_Auto。";
                return;
            }
            Undo.DestroyObjectImmediate(root);
            EditorSceneManager.MarkSceneDirty(scene);
            lastReport = "已清空全部 RoomPartitions_Auto 隔墙。";
        }

        /// <summary>
        /// Deletes all legacy sibling Col_* objects under RoomPartitions_Auto (fixing orphan/drifted
        /// invisible walls after manual editing) and attaches Wall-layer BoxColliders directly as
        /// children of each existing wall mesh so colliders always move/rotate/delete with the wall!
        /// </summary>
        private void SyncCollidersToCurrentWalls()
        {
            Scene scene = SceneManager.GetActiveScene();
            GameObject root = FindGeneratedRoot(scene);
            if (root == null)
            {
                lastReport = "场景中当前没有 RoomPartitions_Auto，无需修复。";
                return;
            }

            Undo.IncrementCurrentGroup();
            int undoGroup = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName("Sync Wall Colliders To Current Layout");

            // 1. Remove all existing old Col_* objects & stray BoxColliders under RoomPartitions_Auto
            var toDelete = new List<GameObject>();
            foreach (var tr in root.GetComponentsInChildren<Transform>(true))
            {
                if (tr == null || tr.gameObject == root) continue;
                if (tr.name.StartsWith("Col_", StringComparison.OrdinalIgnoreCase) &&
                    tr.GetComponent<MeshFilter>() == null)
                {
                    toDelete.Add(tr.gameObject);
                }
            }
            foreach (var go in toDelete)
            {
                if (go != null) Undo.DestroyObjectImmediate(go);
            }

            // 2. Attach clean local-space Wall (Layer 8) child colliders onto every active 3D wall mesh
            int syncedWalls = 0;
            int syncedArchways = 0;
            foreach (var mf in root.GetComponentsInChildren<MeshFilter>(false))
            {
                if (mf == null || mf.sharedMesh == null) continue;
                var mr = mf.GetComponent<MeshRenderer>();
                if (mr == null || !mr.enabled) continue;
                // Skip 2D Past walls (Z near 200) so 2D player walkway is never blocked
                if (mf.transform.position.z > 100f) continue;

                string meshName = mf.sharedMesh.name;
                string objName = mf.name;

                // Skip ajar doors so doorway stays comfortably passable
                if (meshName.IndexOf("DoorLeaf", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    objName.IndexOf("DoorLeaf", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    continue;
                }

                // Archways: place colliders ONLY on left pier, right pier, and upper lintel (keep 5.8m x 5.2m opening clear!)
                if (meshName.IndexOf("Archway", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    objName.IndexOf("Archway", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    AttachChildWallBox(mf.transform, "Col_Pier_L", new Vector3(0f, 3.0f, -3.58f), new Vector3(2.2f, 6.0f, 1.32f));
                    AttachChildWallBox(mf.transform, "Col_Pier_R", new Vector3(0f, 3.0f,  3.58f), new Vector3(2.2f, 6.0f, 1.32f));
                    AttachChildWallBox(mf.transform, "Col_ArchTop", new Vector3(0f, 5.95f, 0f),   new Vector3(2.1f, 0.9f, 6.6f));
                    syncedArchways++;
                    continue;
                }

                // Solid walls, headers, corner piers, screens: fit local BoxCollider cleanly to mesh local bounds
                Bounds lb = mf.sharedMesh.bounds;
                Vector3 sz = lb.size;
                // Slight inset so rubble base scatter doesn't create overly wide snag boxes
                Vector3 fittedSize = new Vector3(
                    Mathf.Max(0.4f, Mathf.Min(sz.x, 2.2f)),
                    Mathf.Max(0.5f, sz.y),
                    Mathf.Max(0.4f, sz.z * 0.96f));
                AttachChildWallBox(mf.transform, "Col_AutoFit", lb.center, fittedSize);
                syncedWalls++;
            }

            Undo.CollapseUndoOperations(undoGroup);
            EditorSceneManager.MarkSceneDirty(scene);
            lastReport = $"碰撞体同步完成！已清理 {toDelete.Count} 个旧残留/错位空气墙，并按你当前的手动排版重新绑定了 {syncedWalls} 块实心墙 + {syncedArchways} 座拱门（门洞净空已保留，支持 Ctrl+Z 撤销）。";
        }

        private static void AttachChildWallBox(Transform wallParent, string name, Vector3 localCenter, Vector3 localSize)
        {
            var go = new GameObject(name);
            go.layer = WallLayer;
            go.isStatic = true;
            go.transform.SetParent(wallParent, false);
            go.transform.localPosition = localCenter;
            go.transform.localRotation = Quaternion.identity;
            go.transform.localScale = Vector3.one;
            var box = go.AddComponent<BoxCollider>();
            box.size = localSize;
            Undo.RegisterCreatedObjectUndo(go, "Attach " + name);
        }

        // =====================================================================
        // 3D Ruined Transverse Wall (Tightly Fitted to [minZ .. maxZ]!)
        // =====================================================================

        private void BuildTransverseWall3D(
            Transform parent, string name, float x, float fallbackY, float minZ, float maxZ,
            ActTheme act, bool useDoors, bool useScreen,
            PartitionMeshes m, RoadMaterialSet mats, SceneOverlapChecker overlap, System.Random rng,
            ref int built, ref int skipped)
        {
            float floorY = SampleFloorY(x, 0f, fallbackY);
            var group = new GameObject(name);
            group.transform.SetParent(parent, false);
            group.transform.position = new Vector3(x, floorY, 0f);
            Undo.RegisterCreatedObjectUndo(group, "Create " + name);

            // 1. Ruined Archway Portal (clear opening: Z = -2.95..+2.95, Y = 0..5.2)
            var archBounds = new Bounds(new Vector3(x, floorY + 3.2f, 0f), new Vector3(2.5f, 6.2f, 8.2f));
            bool archPlaced = TrySpawnChecked(group.transform, "RuinedArchway3D", m.RuinedArchway3D, mats.PillarStone,
                new Vector3(0f, -0.10f, 0f), Quaternion.identity, Vector3.one, archBounds, floorY, overlap, ref built, ref skipped);

            // 2. Ruined Sloped Header above the archway
            var hdrBounds = new Bounds(new Vector3(x, floorY + 8.6f, 0f), new Vector3(2.0f, 4.8f, 8.0f));
            TrySpawnChecked(group.transform, "RuinedHeader3D", m.RuinedHeader3D, mats.CurbStone,
                new Vector3(0f, 6.20f, 0f), Quaternion.identity, Vector3.one, hdrBounds, floorY, overlap, ref built, ref skipped);

            if (archPlaced && addWingWallColliders)
            {
                AddWallBoxCollider(group.transform, "Col_Header", new Vector3(0f, 8.6f, 0f), new Vector3(2.0f, 5.2f, 8.2f));
            }

            // 3. Tightly Fitted Ruined Wing Walls ONLY between Archway outer edge (±4.0m) and Room side walls (minZ/maxZ)!
            float archOuter = 4.0f;
            BuildRuinedWingSpan(group.transform, "Wing_R", x, floorY, archOuter, maxZ, m, mats, overlap, rng, ref built, ref skipped);
            BuildRuinedWingSpan(group.transform, "Wing_L", x, floorY, minZ, -archOuter, m, mats, overlap, rng, ref built, ref skipped);

            // 4. Weathered Corner Tower Piers anchoring the outer room corners
            foreach (float cz in new[] { minZ, maxZ })
            {
                var pierBounds = new Bounds(new Vector3(x, floorY + 4.5f, cz), new Vector3(2.1f, 9.0f, 2.1f));
                bool ok = TrySpawnChecked(group.transform, cz < 0 ? "CornerPier_L" : "CornerPier_R",
                    m.RuinedCornerPier3D, mats.PillarStone,
                    new Vector3(0f, -0.35f, cz), Quaternion.Euler(0f, cz < 0 ? 0f : 180f, 0f), Vector3.one,
                    pierBounds, floorY, overlap, ref built, ref skipped);
                if (ok && addWingWallColliders)
                {
                    AddWallBoxCollider(group.transform, "Col_Corner", new Vector3(0f, 4.5f, cz), new Vector3(2.0f, 9.0f, 2.0f));
                }
            }

            // 5. Optional Half-Open Doors (only if archway wasn't skipped by an existing gate!)
            if (archPlaced && enableAjarDoors && useDoors)
            {
                float angle = Mathf.Clamp(doorOpenAngleDeg, 52f, 82f);
                Material doorMat = act == ActTheme.Act2Workshop ? mats.TrimMetal : mats.RunnerCenter;
                SpawnDirect(group.transform, "DoorLeaf_R", m.AjarDoorLeaf, doorMat,
                    new Vector3(0.15f, -0.05f, 2.90f), Quaternion.Euler(0f, -angle, 0f), Vector3.one);
                SpawnDirect(group.transform, "DoorLeaf_L", m.AjarDoorLeaf, doorMat,
                    new Vector3(0.15f, -0.05f, -2.90f), Quaternion.Euler(0f, 180f + angle, 0f), Vector3.one);
                built += 2;
            }

            // 6. Optional 3D Sightline-Breaking Vestibule Screen inside wide rooms
            if (enableSightlineScreens && useScreen)
            {
                float sx = x + 4.8f;
                if (HasWideWalkableFloor3D(sx, floorY, 4.8f))
                {
                    float sfy = SampleFloorY(sx, 0f, floorY);
                    var scrBounds = new Bounds(new Vector3(sx, sfy + 3.0f, 0f), new Vector3(1.5f, 5.8f, 5.2f));
                    bool ok = TrySpawnChecked(group.transform, "VestibuleScreen3D", m.VestibuleScreen, mats.PillarStone,
                        new Vector3(4.8f, sfy - floorY - 0.08f, 0f), Quaternion.identity, Vector3.one,
                        scrBounds, sfy, overlap, ref built, ref skipped);
                    if (ok && addWingWallColliders)
                    {
                        AddWallBoxCollider(group.transform, "Col_Screen", new Vector3(4.8f, sfy - floorY + 2.8f, 0f), new Vector3(1.1f, 5.6f, 4.8f));
                    }
                }
            }
        }

        private void BuildRuinedWingSpan(
            Transform group, string prefix, float x, float floorY, float zStart, float zEnd,
            PartitionMeshes m, RoadMaterialSet mats, SceneOverlapChecker overlap, System.Random rng,
            ref int built, ref int skipped)
        {
            float span = zEnd - zStart;
            if (span < 1.2f) return;

            int segs = Mathf.Max(1, Mathf.RoundToInt(span / 5.8f));
            float segLen = span / segs;

            for (int i = 0; i < segs; i++)
            {
                float zc = zStart + (i + 0.5f) * segLen;
                bool useBreach = rng.NextDouble() < breachChance3D * 0.65;
                Mesh mesh = useBreach ? m.RuinedWallBreach3D : m.RuinedWallHigh3D;
                float scaleZ = segLen / 6.0f;
                float rotY = rng.NextDouble() < 0.5 ? 0f : 180f;

                var testBounds = new Bounds(new Vector3(x, floorY + 4.2f, zc), new Vector3(1.8f, 8.2f, segLen * 0.92f));
                bool ok = TrySpawnChecked(group, $"{prefix}_{i + 1}", mesh, mats.CurbStone,
                    new Vector3(0f, -0.35f, zc), Quaternion.Euler(0f, rotY, 0f), new Vector3(1f, 1f, scaleZ),
                    testBounds, floorY, overlap, ref built, ref skipped);

                if (ok && addWingWallColliders)
                {
                    AddWallBoxCollider(group, $"Col_{prefix}_{i + 1}", new Vector3(0f, 4.5f, zc), new Vector3(1.6f, 9.2f, segLen));
                }
            }
        }

        // =====================================================================
        // 3D Ruined Longitudinal Left & Right Side Enclosure Walls
        // =====================================================================

        private void BuildSideWalls3D(
            Transform parent, float startX, float endX, float fallbackY, float minZ, float maxZ,
            PartitionMeshes m, RoadMaterialSet mats, SceneOverlapChecker overlap, System.Random rng,
            ref int built, ref int skipped)
        {
            float innerStart = startX + 1.4f;
            float innerEnd = endX - 1.4f;
            float spanX = innerEnd - innerStart;
            if (spanX < 2.2f) return;

            int segs = Mathf.Max(1, Mathf.RoundToInt(spanX / 5.9f));
            float segLen = spanX / segs;

            var sideGroup = new GameObject("SideWalls3D");
            sideGroup.transform.SetParent(parent, false);

            foreach (bool isLeft in new[] { true, false })
            {
                float z = isLeft ? minZ : maxZ;
                string tag = isLeft ? "SideL" : "SideR";

                for (int i = 0; i < segs; i++)
                {
                    float xc = innerStart + (i + 0.5f) * segLen;
                    float segFloorY = SampleFloorY(xc, Mathf.Clamp(z * 0.6f, -6f, 6f), fallbackY);

                    bool useBreach = rng.NextDouble() < breachChance3D;
                    Mesh mesh = useBreach ? m.RuinedWallBreach3D : m.RuinedWallHigh3D;
                    float scaleLen = segLen / 6.0f;
                    // Rotate 90° around Y so the 6m wall width (local Z) runs along world X!
                    float rotY = (isLeft ? 90f : -90f) + (rng.NextDouble() < 0.5 ? 0f : 180f);

                    var testBounds = new Bounds(new Vector3(xc, segFloorY + 4.2f, z), new Vector3(segLen * 0.90f, 8.2f, 1.8f));
                    bool ok = TrySpawnChecked(sideGroup.transform, $"{tag}_{i + 1}", mesh, mats.CurbStone,
                        new Vector3(xc, segFloorY - 0.40f, z), Quaternion.Euler(0f, rotY, 0f),
                        new Vector3(1f, 0.92f + (float)rng.NextDouble() * 0.14f, scaleLen),
                        testBounds, segFloorY, overlap, ref built, ref skipped);

                    if (ok && addWingWallColliders)
                    {
                        AddWallBoxCollider(sideGroup.transform, $"Col_{tag}_{i + 1}",
                            new Vector3(xc, segFloorY + 4.2f, z), new Vector3(segLen, 8.8f, 1.6f));
                    }
                }
            }
        }

        // =====================================================================
        // 2D Pristine Intact Past World Chamber (Overhead Cutaway + Back Wall)
        // =====================================================================

        private void BuildDivider2D(
            Transform parent, string name, float x, float fallbackY,
            PartitionMeshes m, RoadMaterialSet mats, SceneOverlapChecker overlap,
            ref int built, ref int skipped)
        {
            float floorY = SampleFloorY2D(x, fallbackY);
            var group = new GameObject(name);
            group.transform.SetParent(parent, false);
            group.transform.position = new Vector3(x, floorY, 200f);

            // Intact overhead cutaway header above 2D walkway (4.8m clear headroom!)
            var hdrBounds = new Bounds(new Vector3(x, floorY + 9.2f, 200.4f), new Vector3(3.4f, 8.8f, 1.4f));
            TrySpawnChecked(group.transform, "IntactCutawayHeader2D", m.IntactHeader, mats.CurbStone,
                new Vector3(0f, 4.85f, 0.40f), Quaternion.Euler(0f, 90f, 0f),
                new Vector3(0.42f, 1.05f, 0.38f), hdrBounds, floorY, overlap, ref built, ref skipped);

            // Intact background archway framing the room transition behind player (Z = 201.35)
            var archBounds = new Bounds(new Vector3(x, floorY + 3.0f, 201.35f), new Vector3(4.2f, 5.8f, 1.4f));
            TrySpawnChecked(group.transform, "IntactArchwayBg2D", m.IntactArchway, mats.PillarStone,
                new Vector3(0f, -0.12f, 1.35f), Quaternion.Euler(0f, 90f, 0f),
                new Vector3(0.50f, 0.90f, 0.48f), archBounds, floorY, overlap, ref built, ref skipped);
        }

        private void BuildBackWall2D(
            Transform parent, float startX, float endX, float fallbackY,
            PartitionMeshes m, RoadMaterialSet mats, SceneOverlapChecker overlap,
            ref int built, ref int skipped)
        {
            float spanX = endX - startX;
            if (spanX < 2.5f) return;

            int segs = Mathf.Max(1, Mathf.RoundToInt(spanX / 6.0f));
            float segLen = spanX / segs;
            var backGroup = new GameObject("IntactBackWall2D");
            backGroup.transform.SetParent(parent, false);

            for (int i = 0; i < segs; i++)
            {
                float xc = startX + (i + 0.5f) * segLen;
                float segFloorY = SampleFloorY2D(xc, fallbackY);
                float scaleX = segLen / 6.0f;

                // Placed cleanly behind 2D walkway (Z = 202.35), rotated 180° so twin arched bays face Camera2D (-Z)!
                var testBounds = new Bounds(new Vector3(xc, segFloorY + 5.2f, 202.35f), new Vector3(segLen * 0.92f, 9.8f, 0.9f));
                TrySpawnChecked(backGroup.transform, $"IntactWall2D_{i + 1}", m.IntactSideWall2D, mats.PaverAccent,
                    new Vector3(xc, segFloorY - 0.25f, 202.35f), Quaternion.Euler(0f, 180f, 0f),
                    new Vector3(scaleX, 1.0f, 1.0f), testBounds, segFloorY, overlap, ref built, ref skipped);
            }
        }

        // =====================================================================
        // Room Width Measurement & Anti-Overlap Helpers
        // =====================================================================

        private static List<Collider> Collect3DGroundColliders(Scene scene)
        {
            var list = new List<Collider>();
            foreach (var r in scene.GetRootGameObjects())
            {
                if (r.name != "3DWorld") continue;
                foreach (var col in r.GetComponentsInChildren<Collider>(false))
                {
                    if (!col.enabled || col.isTrigger) continue;
                    if (col.gameObject.layer != GroundLayer) continue;
                    if (col is MeshCollider mc && mc.sharedMesh == null) continue;
                    list.Add(col);
                }
            }
            return list;
        }

        private static void MeasureRoomWidthZ(
            List<Collider> grounds, float startX, float endX, float maxHalfWidthZ,
            out float minZ, out float maxZ)
        {
            float foundMin = float.MaxValue;
            float foundMax = float.MinValue;
            bool any = false;

            for (int i = 0; i < grounds.Count; i++)
            {
                Bounds b = grounds[i].bounds;
                if (b.max.x < startX + 0.5f || b.min.x > endX - 0.5f) continue;
                // Ignore extreme side lookout spurs that stretch past maxHalfWidthZ
                float cMin = Mathf.Clamp(b.min.z, -maxHalfWidthZ, maxHalfWidthZ);
                float cMax = Mathf.Clamp(b.max.z, -maxHalfWidthZ, maxHalfWidthZ);
                if (cMin < foundMin) foundMin = cMin;
                if (cMax > foundMax) foundMax = cMax;
                any = true;
            }

            if (!any)
            {
                minZ = -6.5f;
                maxZ = 6.5f;
                return;
            }

            // Guarantee at least archway clearance (±4.6m) and clamp to room's tight maxHalfWidthZ
            minZ = Mathf.Clamp(foundMin, -maxHalfWidthZ, -4.6f);
            maxZ = Mathf.Clamp(foundMax, 4.6f, maxHalfWidthZ);
        }

        private bool TrySpawnChecked(
            Transform parent, string name, Mesh mesh, Material mat,
            Vector3 localPos, Quaternion localRot, Vector3 localScale,
            Bounds worldTestBounds, float floorY, SceneOverlapChecker overlap,
            ref int built, ref int skipped)
        {
            if (overlap != null && overlap.OverlapsExistingModel(worldTestBounds, floorY, overlapMargin))
            {
                skipped++;
                return false;
            }

            SpawnDirect(parent, name, mesh, mat, localPos, localRot, localScale);
            built++;
            return true;
        }

        private static GameObject SpawnDirect(
            Transform parent, string name, Mesh mesh, Material mat,
            Vector3 localPos, Quaternion localRot, Vector3 localScale)
        {
            var go = new GameObject(name);
            go.layer = 0;
            go.isStatic = true;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = localRot;
            go.transform.localScale = localScale;

            var mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            return go;
        }

        private static void AddWallBoxCollider(Transform parent, string name, Vector3 localCenter, Vector3 size)
        {
            var go = new GameObject(name);
            go.layer = WallLayer;
            go.isStatic = true;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localCenter;
            var box = go.AddComponent<BoxCollider>();
            box.size = size;
        }

        private static bool TryLoadPartitionMeshes(out PartitionMeshes kit)
        {
            kit = null;
            if (!File.Exists(FbxAssetPath)) return false;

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
                if (dirty) importer.SaveAndReimport();
            }

            var all = AssetDatabase.LoadAllAssetsAtPath(FbxAssetPath);
            var map = new Dictionary<string, Mesh>();
            foreach (var obj in all)
            {
                if (obj is Mesh mesh && !map.ContainsKey(mesh.name))
                {
                    map[mesh.name] = mesh;
                }
            }

            Mesh Find(string name)
            {
                if (map.TryGetValue(name, out Mesh exact)) return exact;
                foreach (var kv in map)
                {
                    if (kv.Key.StartsWith(name, StringComparison.OrdinalIgnoreCase)) return kv.Value;
                }
                return null;
            }

            var iArch = Find("RP_ArchwayPortal");
            var iHdr = Find("RP_SpandrelHeader");
            var iWing = Find("RP_WingWallPanel");
            var iSide2D = Find("RP_IntactSideWall2D");
            var door = Find("RP_AjarDoorLeaf");
            var screen = Find("RP_VestibuleScreen");

            var rArch = Find("RP_RuinedArchway3D");
            var rHdr = Find("RP_RuinedHeader3D");
            var rHigh = Find("RP_RuinedWall_High3D");
            var rBreach = Find("RP_RuinedWall_Breach3D");
            var rPier = Find("RP_RuinedCornerPier3D");

            if (iArch == null || iHdr == null || iWing == null || iSide2D == null ||
                door == null || screen == null ||
                rArch == null || rHdr == null || rHigh == null || rBreach == null || rPier == null)
            {
                return false;
            }

            kit = new PartitionMeshes
            {
                IntactArchway = iArch,
                IntactHeader = iHdr,
                IntactWingWall = iWing,
                IntactSideWall2D = iSide2D,
                AjarDoorLeaf = door,
                VestibuleScreen = screen,
                RuinedArchway3D = rArch,
                RuinedHeader3D = rHdr,
                RuinedWallHigh3D = rHigh,
                RuinedWallBreach3D = rBreach,
                RuinedCornerPier3D = rPier
            };
            return true;
        }

        private static float SampleFloorY(float x, float z, float fallbackY)
        {
            int mask = 1 << GroundLayer;
            if (Physics.Raycast(new Ray(new Vector3(x, fallbackY + 12f, z), Vector3.down), out RaycastHit hit, 28f, mask, QueryTriggerInteraction.Ignore))
            {
                return hit.point.y;
            }
            return fallbackY;
        }

        private static float SampleFloorY2D(float x, float fallbackY)
        {
            int mask = 1 << GroundLayer;
            RaycastHit2D hit = Physics2D.Raycast(new Vector2(x, fallbackY + 10f), Vector2.down, 24f, mask);
            if (hit.collider != null) return hit.point.y;
            return fallbackY;
        }

        private static bool HasWideWalkableFloor3D(float x, float approxY, float halfWidthRequired)
        {
            int mask = 1 << GroundLayer;
            bool l = Physics.Raycast(new Ray(new Vector3(x, approxY + 8f, -halfWidthRequired), Vector3.down), 18f, mask, QueryTriggerInteraction.Ignore);
            bool r = Physics.Raycast(new Ray(new Vector3(x, approxY + 8f, halfWidthRequired), Vector3.down), 18f, mask, QueryTriggerInteraction.Ignore);
            return l && r;
        }

        private static ActTheme DetectActByX(float x)
        {
            if (x < 228f) return ActTheme.Act1Welcome;
            if (x < 540f) return ActTheme.Act2Workshop;
            if (x < 662f) return ActTheme.Act3Archives;
            return ActTheme.Act4Finale;
        }

        private static GameObject FindGeneratedRoot(Scene scene)
        {
            foreach (var r in scene.GetRootGameObjects())
            {
                if (r.name == GeneratedRootName) return r;
            }
            return null;
        }

        private static string SanitizeName(string raw)
        {
            return raw.Replace(" ", "").Replace("→", "_to_").Replace("·", "_");
        }

        private static void FocusPosition(float x, float y, float z)
        {
            if (SceneView.lastActiveSceneView != null)
            {
                SceneView.lastActiveSceneView.LookAt(new Vector3(x, y, z), Quaternion.Euler(18f, 40f, 0f), 26f);
                SceneView.lastActiveSceneView.Repaint();
            }
        }
    }
}
