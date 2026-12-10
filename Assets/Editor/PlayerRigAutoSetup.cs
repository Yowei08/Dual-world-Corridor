using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace DualWorldCorridor.EditorTools
{
    /// <summary>
    /// Configures:
    /// - 3D World (Player3D): Weight-cleaned 3D Player_Rigged.fbx + Idle/FastRun/Jump Mecanim Animator + dual URP materials.
    /// - 2D World (Player2D): True 2D cel-illustrated SpriteRenderer + frame-by-frame PlayerVisualSprite2D (Idle/Run/Jump).
    /// </summary>
    [InitializeOnLoad]
    public static class PlayerRigAutoSetup
    {
        private const string RiggedFbxPath = "Assets/Art/Characters/Player/Player_Rigged.fbx";
        private const string IdleFbxPath = "Assets/Art/Characters/Player/Animations/Player@Idle.fbx";
        private const string RunFbxPath = "Assets/Art/Characters/Player/Animations/Player@FastRun.fbx";
        private const string JumpFbxPath = "Assets/Art/Characters/Player/Animations/Player@Jump.fbx";
        private const string AttackFbxPath = "Assets/Art/Characters/Player/Animations/Player@Attack.fbx";
        private const string AttackLeftFbxPath = "Assets/Art/Characters/Player/Animations/Player@Attack_L.fbx";
        private const string BodyMatPath = "Assets/Art/Characters/Player/Materials/Player_Body_Mat.mat";
        private const string BrassMatPath = "Assets/Art/Characters/Player/Materials/Player_BrassCore_Mat.mat";
        private const string ControllerPath = "Assets/Art/Characters/Player/Player_Animator.controller";
        private const string UpperBodyMaskPath = "Assets/Art/Characters/Player/Player_UpperBody.mask";
        private const string SpriteFramesDir = "Assets/Art/Characters/Player2D_Sprites/Frames";
        private const string TargetScenePath = "Assets/Scenes/Map1_Whitebox_Flow_v2.unity";
        private const string SetupDoneKey = "DualWorldCorridor_PlayerRigAutoSetup_v17";

        static PlayerRigAutoSetup()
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

            if (!File.Exists(RiggedFbxPath))
            {
                return;
            }

            if (RunFullSetup())
            {
                EditorPrefs.SetBool(SetupDoneKey, true);
            }
        }

        [MenuItem("Tools/角色动画一键配置 (2D手绘精灵 + 3D模型)")]
        public static void RunFromMenu()
        {
            RunFullSetup();
        }

        public static bool RunFullSetup()
        {
            Material bodyMat = AssetDatabase.LoadAssetAtPath<Material>(BodyMatPath);
            Material brassMat = AssetDatabase.LoadAssetAtPath<Material>(BrassMatPath);
            if (bodyMat == null)
            {
                Debug.LogError("[PlayerRigAutoSetup] 找不到材质: " + BodyMatPath);
                return false;
            }
            if (brassMat == null)
            {
                brassMat = bodyMat;
            }

            // 1. Configure 3D Player_Rigged.fbx
            ModelImporter rigImporter = AssetImporter.GetAtPath(RiggedFbxPath) as ModelImporter;
            if (rigImporter == null)
            {
                Debug.LogError("[PlayerRigAutoSetup] 找不到模型: " + RiggedFbxPath);
                return false;
            }

            rigImporter.useFileUnits = true;
            rigImporter.globalScale = 100f;
            rigImporter.animationType = ModelImporterAnimationType.None;
            rigImporter.avatarSetup = ModelImporterAvatarSetup.NoAvatar;
            rigImporter.SaveAndReimport();

            rigImporter.animationType = ModelImporterAnimationType.Human;
            rigImporter.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            rigImporter.materialImportMode = ModelImporterMaterialImportMode.ImportViaMaterialDescription;
            rigImporter.materialLocation = ModelImporterMaterialLocation.InPrefab;
            rigImporter.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), "Player_Body_Mat"), bodyMat);
            rigImporter.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), "Player_BrassCore_Mat"), brassMat);
            rigImporter.SaveAndReimport();

            Avatar riggedAvatar = AssetDatabase.LoadAllAssetsAtPath(RiggedFbxPath).OfType<Avatar>().FirstOrDefault();
            if (riggedAvatar == null)
            {
                Debug.LogError("[PlayerRigAutoSetup] Player_Rigged.fbx 未能生成 Humanoid Avatar！");
                return false;
            }

            // 2. Configure 3D Mixamo animation FBXs + Attack sweep FBX
            AnimationClip idleClip = ConfigureAnimationFbx(IdleFbxPath, "Idle", loop: true, bakeY: true);
            AnimationClip runClip = ConfigureAnimationFbx(RunFbxPath, "FastRun", loop: true, bakeY: true);
            AnimationClip jumpClip = ConfigureAnimationFbx(JumpFbxPath, "Jump", loop: false, bakeY: false);
            AnimationClip attackClip = File.Exists(AttackFbxPath)
                ? ConfigureAnimationFbx(AttackFbxPath, "Attack_R", loop: false, bakeY: true)
                : null;
            AnimationClip attackLeftClip = File.Exists(AttackLeftFbxPath)
                ? ConfigureAnimationFbx(AttackLeftFbxPath, "Attack_L", loop: false, bakeY: true)
                : null;

            if (idleClip == null || runClip == null || jumpClip == null)
            {
                Debug.LogError("[PlayerRigAutoSetup] 3D 动画剪辑读取失败。");
                return false;
            }

            AnimatorController controller3D = BuildAnimatorController(idleClip, runClip, jumpClip, attackClip, attackLeftClip);

            // 3. Configure 2D Sprite frames (crisp 125.5 PPU, bottom-foot pivot (0.5, 0.052))
            Sprite[] idleSprites = LoadAndConfigureSpriteSequence("Idle", 10);
            Sprite[] runSprites = LoadAndConfigureSpriteSequence("Run", 12);
            Sprite[] jumpSprites = LoadAndConfigureSpriteSequence("Jump", 8);

            // 4. Mount 3D model onto Player3D and True 2D SpriteRenderer onto Player2D!
            MountIntoScene(riggedAvatar, controller3D, bodyMat, brassMat, idleSprites, runSprites, jumpSprites);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[PlayerRigAutoSetup] v13 已完成！2D 世界已切换为真 2D 手绘描边逐帧精灵人物，3D 世界保持 3D 角色模型！");
            return true;
        }

        private static Sprite[] LoadAndConfigureSpriteSequence(string prefix, int count)
        {
            List<Sprite> list = new List<Sprite>(count);
            for (int i = 0; i < count; i++)
            {
                string path = $"{SpriteFramesDir}/{prefix}_{i:00}.png";
                TextureImporter ti = AssetImporter.GetAtPath(path) as TextureImporter;
                if (ti != null)
                {
                    bool dirty = false;
                    if (ti.textureType != TextureImporterType.Sprite) { ti.textureType = TextureImporterType.Sprite; dirty = true; }
                    if (ti.spriteImportMode != SpriteImportMode.Single) { ti.spriteImportMode = SpriteImportMode.Single; dirty = true; }
                    if (Mathf.Abs(ti.spritePixelsPerUnit - 125.5f) > 0.1f) { ti.spritePixelsPerUnit = 125.5f; dirty = true; }
                    if (!ti.alphaIsTransparency) { ti.alphaIsTransparency = true; dirty = true; }
                    if (ti.mipmapEnabled) { ti.mipmapEnabled = false; dirty = true; }
                    if (ti.filterMode != FilterMode.Bilinear) { ti.filterMode = FilterMode.Bilinear; dirty = true; }

                    TextureImporterSettings tis = new TextureImporterSettings();
                    ti.ReadTextureSettings(tis);
                    Vector2 targetPivot = new Vector2(0.5f, 0.052f);
                    if (tis.spriteAlignment != (int)SpriteAlignment.Custom || Vector2.Distance(tis.spritePivot, targetPivot) > 0.001f)
                    {
                        tis.spriteAlignment = (int)SpriteAlignment.Custom;
                        tis.spritePivot = targetPivot;
                        tis.spriteMeshType = SpriteMeshType.FullRect;
                        ti.SetTextureSettings(tis);
                        dirty = true;
                    }

                    if (dirty)
                    {
                        ti.SaveAndReimport();
                    }
                }

                Sprite sp = AssetDatabase.LoadAssetAtPath<Sprite>(path);
                if (sp != null)
                {
                    list.Add(sp);
                }
            }
            return list.ToArray();
        }

        private static AnimationClip ConfigureAnimationFbx(string fbxPath, string clipName, bool loop, bool bakeY)
        {
            ModelImporter importer = AssetImporter.GetAtPath(fbxPath) as ModelImporter;
            if (importer == null)
            {
                return null;
            }

            importer.useFileUnits = true;
            importer.globalScale = 100f;
            importer.animationType = ModelImporterAnimationType.None;
            importer.avatarSetup = ModelImporterAvatarSetup.NoAvatar;
            importer.SaveAndReimport();

            importer.animationType = ModelImporterAnimationType.Human;
            importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            importer.importAnimation = true;

            ModelImporterClipAnimation[] clips = importer.clipAnimations;
            if (clips == null || clips.Length == 0)
            {
                clips = importer.defaultClipAnimations;
            }

            if (clips != null && clips.Length > 0)
            {
                for (int i = 0; i < clips.Length; i++)
                {
                    clips[i].name = clipName;
                    clips[i].loopTime = loop;
                    clips[i].loopPose = loop;
                    clips[i].lockRootRotation = true;
                    clips[i].keepOriginalOrientation = true;
                    clips[i].lockRootPositionXZ = true;
                    clips[i].keepOriginalPositionXZ = true;
                    clips[i].lockRootHeightY = bakeY;
                    clips[i].keepOriginalPositionY = false;
                    clips[i].heightFromFeet = true;
                }
                importer.clipAnimations = clips;
            }

            importer.SaveAndReimport();

            return AssetDatabase.LoadAllAssetsAtPath(fbxPath)
                .OfType<AnimationClip>()
                .FirstOrDefault(c => !c.name.StartsWith("__preview__"));
        }

        private static AnimatorController BuildAnimatorController(AnimationClip idleClip, AnimationClip runClip, AnimationClip jumpClip, AnimationClip attackClip, AnimationClip attackLeftClip)
        {
            if (AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath) != null)
            {
                AssetDatabase.DeleteAsset(ControllerPath);
            }

            AnimatorController controller = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
            controller.AddParameter("Speed", AnimatorControllerParameterType.Float);
            controller.AddParameter("IsGrounded", AnimatorControllerParameterType.Bool);
            controller.AddParameter("Jump", AnimatorControllerParameterType.Trigger);
            controller.AddParameter("Attack", AnimatorControllerParameterType.Trigger);
            controller.AddParameter("AttackIndex", AnimatorControllerParameterType.Int);

            AnimatorControllerParameter[] parms = controller.parameters;
            for (int i = 0; i < parms.Length; i++)
            {
                if (parms[i].name == "IsGrounded")
                {
                    parms[i].defaultBool = true;
                }
            }
            controller.parameters = parms;

            AnimatorStateMachine sm = controller.layers[0].stateMachine;

            AnimatorState idleState = sm.AddState("Idle", new Vector3(260, 120, 0));
            idleState.motion = idleClip;
            idleState.iKOnFeet = false;
            sm.defaultState = idleState;

            AnimatorState runState = sm.AddState("Run", new Vector3(540, 120, 0));
            runState.motion = runClip;
            runState.speed = 0.82f;
            runState.iKOnFeet = false;

            AnimatorState jumpState = sm.AddState("Jump", new Vector3(400, -40, 0));
            jumpState.motion = jumpClip;
            jumpState.speed = 0.78f;
            jumpState.iKOnFeet = false;

            AnimatorStateTransition idleToRun = idleState.AddTransition(runState);
            idleToRun.hasExitTime = false;
            idleToRun.duration = 0.12f;
            idleToRun.AddCondition(AnimatorConditionMode.Greater, 0.15f, "Speed");

            AnimatorStateTransition runToIdle = runState.AddTransition(idleState);
            runToIdle.hasExitTime = false;
            runToIdle.duration = 0.15f;
            runToIdle.AddCondition(AnimatorConditionMode.Less, 0.1f, "Speed");

            AnimatorStateTransition idleToFall = idleState.AddTransition(jumpState);
            idleToFall.hasExitTime = false;
            idleToFall.duration = 0.12f;
            idleToFall.offset = 0.35f;
            idleToFall.AddCondition(AnimatorConditionMode.IfNot, 0f, "IsGrounded");

            AnimatorStateTransition runToFall = runState.AddTransition(jumpState);
            runToFall.hasExitTime = false;
            runToFall.duration = 0.12f;
            runToFall.offset = 0.35f;
            runToFall.AddCondition(AnimatorConditionMode.IfNot, 0f, "IsGrounded");

            AnimatorStateTransition anyToJump = sm.AddAnyStateTransition(jumpState);
            anyToJump.hasExitTime = false;
            anyToJump.canTransitionToSelf = false;
            anyToJump.duration = 0.08f;
            anyToJump.AddCondition(AnimatorConditionMode.If, 0f, "Jump");

            AnimatorStateTransition jumpToIdle = jumpState.AddTransition(idleState);
            jumpToIdle.hasExitTime = false;
            jumpToIdle.duration = 0.12f;
            jumpToIdle.AddCondition(AnimatorConditionMode.If, 0f, "IsGrounded");
            jumpToIdle.AddCondition(AnimatorConditionMode.Less, 0.15f, "Speed");

            AnimatorStateTransition jumpToRun = jumpState.AddTransition(runState);
            jumpToRun.hasExitTime = false;
            jumpToRun.duration = 0.12f;
            jumpToRun.AddCondition(AnimatorConditionMode.If, 0f, "IsGrounded");
            jumpToRun.AddCondition(AnimatorConditionMode.Greater, 0.15f, "Speed");

            // Layer 1: UpperBody AvatarMask layer -> Punch moves ONLY upper body while legs keep Idle/Run/Jump!
            if (attackClip != null)
            {
                AvatarMask upperMask = CreateOrLoadUpperBodyMask();

                AnimatorControllerLayer upperLayer = new AnimatorControllerLayer
                {
                    name = "UpperBody",
                    defaultWeight = 1f,
                    blendingMode = AnimatorLayerBlendingMode.Override,
                    avatarMask = upperMask,
                    stateMachine = new AnimatorStateMachine
                    {
                        name = "UpperBody",
                        hideFlags = HideFlags.HideInHierarchy
                    }
                };
                AssetDatabase.AddObjectToAsset(upperLayer.stateMachine, controller);
                controller.AddLayer(upperLayer);

                AnimatorStateMachine usm = upperLayer.stateMachine;
                AnimatorState emptyState = usm.AddState("Empty", new Vector3(260, 120, 0));
                usm.defaultState = emptyState;

                AnimatorState attackR = usm.AddState("Attack_R", new Vector3(520, 60, 0));
                attackR.motion = attackClip;
                attackR.speed = 1.08f;
                attackR.iKOnFeet = false;

                AnimatorStateTransition anyToAttackR = usm.AddAnyStateTransition(attackR);
                anyToAttackR.hasExitTime = false;
                anyToAttackR.canTransitionToSelf = true;
                anyToAttackR.duration = 0.03f;
                anyToAttackR.AddCondition(AnimatorConditionMode.If, 0f, "Attack");
                anyToAttackR.AddCondition(AnimatorConditionMode.Equals, 0f, "AttackIndex");

                AnimatorStateTransition attackRToEmpty = attackR.AddTransition(emptyState);
                attackRToEmpty.hasExitTime = true;
                attackRToEmpty.exitTime = 0.90f;
                attackRToEmpty.duration = 0.08f;

                AnimatorState attackL = usm.AddState("Attack_L", new Vector3(520, 180, 0));
                attackL.motion = attackLeftClip != null ? attackLeftClip : attackClip;
                attackL.speed = 1.08f;
                attackL.iKOnFeet = false;

                AnimatorStateTransition anyToAttackL = usm.AddAnyStateTransition(attackL);
                anyToAttackL.hasExitTime = false;
                anyToAttackL.canTransitionToSelf = true;
                anyToAttackL.duration = 0.03f;
                anyToAttackL.AddCondition(AnimatorConditionMode.If, 0f, "Attack");
                anyToAttackL.AddCondition(AnimatorConditionMode.Equals, 1f, "AttackIndex");

                AnimatorStateTransition attackLToEmpty = attackL.AddTransition(emptyState);
                attackLToEmpty.hasExitTime = true;
                attackLToEmpty.exitTime = 0.90f;
                attackLToEmpty.duration = 0.08f;
            }

            EditorUtility.SetDirty(controller);
            return controller;
        }

        private static AvatarMask CreateOrLoadUpperBodyMask()
        {
            if (AssetDatabase.LoadAssetAtPath<AvatarMask>(UpperBodyMaskPath) != null)
            {
                AssetDatabase.DeleteAsset(UpperBodyMaskPath);
            }

            AvatarMask mask = new AvatarMask();
            mask.SetHumanoidBodyPartActive(AvatarMaskBodyPart.Root, false);
            mask.SetHumanoidBodyPartActive(AvatarMaskBodyPart.Body, true);
            mask.SetHumanoidBodyPartActive(AvatarMaskBodyPart.Head, true);
            mask.SetHumanoidBodyPartActive(AvatarMaskBodyPart.LeftLeg, false);
            mask.SetHumanoidBodyPartActive(AvatarMaskBodyPart.RightLeg, false);
            mask.SetHumanoidBodyPartActive(AvatarMaskBodyPart.LeftArm, true);
            mask.SetHumanoidBodyPartActive(AvatarMaskBodyPart.RightArm, true);
            mask.SetHumanoidBodyPartActive(AvatarMaskBodyPart.LeftFingers, true);
            mask.SetHumanoidBodyPartActive(AvatarMaskBodyPart.RightFingers, true);
            mask.SetHumanoidBodyPartActive(AvatarMaskBodyPart.LeftFootIK, false);
            mask.SetHumanoidBodyPartActive(AvatarMaskBodyPart.RightFootIK, false);
            mask.SetHumanoidBodyPartActive(AvatarMaskBodyPart.LeftHandIK, false);
            mask.SetHumanoidBodyPartActive(AvatarMaskBodyPart.RightHandIK, false);

            AssetDatabase.CreateAsset(mask, UpperBodyMaskPath);
            return mask;
        }

        private static void MountIntoScene(
            Avatar riggedAvatar,
            AnimatorController controller3D,
            Material bodyMat,
            Material brassMat,
            Sprite[] idleSprites,
            Sprite[] runSprites,
            Sprite[] jumpSprites)
        {
            Scene activeScene = SceneManager.GetActiveScene();
            bool openedTarget = false;
            if (activeScene.path != TargetScenePath && File.Exists(TargetScenePath))
            {
                activeScene = EditorSceneManager.OpenScene(TargetScenePath, OpenSceneMode.Single);
                openedTarget = true;
            }

            GameObject riggedPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(RiggedFbxPath);
            bool mountedAny = false;

            // 3D World -> 3D Rigged Model
            GameObject player3D = FindObjectInScene(activeScene, "Player3D");
            if (player3D != null && riggedPrefab != null)
            {
                Mount3DVisualOnPlayer(player3D, riggedPrefab, riggedAvatar, controller3D, bodyMat, brassMat);
                mountedAny = true;
            }

            // 2D World -> True 2D Cel-Illustrated SpriteRenderer!
            GameObject player2D = FindObjectInScene(activeScene, "Player2D");
            if (player2D != null && idleSprites != null && idleSprites.Length > 0)
            {
                Mount2DSpriteOnPlayer(player2D, idleSprites, runSprites, jumpSprites);
                mountedAny = true;
            }

            if (!mountedAny)
            {
                return;
            }

            EditorSceneManager.MarkSceneDirty(activeScene);
            EditorSceneManager.SaveScene(activeScene);

            if (openedTarget)
            {
                Debug.Log("[PlayerRigAutoSetup] 已自动打开并保存场景: " + TargetScenePath);
            }
        }

        private static GameObject FindObjectInScene(Scene scene, string targetName)
        {
            GameObject direct = GameObject.Find(targetName);
            if (direct != null)
            {
                return direct;
            }

            foreach (GameObject root in scene.GetRootGameObjects())
            {
                Transform found = root.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == targetName);
                if (found != null)
                {
                    return found.gameObject;
                }
            }
            return null;
        }

        private static void CleanPlayerModelChildren(GameObject playerRoot, out Transform modelParent)
        {
            modelParent = playerRoot.transform.Find("Model");
            if (modelParent == null)
            {
                modelParent = playerRoot.transform;
            }

            for (int i = 0; i < modelParent.childCount; i++)
            {
                Transform child = modelParent.GetChild(i);
                if (child.name == "Player_Rigged_Visual" || child.name == "Player2D_Sprite_Visual")
                {
                    Object.DestroyImmediate(child.gameObject);
                    i--;
                    continue;
                }
                child.gameObject.SetActive(false);
            }

            foreach (Renderer rootRenderer in playerRoot.GetComponents<Renderer>())
            {
                rootRenderer.enabled = false;
            }
        }

        private static void Mount3DVisualOnPlayer(
            GameObject playerRoot,
            GameObject riggedPrefab,
            Avatar riggedAvatar,
            AnimatorController controller,
            Material bodyMat,
            Material brassMat)
        {
            CleanPlayerModelChildren(playerRoot, out Transform modelParent);

            GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(riggedPrefab, modelParent);
            instance.name = "Player_Rigged_Visual";
            instance.transform.localPosition = new Vector3(0f, -0.92f, 0f);
            instance.transform.localRotation = Quaternion.identity;
            instance.transform.localScale = new Vector3(2.25f, 2.25f, 2.25f);

            foreach (Renderer r in instance.GetComponentsInChildren<Renderer>(true))
            {
                Material[] srcMats = r.sharedMaterials;
                Material[] mats = new Material[srcMats.Length];
                for (int m = 0; m < mats.Length; m++)
                {
                    if ((srcMats[m] != null && srcMats[m].name.Contains("Brass")) || (m == 1 && mats.Length == 2))
                    {
                        mats[m] = brassMat;
                    }
                    else
                    {
                        mats[m] = bodyMat;
                    }
                }
                r.sharedMaterials = mats;
                if (r is SkinnedMeshRenderer smr)
                {
                    smr.updateWhenOffscreen = true;
                }
            }

            Animator anim = instance.GetComponent<Animator>();
            if (anim == null)
            {
                anim = instance.AddComponent<Animator>();
            }
            anim.runtimeAnimatorController = controller;
            anim.avatar = riggedAvatar;
            anim.applyRootMotion = false;
            anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;

            PlayerAttackSlashVFX slashVfx = instance.GetComponent<PlayerAttackSlashVFX>();
            if (slashVfx == null)
            {
                slashVfx = instance.AddComponent<PlayerAttackSlashVFX>();
            }

            PlayerVisualAnimator3D bridge = instance.GetComponent<PlayerVisualAnimator3D>();
            if (bridge == null)
            {
                bridge = instance.AddComponent<PlayerVisualAnimator3D>();
            }
            bridge.animator = anim;
            bridge.slashVfx = slashVfx;
            bridge.attackCooldown = 0.4f;
            bridge.is2DSideView = false;
            bridge.baseScale = 2.25f;
            bridge.baseLocalY = -0.92f;
        }

        private static void Mount2DSpriteOnPlayer(
            GameObject playerRoot,
            Sprite[] idleSprites,
            Sprite[] runSprites,
            Sprite[] jumpSprites)
        {
            CleanPlayerModelChildren(playerRoot, out Transform modelParent);

            GameObject spriteObj = new GameObject("Player2D_Sprite_Visual");
            spriteObj.transform.SetParent(modelParent, false);
            // -0.90f aligns bottom-foot pivot with Player2D floor; z = -0.15f puts sprite cleanly in front of 2D wall planes!
            spriteObj.transform.localPosition = new Vector3(0f, -0.90f, -0.15f);
            spriteObj.transform.localRotation = Quaternion.identity;
            spriteObj.transform.localScale = Vector3.one;

            SpriteRenderer sr = spriteObj.AddComponent<SpriteRenderer>();
            sr.sprite = idleSprites[0];
            sr.sortingOrder = 25;
            sr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            sr.receiveShadows = false;

            PlayerVisualSprite2D anim2D = spriteObj.AddComponent<PlayerVisualSprite2D>();
            anim2D.spriteRenderer = sr;
            anim2D.idleFrames = idleSprites;
            anim2D.runFrames = runSprites;
            anim2D.jumpFrames = jumpSprites;
            anim2D.idleFps = 9f;
            anim2D.runFps = 15f;
            anim2D.jumpFps = 13f;
        }
    }
}
