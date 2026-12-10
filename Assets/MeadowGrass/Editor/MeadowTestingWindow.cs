using System;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace MeadowGrass.Editor
{
    public sealed class MeadowTestingWindow : EditorWindow
    {
        [Serializable]
        public struct VirtualActorSlot
        {
            public bool active;
            public Vector3 position;
            public float radius;
        }

        [SerializeField] private MeadowPaintData targetData;
        [SerializeField] private Material targetMaterial;
        [SerializeField] private Material targetCoverMaterial;
        [SerializeField] private int activeTab;
        [SerializeField] private MeadowStylePreset selectedStyle = MeadowStylePreset.StylizedGenshin;

        [SerializeField] private bool windTimeOverrideEnabled;
        [SerializeField] private float windTimeOverride;
        [SerializeField] private bool autoGustEnabled;
        [SerializeField] private int localGustIndex;
        [SerializeField] private bool showWindHandles;

        [SerializeField] private bool interactionEnabled = true;
        [SerializeField] private VirtualActorSlot[] virtualActors = CreateDefaultActors();
        [SerializeField] private bool showActorGizmos = true;

        [SerializeField] private bool stylePresetOpen = true;
        [SerializeField] private bool styleTuneOpen = true;
        [SerializeField] private bool timeOverrideOpen = true;
        [SerializeField] private bool mainWindOpen = true;
        [SerializeField] private bool localGustOpen;
        [SerializeField] private bool actorMasterOpen = true;
        [SerializeField] private bool actorSlotsOpen = true;

        private Vector2 scroll;
        private readonly Vector4[] lastPushedActors = new Vector4[4];
        private bool ownsActorGlobals;
        private bool ownsTimeOverride;
        private bool lastTimeOverrideEnabled;
        private float lastTimeOverrideValue;

        [MenuItem("Tools/MeadowGrass/Testing & Preview Panel", false, 1)]
        [MenuItem("Tools/GrassTool/测试与预览", false, 15)]
        public static void Open()
        {
            var window = GetWindow<MeadowTestingWindow>("GrassTool · Preview");
            window.Show();
        }

        private static VirtualActorSlot[] CreateDefaultActors() => new[]
        {
            new VirtualActorSlot { active = false, position = new Vector3(0f, 0f, 0f), radius = 0.9f },
            new VirtualActorSlot { active = false, position = new Vector3(2.2f, 0f, 0f), radius = 0.9f },
            new VirtualActorSlot { active = false, position = new Vector3(-2.2f, 0f, 0f), radius = 0.9f },
            new VirtualActorSlot { active = false, position = new Vector3(0f, 0f, 2.2f), radius = 0.9f }
        };

        private void EnsureSlots()
        {
            if (virtualActors == null || virtualActors.Length != 4)
            {
                VirtualActorSlot[] defaults = CreateDefaultActors();
                if (virtualActors != null)
                {
                    int copyCount = Mathf.Min(4, virtualActors.Length);
                    for (int i = 0; i < copyCount; i++) defaults[i] = virtualActors[i];
                }
                virtualActors = defaults;
            }
        }

        private void OnEnable()
        {
            EnsureSlots();
            SceneView.duringSceneGui += OnSceneGUI;
            EditorApplication.playModeStateChanged += OnPlayModeStateChanged;
            if (targetData == null && targetMaterial == null) TryAutoDiscoverTargets(false);
            SyncMaterialStateToWindow();
            var controller = Object.FindObjectOfType<MeadowEnvironmentController>(true);
            if (controller != null)
                interactionEnabled = controller.interactionEnabled;
        }

        private void OnDisable()
        {
            SceneView.duringSceneGui -= OnSceneGUI;
            EditorApplication.playModeStateChanged -= OnPlayModeStateChanged;
            if (ownsActorGlobals) ClearActorGlobals();
            if (ownsTimeOverride) ClearTimeOverride();
        }

        private void OnPlayModeStateChanged(PlayModeStateChange state)
        {
            if (state == PlayModeStateChange.ExitingEditMode)
            {
                if (ownsActorGlobals) ClearActorGlobals();
                if (ownsTimeOverride) ClearTimeOverride();
            }
        }

        private void TryAutoDiscoverTargets(bool allowAssetSearch)
        {
            var selectedData = Selection.activeObject as MeadowPaintData;
            var selectedMat = Selection.activeObject as Material;
            if (selectedData != null)
            {
                SetTargetData(selectedData);
                return;
            }
            if (selectedMat != null && IsGrassMaterial(selectedMat))
            {
                targetMaterial = selectedMat;
                ResolveCoverMaterial();
                SyncMaterialStateToWindow();
                return;
            }
            if (!allowAssetSearch) return;

            string[] dataGuids = AssetDatabase.FindAssets("t:MeadowPaintData", new[] { "Assets/MeadowGrass" });
            if (dataGuids.Length > 0)
            {
                var found = AssetDatabase.LoadAssetAtPath<MeadowPaintData>(AssetDatabase.GUIDToAssetPath(dataGuids[0]));
                if (found != null)
                {
                    SetTargetData(found);
                    return;
                }
            }
            string[] matGuids = AssetDatabase.FindAssets("t:Material", new[] { "Assets/MeadowGrass" });
            foreach (string guid in matGuids)
            {
                var candidate = AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(guid));
                if (IsGrassMaterial(candidate))
                {
                    targetMaterial = candidate;
                    ResolveCoverMaterial();
                    SyncMaterialStateToWindow();
                    return;
                }
            }
        }

        public void SetTargetData(MeadowPaintData data)
        {
            targetData = data;
            targetMaterial = data != null ? data.material : null;
            ResolveCoverMaterial();
            SyncMaterialStateToWindow();
        }

        public void SetTargetMaterial(Material mat)
        {
            targetMaterial = mat;
            if (targetData != null && targetData.material != mat)
                targetData = null;
            ResolveCoverMaterial();
            SyncMaterialStateToWindow();
        }

        public void ResolveCoverMaterial()
        {
            targetCoverMaterial = null;
            if (targetMaterial != null && (targetData == null || targetData.material != targetMaterial))
            {
                ResolveCoverFromMaterial(targetMaterial);
                return;
            }
            if (targetData != null)
            {
                MeadowProceduralCache cache = MeadowProceduralBuilder.Cache(targetData);
                if (cache != null && cache.coverMaterial != null)
                {
                    targetCoverMaterial = cache.coverMaterial;
                    return;
                }
            }
            if (targetMaterial != null)
                ResolveCoverFromMaterial(targetMaterial);
        }

        private void ResolveCoverFromMaterial(Material mat)
        {
            if (mat == null || !mat.HasProperty("_GrassData")) return;
            string dataPath = AssetDatabase.GetAssetPath(mat.GetTexture("_GrassData"));
            if (string.IsNullOrEmpty(dataPath)) return;
            string folder = System.IO.Path.GetDirectoryName(dataPath)?.Replace('\\', '/');
            if (string.IsNullOrEmpty(folder)) return;
            var cache = AssetDatabase.LoadAssetAtPath<MeadowProceduralCache>(folder + "/Atlas Cache.asset");
            if (cache != null && cache.coverMaterial != null) targetCoverMaterial = cache.coverMaterial;
        }

        private void SyncMaterialStateToWindow()
        {
            Material mat = EffectiveMaterial();
            if (mat == null) return;
            if (mat.HasProperty("_AutoGustEnabled"))
                autoGustEnabled = mat.GetFloat("_AutoGustEnabled") > 0.5f;
            if (mat.HasProperty("_LightingStyle"))
                selectedStyle = mat.GetFloat("_LightingStyle") > 0.5f
                    ? MeadowStylePreset.StylizedGenshin
                    : MeadowStylePreset.RealisticTsushima;
        }

        private Material EffectiveMaterial() => targetMaterial != null ? targetMaterial : (targetData != null ? targetData.material : null);

        private static bool IsGrassMaterial(Material material)
        {
            if (material == null || material.shader == null) return false;
            string name = material.shader.name;
            return name == MeadowProceduralBuilder.ShaderName || name == "Meadow/Grass (BIRP)";
        }

        public void ApplyStylePreset(MeadowStylePreset preset)
        {
            selectedStyle = preset;
            Material mat = EffectiveMaterial();
            if (mat == null) return;
            if (targetCoverMaterial == mat || (targetData != null && targetData.material != mat))
                ResolveCoverMaterial();
            MeadowPaintData effectiveData = (targetData != null && targetData.material == mat) ? targetData : null;
            Undo.RecordObject(mat, preset == MeadowStylePreset.StylizedGenshin ? "应用手绘风格预设" : "应用写实物理预设");
            if (targetCoverMaterial != null) Undo.RecordObject(targetCoverMaterial, "同步远景地表补色");
            MeadowStylePresets.Apply(mat, preset, effectiveData, targetCoverMaterial);
            if (targetCoverMaterial == null) ResolveCoverMaterial();
            SyncMaterialStateToWindow();
            SceneView.RepaintAll();
            Repaint();
        }

        public void ApplyStylizedPreset() => ApplyStylePreset(MeadowStylePreset.StylizedGenshin);

        public void ApplyRealisticPreset() => ApplyStylePreset(MeadowStylePreset.RealisticTsushima);

        public void SetVirtualActor(int slot, Vector3 position, float radius, bool active)
        {
            EnsureSlots();
            int clampedSlot = Mathf.Clamp(slot, 0, 3);
            Vector3 safePos = SanitizeVector3(position);
            float safeRadius = IsFinite(radius) ? Mathf.Max(0f, radius) : 0f;
            virtualActors[clampedSlot] = new VirtualActorSlot
            {
                active = active,
                position = safePos,
                radius = safeRadius
            };
            ApplyVirtualActorsToGlobals();
        }

        public void ApplyVirtualActorsToGlobals()
        {
            EnsureSlots();
            bool changed = false;
            bool anyActive = false;
            for (int i = 0; i < 4; i++)
            {
                VirtualActorSlot slot = virtualActors[i];
                Vector3 safePos = SanitizeVector3(slot.position);
                float safeRadius = IsFinite(slot.radius) ? Mathf.Max(0f, slot.radius) : 0f;
                bool slotEnabled = interactionEnabled && slot.active && safeRadius > 0.001f;
                Vector4 next = slotEnabled
                    ? new Vector4(safePos.x, safePos.y, safePos.z, safeRadius)
                    : Vector4.zero;
                Shader.SetGlobalVector("_UdonMeadowActor" + i, next);
                if (lastPushedActors[i] != next)
                {
                    lastPushedActors[i] = next;
                    changed = true;
                }
                if (slotEnabled) anyActive = true;
            }
            ownsActorGlobals = anyActive;
            if (changed) SceneView.RepaintAll();
        }

        public void ClearVirtualActors()
        {
            EnsureSlots();
            for (int i = 0; i < 4; i++)
                virtualActors[i].active = false;
            ClearActorGlobals();
        }

        public void ClearActorGlobals()
        {
            bool changed = false;
            for (int i = 0; i < 4; i++)
            {
                Shader.SetGlobalVector("_UdonMeadowActor" + i, Vector4.zero);
                if (lastPushedActors[i] != Vector4.zero)
                {
                    lastPushedActors[i] = Vector4.zero;
                    changed = true;
                }
            }
            ownsActorGlobals = false;
            if (changed) SceneView.RepaintAll();
        }

        private void ApplyTimeOverride()
        {
            float safeTime = IsFinite(windTimeOverride) ? Mathf.Max(0f, windTimeOverride) : 0f;
            bool changed = !ownsTimeOverride || lastTimeOverrideEnabled != windTimeOverrideEnabled || !Mathf.Approximately(lastTimeOverrideValue, safeTime);
            Shader.SetGlobalFloat("_MeadowUseTimeOverride", windTimeOverrideEnabled ? 1f : 0f);
            Shader.SetGlobalFloat("_MeadowTimeOverride", safeTime);
            ownsTimeOverride = windTimeOverrideEnabled;
            lastTimeOverrideEnabled = windTimeOverrideEnabled;
            lastTimeOverrideValue = safeTime;
            if (changed) SceneView.RepaintAll();
        }

        private void ClearTimeOverride()
        {
            if (!ownsTimeOverride) return;
            Shader.SetGlobalFloat("_MeadowUseTimeOverride", 0f);
            Shader.SetGlobalFloat("_MeadowTimeOverride", 0f);
            ownsTimeOverride = false;
            lastTimeOverrideEnabled = false;
            lastTimeOverrideValue = 0f;
            SceneView.RepaintAll();
        }

        private void OnGUI()
        {
            EnsureSlots();
            minSize = new Vector2(360f, 480f);
            using (new MeadowEditorUI.WideModeScope(position.width))
            {
                using (new EditorGUILayout.HorizontalScope(EditorStyles.toolbar, GUILayout.Height(21f)))
                {
                    if (GUILayout.Button(new GUIContent("自动发现", "自动查找当前工程中的草地数据或材质"), EditorStyles.toolbarButton))
                        TryAutoDiscoverTargets(true);
                    GUILayout.FlexibleSpace();
                    if (GUILayout.Button(new GUIContent("打开 GrassTool", "打开主面板"), EditorStyles.toolbarButton))
                    {
                        if (targetData != null) MeadowPainterWindow.OpenWith(targetData);
                        else MeadowPainterWindow.Open();
                    }
                }

                using (new MeadowEditorUI.SectionBodyScope(6, 6, 8))
                {
                    EditorGUI.BeginChangeCheck();
                    var nextData = (MeadowPaintData)EditorGUILayout.ObjectField("草地数据", targetData, typeof(MeadowPaintData), false);
                    if (EditorGUI.EndChangeCheck()) SetTargetData(nextData);

                    EditorGUI.BeginChangeCheck();
                    var nextMat = (Material)EditorGUILayout.ObjectField("草地材质", targetMaterial, typeof(Material), false);
                    if (EditorGUI.EndChangeCheck()) SetTargetMaterial(nextMat);

                    targetCoverMaterial = (Material)EditorGUILayout.ObjectField("远景补色材质", targetCoverMaterial, typeof(Material), false);
                    if (EffectiveMaterial() == null)
                        EditorGUILayout.HelpBox("未指定草地材质；4 槽虚拟角色拨草仍可直接预览全局着色器状态。", MessageType.Info);
                }

                activeTab = MeadowEditorUI.TabBar(Mathf.Clamp(activeTab, 0, 2), new[] { "光照与配色", "风场测试", "角色交互" }, 24f);

                scroll = EditorGUILayout.BeginScrollView(scroll);
                {
                    if (activeTab == 0) DrawStyleTab();
                    else if (activeTab == 1) DrawWindTab();
                    else DrawInteractionTab();
                    GUILayout.Space(6f);
                }
                EditorGUILayout.EndScrollView();
            }
        }

        private void DrawStyleTab()
        {
            Material mat = EffectiveMaterial();
            if (MeadowEditorUI.DrawSectionHeader(ref stylePresetOpen, "光照基准与状态"))
            {
                using (new MeadowEditorUI.SectionBodyScope())
                {
                    if (mat != null)
                    {
                        bool instancing = mat.enableInstancing;
                        bool npr = mat.HasProperty("_LightingStyle") && mat.GetFloat("_LightingStyle") > 0.5f;
                        bool alphaToMask = mat.HasProperty("_MeadowAlphaToMask") && mat.GetFloat("_MeadowAlphaToMask") > 0.5f;
                        bool mirrorCull = mat.HasProperty("_CullInMirror") && mat.GetFloat("_CullInMirror") > 0.5f;
                        string statusLine = $"{(npr ? "NPR" : "PBR")} · {(alphaToMask ? "AlphaToMask" : "Early-Z")} · Instancing {(instancing ? "开" : "关")} · 镜面剔除 {(mirrorCull ? "开" : "关")}";
                        EditorGUILayout.LabelField("当前状态", statusLine, MeadowEditorUI.MutedStyle);
                        GUILayout.Space(4f);
                    }

                    using (new EditorGUI.DisabledScope(mat == null))
                    {
                        bool isNpr = mat != null && mat.HasProperty("_LightingStyle") && mat.GetFloat("_LightingStyle") > 0.5f;
                        using (new EditorGUILayout.HorizontalScope())
                        {
                            if (MeadowEditorUI.PresetButton("写实物理 (PBR)", mat != null && !isNpr,
                                "应用写实风浪、薄叶透光与 PBR 光照，自动同步 GroundCover"))
                                ApplyStylePreset(MeadowStylePreset.RealisticTsushima);
                            if (MeadowEditorUI.PresetButton("手绘风格 (NPR)", mat != null && isNpr,
                                "应用分层明暗、边缘光与风浪亮带，自动同步 GroundCover"))
                                ApplyStylePreset(MeadowStylePreset.StylizedGenshin);
                        }
                        GUILayout.Space(3f);
                        if (GUILayout.Button("校验材质并同步远景 GroundCover", GUILayout.Height(23f)) && mat != null)
                        {
                            MeadowGrassShaderGUI.ValidateMaterialSettings(mat);
                            MeadowGroundCover.Sync(mat, targetCoverMaterial);
                            EditorUtility.SetDirty(mat);
                            SceneView.RepaintAll();
                        }
                    }
                }
            }

            if (mat == null) return;

            if (MeadowEditorUI.DrawSectionHeader(ref styleTuneOpen, "快速微调"))
            {
                using (new MeadowEditorUI.SectionBodyScope())
                {
                    MatColor(mat, "_RootColor", "草根颜色");
                    MatColor(mat, "_TipColor", "草尖颜色");
                    MatColor(mat, "_DryColor", "干草颜色");
                    MatSlider(mat, "_DryAmount", "干草比例", 0f, 1f);
                    MatSlider(mat, "_GradientPower", "草根草尖过渡", 0.25f, 4f);

                    MeadowEditorUI.SubSection("光照特征");
                    if (mat.HasProperty("_LightingStyle") && mat.GetFloat("_LightingStyle") > 0.5f)
                    {
                        MatSlider(mat, "_StylizedRimStrength", "风格化边缘光", 0f, 2f);
                        MatSlider(mat, "_StylizedRimPower", "边缘光锐度", 0.5f, 8f);
                        MatColor(mat, "_StylizedRimColor", "边缘光颜色");
                    }
                    else
                    {
                        MatSlider(mat, "_ThinLeafTransmission", "薄叶透光", 0f, 1f);
                        MatSlider(mat, "_LeafThickness", "叶片光学厚度", 0f, 2f);
                        MatSlider(mat, "_Roughness", "叶片粗糙度", 0.15f, 1f);
                    }
                    MatSlider(mat, "_StylizedWindHighlight", "风浪高光带", 0f, 2f);
                    MatColor(mat, "_StylizedWindHighlightColor", "风浪高光颜色");
                }
            }
        }

        private void DrawWindTab()
        {
            Material mat = EffectiveMaterial();
            if (MeadowEditorUI.DrawSectionHeader(ref timeOverrideOpen, "时间定格与预设", windTimeOverrideEnabled ? "定格中" : "实时"))
            {
                using (new MeadowEditorUI.SectionBodyScope())
                {
                    EditorGUI.BeginChangeCheck();
                    windTimeOverrideEnabled = EditorGUILayout.Toggle("定格风场时间", windTimeOverrideEnabled);
                    if (windTimeOverrideEnabled)
                    {
                        EditorGUI.indentLevel++;
                        windTimeOverride = EditorGUILayout.Slider("风场时间 / 秒", windTimeOverride, 0f, 60f);
                        EditorGUI.indentLevel--;
                    }
                    if (EditorGUI.EndChangeCheck()) ApplyTimeOverride();

                    if (windTimeOverrideEnabled && GUILayout.Button("恢复实时时间", GUILayout.Height(22f)))
                    {
                        windTimeOverrideEnabled = false;
                        windTimeOverride = 0f;
                        ClearTimeOverride();
                    }

                    if (mat != null)
                    {
                        GUILayout.Space(4f);
                        if (MeadowEditorUI.SegmentedActionField("风力预设", new[] { "轻风", "自然草浪", "强风" }, out int wIdx))
                        {
                            Undo.RecordObject(mat, "应用风场预设");
                            MeadowWindPresets.Apply(mat, wIdx);
                            NotifyMaterialChanged(mat);
                            SyncMaterialStateToWindow();
                        }
                    }
                }
            }

            if (mat == null) return;

            if (MeadowEditorUI.DrawSectionHeader(ref mainWindOpen, "主风场与自动阵风"))
            {
                using (new MeadowEditorUI.SectionBodyScope())
                {
                    MatSlider(mat, "_WindDirection", "风向 / 度", 0f, 360f);
                    MatSlider(mat, "_WindSpeed", "风速", 0f, 5f);
                    MatSlider(mat, "_WindStrength", "持续风力", 0f, 1.5f);
                    MatSlider(mat, "_GustStrength", "草浪力度", 0f, 1.5f);
                    MatSlider(mat, "_GustSize", "草浪大小 / 米", 2f, 64f);
                    MatSlider(mat, "_WindTurbulence", "横向风扰动", 0f, 1f);
                    MatSlider(mat, "_FlutterStrength", "草尖细动", 0f, 0.5f);

                    if (mat.HasProperty("_AutoGustEnabled"))
                    {
                        MeadowEditorUI.SubSection("自动随机阵风");
                        EditorGUI.BeginChangeCheck();
                        autoGustEnabled = EditorGUILayout.Toggle("启用自动随机阵风", mat.GetFloat("_AutoGustEnabled") > 0.5f);
                        if (EditorGUI.EndChangeCheck())
                        {
                            Undo.RecordObject(mat, "切换自动阵风");
                            mat.SetFloat("_AutoGustEnabled", autoGustEnabled ? 1f : 0f);
                            NotifyMaterialChanged(mat);
                        }
                        if (autoGustEnabled)
                        {
                            EditorGUI.indentLevel++;
                            MatSlider(mat, "_AutoGustStrength", "随机阵风力度", 0f, 1.5f);
                            MatSlider(mat, "_AutoGustScale", "风团尺度 / 米", 4f, 160f);
                            MatSlider(mat, "_AutoGustSpeed", "风团速度 / 米每秒", 0f, 20f);
                            MatSlider(mat, "_AutoGustDensity", "出现频率", 0f, 1f);
                            MatSlider(mat, "_AutoGustInterval", "周期 / 秒", 1f, 40f);
                            EditorGUI.indentLevel--;
                        }
                    }
                }
            }

            if (mat.HasProperty("_LocalGustA") && mat.HasProperty("_LocalFlowA")
                && MeadowEditorUI.DrawSectionHeader(ref localGustOpen, "材质局部阵风 (A / B)"))
            {
                using (new MeadowEditorUI.SectionBodyScope())
                {
                    localGustIndex = MeadowEditorUI.SegmentedField("风场槽位", localGustIndex, new[] { "区域 A", "区域 B" });
                    string regionName = localGustIndex == 0 ? "_LocalGustA" : "_LocalGustB";
                    string flowName = localGustIndex == 0 ? "_LocalFlowA" : "_LocalFlowB";
                    if (mat.HasProperty(regionName) && mat.HasProperty(flowName))
                    {
                        Vector4 region = mat.GetVector(regionName);
                        Vector4 flow = mat.GetVector(flowName);
                        EditorGUI.BeginChangeCheck();
                        Vector3 center = EditorGUILayout.Vector3Field("中心坐标", new Vector3(region.x, region.y, region.z));
                        float rad = EditorGUILayout.Slider("范围 / 米", region.w, 0f, 80f);
                        float dirDeg = EditorGUILayout.Slider("风向 / 度", Mathf.Repeat(Mathf.Atan2(flow.x, flow.y) * Mathf.Rad2Deg, 360f), 0f, 360f);
                        float force = EditorGUILayout.Slider("定向风力", flow.z, 0f, 2f);
                        float swirl = EditorGUILayout.Slider("旋涡强度", flow.w, -2f, 2f);
                        if (EditorGUI.EndChangeCheck())
                        {
                            Undo.RecordObject(mat, "调整局部风场");
                            mat.SetVector(regionName, new Vector4(center.x, center.y, center.z, rad));
                            mat.SetVector(flowName, new Vector4(Mathf.Sin(dirDeg * Mathf.Deg2Rad), Mathf.Cos(dirDeg * Mathf.Deg2Rad), force, swirl));
                            NotifyMaterialChanged(mat);
                        }
                        GUILayout.Space(4f);
                        using (new EditorGUILayout.HorizontalScope())
                        {
                            if (GUILayout.Button("放到视图落点", GUILayout.Height(23f)) && TryViewPoint(out Vector3 pt))
                            {
                                Undo.RecordObject(mat, "放置局部风场");
                                mat.SetVector(regionName, new Vector4(pt.x, pt.y, pt.z, Mathf.Max(8f, region.w)));
                                showWindHandles = true;
                                NotifyMaterialChanged(mat);
                            }
                            if (MeadowEditorUI.TintedButton("Scene 手柄", showWindHandles, null, 23f, GUILayout.Width(92f)))
                            {
                                showWindHandles = !showWindHandles;
                                SceneView.RepaintAll();
                            }
                        }
                    }
                }
            }
        }

        private void DrawInteractionTab()
        {
            Material mat = EffectiveMaterial();
            var controller = MeadowGustZoneSync.GetCachedController();

            if (MeadowEditorUI.DrawSectionHeader(ref actorMasterOpen, "角色拨草总控", interactionEnabled ? "已启用" : "已暂停"))
            {
                using (new MeadowEditorUI.SectionBodyScope())
                {
                    EditorGUI.BeginChangeCheck();
                    interactionEnabled = EditorGUILayout.Toggle("启用角色拨草", interactionEnabled);
                    if (EditorGUI.EndChangeCheck())
                    {
                        if (!EditorApplication.isPlayingOrWillChangePlaymode && controller != null)
                        {
                            Undo.RecordObject(controller, "切换控制器拨草开关");
                            controller.interactionEnabled = interactionEnabled;
                            EditorUtility.SetDirty(controller);
                        }
                        else if (EditorApplication.isPlaying && controller != null)
                        {
                            MeadowEnvironmentControllerEditor.SendControllerEvent(controller,
                                interactionEnabled ? "EnableInteraction" : "DisableInteraction");
                        }
                        if (!EditorApplication.isPlayingOrWillChangePlaymode)
                            ApplyVirtualActorsToGlobals();
                    }

                    if (mat != null)
                    {
                        MatSlider(mat, "_InteractionStrength", "拨草弯曲力度", 0f, 2f);
                        MatSlider(mat, "_InteractionHeight", "垂直影响高度 / 米", 0.1f, 3f);
                    }

                    GUILayout.Space(4f);
                    using (new EditorGUILayout.HorizontalScope())
                    {
                        if (GUILayout.Button(controller != null ? "选中运行控制器" : "创建运行控制器", GUILayout.Height(23f)))
                            MeadowPainterWindow.SelectOrCreateEnvironmentController(true);
                        using (new EditorGUI.DisabledScope(!Application.isPlaying || controller == null))
                        {
                            if (GUILayout.Button("Play: 启用", GUILayout.Height(23f), GUILayout.Width(74f)))
                                MeadowEnvironmentControllerEditor.SendControllerEvent(controller, "EnableInteraction");
                            if (GUILayout.Button("Play: 关闭", GUILayout.Height(23f), GUILayout.Width(74f)))
                                MeadowEnvironmentControllerEditor.SendControllerEvent(controller, "DisableInteraction");
                        }
                    }
                }
            }

            if (MeadowEditorUI.DrawSectionHeader(ref actorSlotsOpen, "虚拟测试点 (_UdonMeadowActor0..3)"))
            {
                using (new MeadowEditorUI.SectionBodyScope())
                {
                    if (EditorApplication.isPlayingOrWillChangePlaymode)
                        EditorGUILayout.HelpBox("Play 模式下虚拟测试点由场景中的 MeadowEnvironmentController 接管，已暂时锁定。", MessageType.Info);

                    using (new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode))
                    {
                        using (new EditorGUILayout.HorizontalScope())
                        {
                            if (MeadowEditorUI.TintedButton("Scene 手柄", showActorGizmos, null, 22f))
                            {
                                showActorGizmos = !showActorGizmos;
                                SceneView.RepaintAll();
                            }
                            if (GUILayout.Button("同步 Globals", GUILayout.Height(22f))) ApplyVirtualActorsToGlobals();
                            if (GUILayout.Button("清空全部", GUILayout.Height(22f))) ClearVirtualActors();
                        }
                        GUILayout.Space(6f);

                        for (int i = 0; i < 4; i++)
                        {
                            VirtualActorSlot slot = virtualActors[i];
                            if (i > 0)
                            {
                                GUILayout.Space(4f);
                                Rect sep = EditorGUILayout.GetControlRect(false, 1f);
                                if (Event.current.type == EventType.Repaint)
                                    EditorGUI.DrawRect(sep, MeadowEditorUI.SubtleLineColor);
                                GUILayout.Space(4f);
                            }

                            using (new EditorGUILayout.HorizontalScope())
                            {
                                EditorGUI.BeginChangeCheck();
                                slot.active = EditorGUILayout.ToggleLeft($"槽位 {i}", slot.active, EditorStyles.boldLabel, GUILayout.Width(72f));
                                Vector4 globalVal = Shader.GetGlobalVector("_UdonMeadowActor" + i);
                                GUILayout.Label($"({globalVal.x:F1}, {globalVal.y:F1}, {globalVal.z:F1} · r={globalVal.w:F2})", MeadowEditorUI.MutedStyle);
                                if (GUILayout.Button("视图落点", EditorStyles.miniButton, GUILayout.Width(62f)) && TryViewPoint(out Vector3 pt))
                                {
                                    slot.position = pt;
                                    slot.active = true;
                                    GUI.changed = true;
                                }
                                if (EditorGUI.EndChangeCheck())
                                {
                                    virtualActors[i] = slot;
                                    ApplyVirtualActorsToGlobals();
                                }
                            }
                            if (slot.active)
                            {
                                EditorGUI.indentLevel++;
                                EditorGUI.BeginChangeCheck();
                                slot.position = EditorGUILayout.Vector3Field("世界坐标", slot.position);
                                slot.radius = EditorGUILayout.Slider("影响半径 / 米", slot.radius, 0f, 5f);
                                if (EditorGUI.EndChangeCheck())
                                {
                                    virtualActors[i] = slot;
                                    ApplyVirtualActorsToGlobals();
                                }
                                EditorGUI.indentLevel--;
                            }
                        }
                    }
                }
            }
        }

        private void OnSceneGUI(SceneView view)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            EnsureSlots();
            if (showActorGizmos && interactionEnabled)
            {
                Color prevColor = Handles.color;
                for (int i = 0; i < 4; i++)
                {
                    VirtualActorSlot slot = virtualActors[i];
                    if (!slot.active || slot.radius <= 0.001f) continue;
                    Handles.color = new Color(0.25f, 0.88f, 0.62f, 0.9f);
                    EditorGUI.BeginChangeCheck();
                    Vector3 newPos = Handles.PositionHandle(slot.position, Quaternion.identity);
                    float newRadius = Handles.RadiusHandle(Quaternion.identity, newPos, slot.radius);
                    if (EditorGUI.EndChangeCheck())
                    {
                        Undo.RecordObject(this, "移动虚拟拨草测试点");
                        virtualActors[i].position = SanitizeVector3(newPos);
                        virtualActors[i].radius = Mathf.Clamp(newRadius, 0.05f, 5f);
                        ApplyVirtualActorsToGlobals();
                        Repaint();
                    }
                    Handles.DrawWireDisc(virtualActors[i].position, Vector3.up, virtualActors[i].radius);
                    Handles.Label(virtualActors[i].position + Vector3.up * 0.4f, $"Actor {i} (r={virtualActors[i].radius:F2}m)");
                }
                Handles.color = prevColor;
            }

            Material mat = EffectiveMaterial();
            if (showWindHandles && mat != null && mat.HasProperty("_LocalGustA"))
            {
                string prop = localGustIndex == 0 ? "_LocalGustA" : "_LocalGustB";
                if (mat.HasProperty(prop))
                {
                    Vector4 region = mat.GetVector(prop);
                    Vector3 pos = new Vector3(region.x, region.y, region.z);
                    Color prevColor = Handles.color;
                    Handles.color = new Color(0.3f, 0.8f, 1f, 0.9f);
                    EditorGUI.BeginChangeCheck();
                    pos = Handles.PositionHandle(pos, Quaternion.identity);
                    float rad = Handles.RadiusHandle(Quaternion.identity, pos, region.w);
                    if (EditorGUI.EndChangeCheck())
                    {
                        Undo.RecordObject(mat, "移动局部风场");
                        mat.SetVector(prop, new Vector4(pos.x, pos.y, pos.z, Mathf.Clamp(rad, 0f, 80f)));
                        NotifyMaterialChanged(mat);
                        Repaint();
                    }
                    Handles.color = prevColor;
                }
            }
        }

        private bool TryViewPoint(out Vector3 point)
        {
            point = Vector3.zero;
            SceneView view = SceneView.lastActiveSceneView;
            if (view == null || view.camera == null) return false;
            Collider surface = targetData != null ? targetData.ResolveSurface() : null;
            if (surface != null && surface.enabled && surface.gameObject.activeInHierarchy)
            {
                if (surface.Raycast(view.camera.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f)), out RaycastHit hit, 10000f))
                {
                    point = hit.point;
                    return true;
                }
            }
            point = view.pivot;
            return true;
        }

        private void MatSlider(Material mat, string property, string label, float min, float max)
        {
            if (mat == null || !mat.HasProperty(property)) return;
            EditorGUI.BeginChangeCheck();
            float next = EditorGUILayout.Slider(label, mat.GetFloat(property), min, max);
            if (EditorGUI.EndChangeCheck())
            {
                Undo.RecordObject(mat, label);
                mat.SetFloat(property, next);
                NotifyMaterialChanged(mat);
            }
        }

        private void MatColor(Material mat, string property, string label)
        {
            if (mat == null || !mat.HasProperty(property)) return;
            EditorGUI.BeginChangeCheck();
            Color next = EditorGUILayout.ColorField(label, mat.GetColor(property));
            if (EditorGUI.EndChangeCheck())
            {
                Undo.RecordObject(mat, label);
                mat.SetColor(property, next);
                NotifyMaterialChanged(mat);
            }
        }

        private void NotifyMaterialChanged(Material mat)
        {
            if (mat == null) return;
            if (targetCoverMaterial == mat || (targetData != null && targetData.material != mat))
                ResolveCoverMaterial();
            MeadowGrassShaderGUI.ValidateMaterialSettings(mat);
            MeadowGroundCover.Sync(mat, targetCoverMaterial);
            EditorUtility.SetDirty(mat);
            SceneView.RepaintAll();
            EditorApplication.QueuePlayerLoopUpdate();
        }

        private static Vector3 SanitizeVector3(Vector3 v) => new Vector3(
            IsFinite(v.x) ? v.x : 0f,
            IsFinite(v.y) ? v.y : 0f,
            IsFinite(v.z) ? v.z : 0f);

        private static bool IsFinite(float v) => !float.IsNaN(v) && !float.IsInfinity(v);
    }
}
