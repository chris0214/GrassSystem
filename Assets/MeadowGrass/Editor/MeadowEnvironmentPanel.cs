using UnityEditor;
using UnityEngine;
#if VRC_SDK_VRCSDK3
using UdonSharp;
using UdonSharp.Compiler;
using UdonSharpEditor;
#endif

namespace MeadowGrass.Editor
{
    public sealed partial class MeadowPainterWindow
    {
        [SerializeField] private bool windHandles;
        [SerializeField] private bool interactionPreview;
        [SerializeField] private Vector3 interactionPosition;
        [SerializeField] private float interactionRadius = 0.9f;
        [SerializeField] private int localWind;
        [SerializeField] private bool globalWindOpen = true;
        [SerializeField] private bool autoGustOpen;
        [SerializeField] private bool sceneGustsOpen = true;
        [SerializeField] private bool interactionOpen = true;
        [SerializeField] private bool legacyWindOpen;
        private bool ownsInteractionPreview;
        private Vector4 lastInteractionPreview;

        private void DrawEnvironmentPage()
        {
            if (data == null || data.material == null)
            {
                using (new MeadowEditorUI.SectionBodyScope())
                    EditorGUILayout.HelpBox("请在「设置」页指定草地材质。", MessageType.Warning);
                return;
            }

            if (MeadowEditorUI.DrawSectionHeader(ref globalWindOpen, "全局风场"))
            {
                using (new MeadowEditorUI.SectionBodyScope())
                {
                    if (MeadowEditorUI.SegmentedActionField("风力预设", new[] { "轻风", "自然草浪", "强风" }, out int windPreset))
                    {
                        Undo.RecordObject(data.material, "随机阵风预设");
                        MeadowWindPresets.Apply(data.material, windPreset);
                        MaterialChanged();
                    }
                    MatSlider("_WindDirection", "风向 / 度", 0f, 360f);
                    MatSlider("_WindSpeed", "风速", 0f, 5f);
                    MatSlider("_WindStrength", "持续风力", 0f, 1.5f);
                    MatSlider("_GustStrength", "草浪力度", 0f, 1.5f);
                    MatSlider("_GustSize", "草浪宽度 / 米", 2f, 64f);
                    MatSlider("_WindTurbulence", "横向风扰动", 0f, 1f);
                    MatSlider("_FlutterStrength", "草尖细动", 0f, 0.5f);
                }
            }

            if (data.material.HasProperty("_AutoGustEnabled"))
            {
                bool automatic = data.material.GetFloat("_AutoGustEnabled") > 0.5f;
                if (MeadowEditorUI.DrawSectionHeader(ref autoGustOpen, "自动随机阵风", automatic ? "已启用" : "已关闭"))
                {
                    using (new MeadowEditorUI.SectionBodyScope())
                    {
                        EditorGUI.BeginChangeCheck();
                        automatic = EditorGUILayout.Toggle("启用自动阵风", automatic);
                        if (EditorGUI.EndChangeCheck())
                        {
                            Undo.RecordObject(data.material, "切换随机阵风");
                            data.material.SetFloat("_AutoGustEnabled", automatic ? 1f : 0f);
                            MaterialChanged();
                        }
                        if (automatic)
                        {
                            EditorGUI.indentLevel++;
                            MatSlider("_AutoGustStrength", "随机阵风力度", 0f, 1.5f);
                            MatSlider("_AutoGustScale", "风团范围 / 米", 4f, 160f);
                            MatSlider("_AutoGustSpeed", "风团移动 / 米每秒", 0f, 20f, "整体风速为 1 时的移动速度；整体风速也会缩放这一速度。");
                            MatSlider("_AutoGustDensity", "出现频繁程度", 0f, 1f, "控制受阵风影响的区域比例，不是每秒精确生成次数。");
                            MatSlider("_AutoGustInterval", "强弱变化周期 / 秒", 1f, 40f, "整体风速为 1 时的秒数；风速提高会缩短实际周期。");
                            MatSlider("_AutoGustVariation", "风向摆动", 0f, 1f);
                            if (data.material.HasProperty("_AutoGustSeed"))
                            {
                                EditorGUI.BeginChangeCheck();
                                int seed = EditorGUILayout.IntField("随机种子", Mathf.RoundToInt(data.material.GetFloat("_AutoGustSeed")));
                                if (EditorGUI.EndChangeCheck())
                                {
                                    Undo.RecordObject(data.material, "阵风随机种子");
                                    data.material.SetFloat("_AutoGustSeed", Mathf.Clamp(seed, 0, 99999));
                                    MaterialChanged();
                                }
                            }
                            EditorGUI.indentLevel--;
                        }
                    }
                }
            }

            MeadowGustZone[] sceneZones = MeadowGustZoneSync.FindSceneZones();
            if (MeadowEditorUI.DrawSectionHeader(ref sceneGustsOpen, "场景阵风区域", $"{sceneZones.Length} 个"))
            {
                using (new MeadowEditorUI.SectionBodyScope())
                {
                    using (new EditorGUILayout.HorizontalScope())
                    {
                        if (GUILayout.Button("+ 在视图落点添加阵风区域", GUILayout.Height(23f)))
                        {
                            Vector3 spawnPos = TryViewPoint(out Vector3 pt) ? pt : Vector3.zero;
                            MeadowGustZoneSync.CreateZoneAt(spawnPos);
                        }
                        if (GUILayout.Button("同步", GUILayout.Width(54f), GUILayout.Height(23f)))
                        {
                            SelectOrCreateEnvironmentController(false);
                            MeadowGustZoneSync.SyncSceneControllers(true);
                            MeadowGustZoneSync.UpdateEditModePreview(SceneView.lastActiveSceneView);
                        }
                    }

                    if (sceneZones.Length == 0)
                    {
                        GUILayout.Space(2f);
                        EditorGUILayout.LabelField("可无限摆放或 Ctrl+D 复制，运行时自动流式激活玩家周边最近 8 个。", MeadowEditorUI.MutedStyle);
                    }
                    else
                    {
                        GUILayout.Space(4f);
                        int shown = Mathf.Min(sceneZones.Length, 8);
                        for (int i = 0; i < shown; i++)
                        {
                            MeadowGustZone z = sceneZones[i];
                            if (z == null) continue;
                            Rect row = EditorGUILayout.BeginHorizontal(GUILayout.Height(20f));
                            if (i % 2 == 1 && Event.current.type == EventType.Repaint)
                                EditorGUI.DrawRect(row, MeadowEditorUI.RowAltBg);

                            GUILayout.Label(z.gameObject.name, EditorStyles.miniLabel);
                            GUILayout.FlexibleSpace();
                            GUILayout.Label($"r={z.radius:0.#}m · {z.strength:0.##}", MeadowEditorUI.RightMiniStyle, GUILayout.Width(86f));
                            if (GUILayout.Button("定位", EditorStyles.miniButtonLeft, GUILayout.Width(38f)))
                            {
                                Selection.activeGameObject = z.gameObject;
                                SceneView.lastActiveSceneView?.FrameSelected();
                            }
                            if (GUILayout.Button("×", EditorStyles.miniButtonRight, GUILayout.Width(22f)))
                            {
                                Undo.DestroyObjectImmediate(z.gameObject);
                                MeadowGustZoneSync.SyncSceneControllers(false);
                                MeadowGustZoneSync.UpdateEditModePreview(SceneView.lastActiveSceneView);
                                GUIUtility.ExitGUI();
                            }
                            EditorGUILayout.EndHorizontal();
                        }
                        if (sceneZones.Length > shown)
                            EditorGUILayout.LabelField($"其余 {sceneZones.Length - shown} 个可在 Hierarchy 搜索 MeadowGustZone。", MeadowEditorUI.MutedStyle);
                    }
                }
            }

            if (MeadowEditorUI.DrawSectionHeader(ref interactionOpen, "角色拨草与运行控制"))
            {
                using (new MeadowEditorUI.SectionBodyScope())
                {
                    MatSlider("_InteractionStrength", "拨草力度", 0f, 2f);
                    MatSlider("_InteractionHeight", "上下影响范围 / 米", 0.1f, 3f);

                    using (new EditorGUI.DisabledScope(EditorApplication.isPlaying))
                    {
                        interactionPreview = EditorGUILayout.Toggle("编辑器拨草预览", interactionPreview);
                        if (interactionPreview)
                        {
                            EditorGUI.indentLevel++;
                            interactionRadius = EditorGUILayout.Slider("测试半径 / 米", interactionRadius, 0.1f, 5f);
                            interactionPosition = EditorGUILayout.Vector3Field("测试位置", interactionPosition);
                            if (GUILayout.Button("测试点放到视图落点", GUILayout.Height(22f)) && TryViewPoint(out Vector3 actorPoint))
                                interactionPosition = actorPoint;
                            EditorGUI.indentLevel--;
                        }
                    }

                    GUILayout.Space(4f);
                    var controller = MeadowGustZoneSync.GetCachedController();
                    using (new EditorGUILayout.HorizontalScope())
                    {
                        if (GUILayout.Button(controller != null ? "选中运行控制器" : "创建运行控制器", GUILayout.Height(23f)))
                            SelectEnvironmentController();
                        if (GUILayout.Button("预览与测试窗口", GUILayout.Height(23f)))
                            MeadowTestingWindow.Open();
                    }
                }
            }

            if (data.material.HasProperty("_LocalGustA") && data.material.HasProperty("_LocalFlowA")
                && MeadowEditorUI.DrawSectionHeader(ref legacyWindOpen, "材质局部风场 (A / B · 兼容旧版)"))
            {
                using (new MeadowEditorUI.SectionBodyScope())
                {
                    localWind = MeadowEditorUI.SegmentedField("风场槽位", localWind, new[] { "风场 A", "风场 B" });
                    string regionName = localWind == 0 ? "_LocalGustA" : "_LocalGustB";
                    string flowName = localWind == 0 ? "_LocalFlowA" : "_LocalFlowB";
                    if (data.material.HasProperty(regionName) && data.material.HasProperty(flowName))
                    {
                        Vector4 region = data.material.GetVector(regionName);
                        Vector4 flow = data.material.GetVector(flowName);
                        EditorGUI.BeginChangeCheck();
                        Vector3 p = EditorGUILayout.Vector3Field("中心坐标", new Vector3(region.x, region.y, region.z));
                        float r = EditorGUILayout.Slider("范围 / 米", region.w, 0f, 80f);
                        float angle = EditorGUILayout.Slider("风向 / 度", Mathf.Repeat(Mathf.Atan2(flow.x, flow.y) * Mathf.Rad2Deg, 360f), 0f, 360f);
                        float force = EditorGUILayout.Slider("定向风力", flow.z, 0f, 2f);
                        float swirl = EditorGUILayout.Slider("旋涡 / 正反方向", flow.w, -2f, 2f);
                        if (EditorGUI.EndChangeCheck())
                        {
                            Undo.RecordObject(data.material, "局部风场");
                            data.material.SetVector(regionName, new Vector4(p.x, p.y, p.z, r));
                            data.material.SetVector(flowName, new Vector4(Mathf.Sin(angle * Mathf.Deg2Rad), Mathf.Cos(angle * Mathf.Deg2Rad), force, swirl));
                            MaterialChanged();
                        }
                        MatSlider("_LocalPulseSpeed", "阵风频率", 0f, 5f);
                        MatSlider("_LocalPulseAmount", "阵风起伏", 0f, 1f);
                        GUILayout.Space(4f);
                        using (new EditorGUILayout.HorizontalScope())
                        {
                            if (GUILayout.Button("放到当前视图落点", GUILayout.Height(23f)) && TryViewPoint(out Vector3 point))
                            {
                                Undo.RecordObject(data.material, "放置局部风场");
                                data.material.SetVector(regionName, new Vector4(point.x, point.y, point.z, Mathf.Max(8f, region.w)));
                                windHandles = true;
                                MaterialChanged();
                            }
                            if (MeadowEditorUI.TintedButton("Scene 手柄", windHandles, "在 Scene 视图中拖拽局部风场位置与半径", 23f, GUILayout.Width(92f)))
                            {
                                windHandles = !windHandles;
                                SceneView.RepaintAll();
                            }
                        }
                    }
                }
            }
        }

        private bool TryViewPoint(out Vector3 point)
        {
            point = Vector3.zero;
            var view = SceneView.lastActiveSceneView;
            if (view == null || view.camera == null || surface == null || !surface.enabled || !surface.gameObject.activeInHierarchy) return false;
            if (!surface.Raycast(view.camera.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f)), out var hit, 10000f)) return false;
            point = hit.point;
            return true;
        }

        private void SelectEnvironmentController() => SelectOrCreateEnvironmentController(true);

        internal static MeadowEnvironmentController SelectOrCreateEnvironmentController(bool selectInHierarchy)
        {
            var controller = Object.FindObjectOfType<MeadowEnvironmentController>(true);
            if (controller == null)
            {
#if VRC_SDK_VRCSDK3
                if (!EnsureEnvironmentProgram()) return null;
#endif
                var go = new GameObject("Meadow Environment");
                Undo.RegisterCreatedObjectUndo(go, "创建草地运行控制器");
#if VRC_SDK_VRCSDK3
                controller = UdonSharpUndo.AddComponent<MeadowEnvironmentController>(go);
#else
                controller = Undo.AddComponent<MeadowEnvironmentController>(go);
#endif
                MeadowGustZoneSync.InvalidateCache();
            }
            if (controller != null && selectInHierarchy) Selection.activeGameObject = controller.gameObject;
            return controller;
        }
#if VRC_SDK_VRCSDK3
        internal static bool EnsureEnvironmentProgram()
        {
            var program = UdonSharpProgramAsset.GetProgramAssetForClass(typeof(MeadowEnvironmentController));
            if (program == null)
            {
                MonoScript source = null;
                foreach (string guid in AssetDatabase.FindAssets("MeadowEnvironmentController t:MonoScript"))
                {
                    var candidate = AssetDatabase.LoadAssetAtPath<MonoScript>(AssetDatabase.GUIDToAssetPath(guid));
                    if (candidate != null && candidate.GetClass() == typeof(MeadowEnvironmentController)) { source = candidate; break; }
                }
                if (source == null) { Debug.LogError("找不到草地控制器脚本，请等待 Unity 编译完成。"); return false; }
                program = ScriptableObject.CreateInstance<UdonSharpProgramAsset>();
                program.sourceCsScript = source;
                string path = System.IO.Path.ChangeExtension(AssetDatabase.GetAssetPath(source), ".asset");
                AssetDatabase.CreateAsset(program, AssetDatabase.GenerateUniqueAssetPath(path));
                AssetDatabase.SaveAssets(); AssetDatabase.Refresh();
            }
            UdonSharpCompilerV1.CompileSync();
            if (UdonSharpProgramAsset.AnyUdonSharpScriptHasError())
            {
                Debug.LogError("Udon 编译未通过，请先处理 Console 中的错误，再创建草地控制器。"); return false;
            }
            return program.SerializedProgramAsset != null && program.SerializedProgramAsset.RetrieveProgram() != null;
        }
#endif
        private void UpdateInteractionPreview()
        {
            bool active = interactionPreview && data != null && page == 3 && !EditorApplication.isPlayingOrWillChangePlaymode;
            if (active)
            {
                Vector4 next = new Vector4(interactionPosition.x, interactionPosition.y, interactionPosition.z, Mathf.Max(0.05f, interactionRadius));
                if (!ownsInteractionPreview || next != lastInteractionPreview)
                {
                    Shader.SetGlobalVector("_UdonMeadowActor0", next);
                    lastInteractionPreview = next;
                    ownsInteractionPreview = true;
                    SceneView.RepaintAll();
                }
            }
            else ClearInteractionPreview();
        }

        private void ClearInteractionPreview()
        {
            if (!ownsInteractionPreview) return;
            Shader.SetGlobalVector("_UdonMeadowActor0", Vector4.zero);
            lastInteractionPreview = Vector4.zero;
            ownsInteractionPreview = false;
            SceneView.RepaintAll();
        }

        private void ClearPreviewOnPlayChange(PlayModeStateChange state)
        {
            if (state == PlayModeStateChange.ExitingEditMode) { EndStroke(); ClearInteractionPreview(); }
        }

        private void DrawEnvironmentHandles()
        {
            if (data == null || data.material == null || page != 3 || EditorApplication.isPlaying) return;
            if (windHandles && data.material.HasProperty("_LocalGustA"))
            {
                string property = localWind == 0 ? "_LocalGustA" : "_LocalGustB";
                Vector4 region = data.material.GetVector(property);
                Vector3 position = new Vector3(region.x, region.y, region.z);
                Color old = Handles.color; Handles.color = new Color(0.3f, 0.8f, 1f, 0.9f);
                EditorGUI.BeginChangeCheck();
                position = Handles.PositionHandle(position, Quaternion.identity);
                float radius = Handles.RadiusHandle(Quaternion.identity, position, region.w);
                if (EditorGUI.EndChangeCheck())
                {
                    Undo.RecordObject(data.material, "移动局部风场");
                    data.material.SetVector(property, new Vector4(position.x, position.y, position.z, Mathf.Clamp(radius, 0f, 80f)));
                    MaterialChanged(); Repaint();
                }
                Handles.color = old;
            }
            if (interactionPreview)
            {
                float previewRadius = Mathf.Max(0.05f, interactionRadius);
                EditorGUI.BeginChangeCheck();
                interactionPosition = Handles.PositionHandle(interactionPosition, Quaternion.identity);
                if (EditorGUI.EndChangeCheck()) Repaint();
                Handles.DrawWireDisc(interactionPosition, Vector3.up, previewRadius);
            }
        }
    }

    [CustomEditor(typeof(MeadowEnvironmentController))]
    public sealed class MeadowEnvironmentControllerEditor : UnityEditor.Editor
    {
        private bool manualSlotsOpen;

        public override void OnInspectorGUI()
        {
#if VRC_SDK_VRCSDK3
            if (UdonSharpGUI.DrawDefaultUdonSharpBehaviourHeader(target)) return;
#endif
            serializedObject.Update();

            EditorGUILayout.LabelField("拨草交互", EditorStyles.boldLabel);
            EditorGUILayout.PropertyField(serializedObject.FindProperty("interactionEnabled"),
                new GUIContent("启用角色拨草", "总开关，关闭时清空全部 16 个角色槽位并保留镜中优化与画质控制。"));
            var maxSlotsProp = serializedObject.FindProperty("maxInteractionSlots");
            if (maxSlotsProp != null)
                EditorGUILayout.PropertyField(maxSlotsProp,
                    new GUIContent("最大同时槽位 (4~16)", "默认 16 人同屏拨草（本地玩家 + 最近 15 名远端玩家或手动物体）。"));
#if VRC_SDK_VRCSDK3
            EditorGUILayout.PropertyField(serializedObject.FindProperty("followLocalPlayer"), new GUIContent("跟随本地玩家"));
            var trackProp = serializedObject.FindProperty("trackNearbyPlayers");
            EditorGUILayout.PropertyField(trackProp,
                new GUIContent("联动附近远端玩家", "自动用附近远端玩家填满未手动指定的空槽位。"));
            if (trackProp.boolValue)
            {
                EditorGUI.indentLevel++;
                EditorGUILayout.PropertyField(serializedObject.FindProperty("remotePlayerRange"), new GUIContent("远端检测距离 / 米"));
                EditorGUI.indentLevel--;
            }
#else
            EditorGUILayout.HelpBox("当前为 Unity 测试模式，槽位跟随下方指定物体；导入 VRChat SDK 后由 UdonSharp 追踪玩家。", MessageType.Info);
#endif
            EditorGUILayout.PropertyField(serializedObject.FindProperty("radius"), new GUIContent("影响半径 / 米"));
            EditorGUILayout.PropertyField(serializedObject.FindProperty("responseTime"),
                new GUIContent("中心平滑延迟 / 秒", "0 = 贴身跟随；调高可增加缓冲。"));
            var wakeProp = serializedObject.FindProperty("wakeTrailTime");
            if (wakeProp != null)
                EditorGUILayout.PropertyField(wakeProp,
                    new GUIContent("尾迹回弹时长 / 秒", "经过草丛后的缓慢回弹时长；0 为关闭。"));
            EditorGUILayout.PropertyField(serializedObject.FindProperty("updatesPerSecond"),
                new GUIContent("更新频率上限", "0 = 每帧在 LateUpdate 同步。"));

            manualSlotsOpen = EditorGUILayout.Foldout(manualSlotsOpen, "手动指定角色 / 物体槽位", true);
            if (manualSlotsOpen)
            {
                EditorGUI.indentLevel++;
                EditorGUILayout.PropertyField(serializedObject.FindProperty("primaryActor"), new GUIContent("主要角色 (槽位 0)"));
                EditorGUILayout.PropertyField(serializedObject.FindProperty("actor1"), new GUIContent("额外物体 1 (槽位 1)"));
                EditorGUILayout.PropertyField(serializedObject.FindProperty("actor2"), new GUIContent("额外物体 2 (槽位 2)"));
                EditorGUILayout.PropertyField(serializedObject.FindProperty("actor3"), new GUIContent("额外物体 3 (槽位 3)"));
                var extraActorsProp = serializedObject.FindProperty("extraActors");
                if (extraActorsProp != null)
                    EditorGUILayout.PropertyField(extraActorsProp, new GUIContent("更多物体 (槽位 4~15)"), true);
                EditorGUI.indentLevel--;
            }

            EditorGUILayout.Space(6f);
            EditorGUILayout.LabelField("渲染与场景阵风", EditorStyles.boldLabel);
            EditorGUILayout.PropertyField(serializedObject.FindProperty("cullInMirrors"),
                new GUIContent("全局强制镜中隐藏几何草", "对世界内全部 Meadow 草地材质生效；关闭时按单个材质开关控制。"));
            var quality = serializedObject.FindProperty("startingQuality");
            int clampedQuality = Mathf.Clamp(quality.intValue, 0, 2);
            int nextQuality = EditorGUILayout.Popup("启动质量", clampedQuality, new[] { "性能", "均衡", "高质量" });
            if (nextQuality != quality.intValue) quality.intValue = nextQuality;

            var autoCollectProp = serializedObject.FindProperty("autoCollectSceneGustZones");
            if (autoCollectProp != null)
                EditorGUILayout.PropertyField(autoCollectProp,
                    new GUIContent("自动收集场景阵风区域", "保存或编辑场景时自动收集 MeadowGustZone，运行时激活最近 8 个。"));

            var gustArrProp = serializedObject.FindProperty("gustZoneTransforms");
            int syncedCount = gustArrProp != null ? gustArrProp.arraySize : 0;
            using (new EditorGUILayout.HorizontalScope())
            {
                EditorGUILayout.LabelField("已绑定阵风区域", $"{syncedCount} 个（运行时激活最近 8 个）");
                if (GUILayout.Button("立即同步", EditorStyles.miniButton, GUILayout.Width(64f)))
                {
                    MeadowGustZoneSync.SyncSceneControllers(true);
                    MeadowGustZoneSync.UpdateEditModePreview(SceneView.lastActiveSceneView);
                }
            }

            serializedObject.ApplyModifiedProperties();

            EditorGUILayout.Space(6f);
            var controller = (MeadowEnvironmentController)target;
            using (new EditorGUI.DisabledScope(!Application.isPlaying))
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    if (GUILayout.Button("性能", EditorStyles.miniButtonLeft)) SendControllerEvent(controller, "QualityPerformance");
                    if (GUILayout.Button("均衡", EditorStyles.miniButtonMid)) SendControllerEvent(controller, "QualityBalanced");
                    if (GUILayout.Button("高质量", EditorStyles.miniButtonRight)) SendControllerEvent(controller, "QualityHigh");
                }
                using (new EditorGUILayout.HorizontalScope())
                {
                    if (GUILayout.Button("启用拨草 (Play)", EditorStyles.miniButtonLeft)) SendControllerEvent(controller, "EnableInteraction");
                    if (GUILayout.Button("关闭拨草 (Play)", EditorStyles.miniButtonRight)) SendControllerEvent(controller, "DisableInteraction");
                }
            }
            EditorGUILayout.Space(4f);
            if (GUILayout.Button("打开预览与测试窗口", GUILayout.Height(23f)))
                MeadowTestingWindow.Open();
        }

        internal static void SendControllerEvent(MeadowEnvironmentController controller, string eventName)
        {
            if (controller == null) return;
#if VRC_SDK_VRCSDK3
            var behaviour = UdonSharpEditorUtility.GetBackingUdonBehaviour(controller);
            if (behaviour != null) behaviour.SendCustomEvent(eventName);
#else
            if (eventName == "QualityPerformance") controller.QualityPerformance();
            else if (eventName == "QualityBalanced") controller.QualityBalanced();
            else if (eventName == "QualityHigh") controller.QualityHigh();
            else if (eventName == "EnableInteraction") controller.EnableInteraction();
            else if (eventName == "DisableInteraction") controller.DisableInteraction();
#endif
        }
    }
}
