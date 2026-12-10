using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace MeadowGrass.Editor
{
    public sealed partial class MeadowPainterWindow
    {
        private const float FooterHeight = 22f;

        [SerializeField] private int page;
        [SerializeField] private bool scatterPreview = true;
        [SerializeField] private int biomeCategoryTab;
        [SerializeField] private int activeBiomePreset = -1;

        [SerializeField] private bool brushParamsOpen = true;
        [SerializeField] private bool growthOpen = true;
        [SerializeField] private bool scatterBoundsOpen = true;
        [SerializeField] private bool scatterFilterOpen = true;
        [SerializeField] private bool presetsOpen = true;
        [SerializeField] private bool colorsOpen = true;
        [SerializeField] private bool shapeOpen;
        [SerializeField] private bool lightingOpen;
        [SerializeField] private bool distantOpen;
        [SerializeField] private bool qualityOpen = true;
        [SerializeField] private bool lodOpen = true;
        [SerializeField] private bool statsOpen = true;

        // Editor-only UI caches to keep OnGUI/SceneGUI zero-serialization on 500k+ tuft datasets.
        private MeadowProceduralCache cachedProceduralCache;
        private string cachedProceduralFolder;
        private int lastUndoHotControl;
        private int lastUndoGroup;
        private MeadowPaintData lastUndoData;
        private readonly Vector3[] scatterBoundPoints = new Vector3[65];
        private bool scatterBoundValid;
        private Collider scatterBoundSurface;
        private Matrix4x4 scatterBoundMatrix;
        private Vector2 scatterBoundCenter;
        private Vector2 scatterBoundSize;

        private void InvalidatePanelCaches()
        {
            cachedProceduralCache = null;
            cachedProceduralFolder = null;
            scatterBoundValid = false;
            lastUndoHotControl = 0;
            lastUndoData = null;
        }

        private MeadowProceduralCache GetCachedProceduralCache()
        {
            if (data == null || string.IsNullOrEmpty(data.outputFolder)) return null;
            if (cachedProceduralCache != null && cachedProceduralFolder == data.outputFolder)
                return cachedProceduralCache;
            cachedProceduralFolder = data.outputFolder;
            cachedProceduralCache = MeadowProceduralBuilder.Cache(data);
            return cachedProceduralCache;
        }

        private void RecordDataEdit(string label)
        {
            if (data == null) return;
            int hot = GUIUtility.hotControl;
            int group = Undo.GetCurrentGroup();
            if (hot != 0 && hot == lastUndoHotControl && group == lastUndoGroup && data == lastUndoData)
            {
                EditorUtility.SetDirty(data);
                return;
            }
            Undo.RecordObject(data, label);
            lastUndoHotControl = hot;
            lastUndoGroup = group;
            lastUndoData = data;
            EditorUtility.SetDirty(data);
        }

        private void OnGUI()
        {
            minSize = new Vector2(360f, 480f);
            float footerSpace = data != null ? FooterHeight : 0f;

            using (new MeadowEditorUI.WideModeScope(position.width))
            using (new GUILayout.AreaScope(new Rect(0f, 0f, position.width, Mathf.Max(0f, position.height - footerSpace))))
            {
                DrawTopToolbar();

                if (data == null)
                {
                    DrawEmptyState();
                    return;
                }

                if (data.scatter == null) data.scatter = new MeadowScatterSettings();

                using (new MeadowEditorUI.SectionBodyScope(6, 6, 8))
                {
                    EditorGUI.BeginChangeCheck();
                    var selected = (MeadowPaintData)EditorGUILayout.ObjectField("草地数据", data, typeof(MeadowPaintData), false);
                    if (EditorGUI.EndChangeCheck()) SelectData(selected);
                    using (new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode))
                        DrawSurfaceRow();
                }

                page = Mathf.Clamp(page, 0, 4);
                int nextPage = MeadowEditorUI.TabBar(page, new[] { "绘制", "散布", "外观", "环境", "设置" }, 24f);
                if (nextPage != page)
                {
                    EndStroke();
                    page = nextPage;
                    scroll = Vector2.zero;
                    UpdateInteractionPreview();
                    SceneView.RepaintAll();
                }

                scroll = EditorGUILayout.BeginScrollView(scroll);
                {
                    if (!MeadowProceduralBuilder.IsProcedural(data))
                    {
                        using (new MeadowEditorUI.SectionBodyScope(6, 4, 8))
                        {
                            EditorGUILayout.HelpBox("当前资产为旧版烘焙网格，可复制为程序化草地并保留全部种植位置。", MessageType.Warning);
                            if (GUILayout.Button("复制为程序化草地", GUILayout.Height(24f))) CopyProcedural();
                        }
                    }

                    if (EditorApplication.isPlaying)
                    {
                        using (new MeadowEditorUI.SectionBodyScope(6, 2, 8))
                            EditorGUILayout.HelpBox("播放模式下暂停编辑。", MessageType.Info);
                    }

                    using (new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode))
                    {
                        if (page == 0) DrawBrushPage();
                        else if (page == 1) DrawScatterPage();
                        else if (page == 2) DrawLookPage();
                        else if (page == 3) DrawEnvironmentPage();
                        else DrawAdvancedPage();
                    }

                    if (!string.IsNullOrEmpty(error) || !string.IsNullOrEmpty(rangeWarning) || !string.IsNullOrEmpty(feedback))
                    {
                        using (new MeadowEditorUI.SectionBodyScope(4, 8, 8))
                        {
                            if (!string.IsNullOrEmpty(error)) EditorGUILayout.HelpBox(error, MessageType.Error);
                            if (!string.IsNullOrEmpty(rangeWarning)) EditorGUILayout.HelpBox(rangeWarning, MessageType.Warning);
                            if (!string.IsNullOrEmpty(feedback)) EditorGUILayout.LabelField(feedback, MeadowEditorUI.MutedStyle);
                        }
                    }
                    GUILayout.Space(6f);
                }
                EditorGUILayout.EndScrollView();
            }

            if (data != null)
                using (new GUILayout.AreaScope(new Rect(0f, position.height - FooterHeight, position.width, FooterHeight)))
                    DrawFooter();
        }

        private void DrawTopToolbar()
        {
            using (new EditorGUILayout.HorizontalScope(EditorStyles.toolbar, GUILayout.Height(21f)))
            {
                using (new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode))
                {
                    if (GUILayout.Button(new GUIContent("新建", "新建独立草地资产与材质"), EditorStyles.toolbarButton))
                        CreateQuickData();
                }
                using (new EditorGUI.DisabledScope(data == null))
                {
                    if (GUILayout.Button(new GUIContent("定位数据", "在 Project 窗口中定位当前草地数据"), EditorStyles.toolbarButton))
                        EditorGUIUtility.PingObject(data);
                }
                using (new EditorGUI.DisabledScope(data == null || data.material == null))
                {
                    if (GUILayout.Button(new GUIContent("选中材质", "在 Inspector 中查看当前草地材质"), EditorStyles.toolbarButton))
                        Selection.activeObject = data.material;
                }
                GUILayout.FlexibleSpace();
                if (GUILayout.Button(new GUIContent("预览与测试", "打开风场、光照与角色交互测试窗口"), EditorStyles.toolbarButton))
                    MeadowTestingWindow.Open();
            }
        }

        private void DrawEmptyState()
        {
            using (new MeadowEditorUI.SectionBodyScope(12, 12, 10))
            {
                EditorGUILayout.HelpBox("选择一份已有的草地数据资产，或新建一份独立草地开始绘制。", MessageType.Info);
                GUILayout.Space(4f);
                EditorGUI.BeginChangeCheck();
                var picked = (MeadowPaintData)EditorGUILayout.ObjectField("已有草地数据", null, typeof(MeadowPaintData), false);
                if (EditorGUI.EndChangeCheck() && picked != null) SelectData(picked);
                GUILayout.Space(8f);
                using (new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode))
                {
                    if (MeadowEditorUI.TintedButton("新建草地", true, "在 Assets/MeadowGrass/Meadows 下创建新草地数据与材质", 26f))
                        CreateQuickData();
                }
            }
        }

        private void DrawSurfaceRow()
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                EditorGUI.BeginChangeCheck();
                var target = (Collider)EditorGUILayout.ObjectField("生长地面", surface, typeof(Collider), true);
                if (EditorGUI.EndChangeCheck()) BindSurface(target);

                Collider selectedCollider = Selection.activeGameObject != null
                    ? Selection.activeGameObject.GetComponent<Collider>() : null;
                using (new EditorGUI.DisabledScope(selectedCollider == null))
                {
                    if (GUILayout.Button(new GUIContent("拾取", "使用当前 Hierarchy 选中物体的碰撞体"),
                        EditorStyles.miniButton, GUILayout.Width(40f)))
                        BindSurface(selectedCollider);
                }
            }
            if (surface == null)
                EditorGUILayout.HelpBox("请指定带 Collider 的生长地面，或在场景选中地面后点「拾取」。", MessageType.Warning);
        }

        private void BindSurface(Collider target)
        {
            EndStroke(); painting = false;
            if (HasDraft && (target == null || GlobalObjectId.GetGlobalObjectIdSlow(target).ToString() != brushDraft.surfaceId))
            { error = "请先生成或清除当前地面的待生成笔迹。"; return; }
            if (target != null && string.IsNullOrEmpty(target.gameObject.scene.path))
            {
                error = "地面位于未保存场景中，请先保存场景。";
                return;
            }
            Undo.RecordObject(data, "绑定生长地面");
            surface = target;
            data.SetSurface(surface);
            EditorUtility.SetDirty(data);
            error = null;
            CenterScatterOnView();
        }

        private void SelectData(MeadowPaintData selected)
        {
            EndStroke(); painting = false; data = selected; error = feedback = null;
            activeBiomePreset = -1;
            InvalidatePanelCaches();
            surface = data == null ? null : data.ResolveSurface();
            stats = data == null ? null : MeadowPaintBuilder.GetStatistics(data);
            settingsChanged = false; dirty.Clear(); rangeWarning = null;
            LoadDraft();
            MarkRendererUpdate();
            if (data != null && data.scatter == null) data.scatter = new MeadowScatterSettings();
        }

        private void DrawBrushPage()
        {
            using (new MeadowEditorUI.SectionBodyScope(8, 6, 10))
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    var names = new[] { "种植", "擦除", "高度" };
                    var icons = new[]
                    {
                        "d_TerrainInspector.TerrainToolPlants",
                        "TreeEditor.Trash",
                        "d_TerrainInspector.TerrainToolRaise"
                    };
                    Color prevBg = GUI.backgroundColor;
                    Vector2 prevIconSize = EditorGUIUtility.GetIconSize();
                    EditorGUIUtility.SetIconSize(new Vector2(14f, 14f));
                    for (int i = 0; i < names.Length; i++)
                    {
                        GUIStyle segStyle = i == 0 ? EditorStyles.miniButtonLeft
                            : (i == names.Length - 1 ? EditorStyles.miniButtonRight : EditorStyles.miniButtonMid);
                        GUI.backgroundColor = mode == i ? MeadowEditorUI.ActiveButtonTint : prevBg;
                        Texture icon = EditorGUIUtility.IconContent(icons[i]).image;
                        if (GUILayout.Button(new GUIContent(" " + names[i], icon), segStyle, GUILayout.Height(25f)) && mode != i)
                        {
                            EndStroke();
                            mode = i;
                        }
                    }
                    EditorGUIUtility.SetIconSize(prevIconSize);
                    GUI.backgroundColor = prevBg;

                    GUILayout.Space(6f);
                    using (new EditorGUI.DisabledScope(!SurfaceReady()))
                    {
                        string toggleLabel = painting ? "绘制中" : "开始绘制";
                        string toggleTip = painting ? "点击暂停 Scene 画笔捕获" : "开启 Scene 绘制（左键涂抹 · Shift 擦除 · Alt 旋转视角）";
                        if (MeadowEditorUI.TintedButton(toggleLabel, painting, toggleTip, 25f, GUILayout.Width(82f)))
                        {
                            EndStroke();
                            painting = !painting;
                            SceneView.RepaintAll();
                        }
                    }
                }

                GUILayout.Space(4f);
                EditorGUILayout.LabelField("Scene 左键涂抹 · Shift 临时擦除 · Alt 旋转视角", MeadowEditorUI.MutedStyle);
                GUILayout.Space(2f);

                EditorGUI.BeginChangeCheck();
                bool nextLightweight = EditorGUILayout.Toggle(
                    new GUIContent("轻量预刷模式", "先在场景勾画笔迹范围再统一生成，大面积绘制更流畅；关闭则实时生成草叶。"),
                    lightweightPreview);
                if (EditorGUI.EndChangeCheck())
                {
                    EndStroke();
                    if (!nextLightweight && HasDraft)
                        error = "请先生成或清除待生成笔迹，再切换实时草叶。";
                    else
                    {
                        lightweightPreview = nextLightweight;
                        error = null;
                        SceneView.RepaintAll();
                    }
                }

                if (!lightweightPreview)
                {
                    EditorGUI.indentLevel++;
                    fullPreview = EditorGUILayout.Toggle(
                        new GUIContent("忽略距离裁切预览", "仅在 Scene 绘制时忽略距离淡出，不影响 Game 视图。"),
                        fullPreview);
                    EditorGUI.indentLevel--;
                }
            }

            if (HasDraft)
            {
                MeadowEditorUI.DrawStaticHeader("待生成笔迹", $"{brushDraft.strokes.Count:N0} 笔");
                using (new MeadowEditorUI.SectionBodyScope(6, 8, 10))
                {
                    EditorGUILayout.LabelField("绿：种植 · 红：擦除 · 黄：高度。确认后统一生成，支持 Ctrl+Z 整批撤销。", MeadowEditorUI.MutedStyle);
                    GUILayout.Space(4f);
                    using (new EditorGUILayout.HorizontalScope())
                    {
                        using (new EditorGUI.DisabledScope(!SurfaceReady()))
                        {
                            if (MeadowEditorUI.TintedButton("生成草地", true, "统一计算待生成笔迹，可取消或整批撤销", 24f))
                                GenerateDraft();
                        }
                        if (GUILayout.Button(new GUIContent("清除笔迹", "清除待生成笔迹，可撤销"), GUILayout.Height(24f), GUILayout.Width(84f)))
                            ClearDraft();
                    }
                }
            }

            if (MeadowEditorUI.DrawSectionHeader(ref brushParamsOpen, "笔刷参数"))
            {
                using (new MeadowEditorUI.SectionBodyScope())
                {
                    radius = EditorGUILayout.Slider(new GUIContent("笔刷半径 / 米", "世界坐标半径"), radius, 0.2f, 50f);
                    float[] radiusPresets = { 1f, 3f, 8f, 20f };
                    int activeR = -1;
                    for (int i = 0; i < radiusPresets.Length; i++)
                        if (Mathf.Approximately(radius, radiusPresets[i])) { activeR = i; break; }
                    if (MeadowEditorUI.SegmentedActionField("快捷半径", new[] { "1m", "3m", "8m", "20m" }, out int clickedR, activeR))
                        radius = radiusPresets[clickedR];

                    uniformBrush = EditorGUILayout.Toggle(
                        new GUIContent("均匀满密笔刷", "画过区域按目标密度均匀铺满，重复涂抹不产生叠加不均。"),
                        uniformBrush);
                    if (!uniformBrush || mode == 2)
                    {
                        strength = EditorGUILayout.Slider(new GUIContent("强度", "控制间距稀疏度与擦除/高度调整幅度"), strength, 0.01f, 1f);
                        hardness = EditorGUILayout.Slider("边缘硬度", hardness, 0f, 1f);
                    }
                    if (mode == 2)
                        targetHeight = EditorGUILayout.Slider("目标高度倍率", targetHeight, 0.2f, 4f);
                }
            }

            if (MeadowEditorUI.DrawSectionHeader(ref growthOpen, "覆盖与生长"))
            {
                using (new MeadowEditorUI.SectionBodyScope())
                {
                    DrawGrowth(false);
                    GUILayout.Space(4f);
                    using (new EditorGUI.DisabledScope(!SurfaceReady() || data.tufts.Count == 0))
                    {
                        if (GUILayout.Button(new GUIContent("补密已有草地", "在现有草簇空隙中按当前密度补种"), GUILayout.Height(23f)))
                            DensifyExisting();
                    }
                }
            }
        }

        private bool SurfaceReady() => surface != null && surface.enabled && surface.gameObject.activeInHierarchy
            && !string.IsNullOrEmpty(surface.gameObject.scene.path);

        private void DrawGrowth(bool scatter)
        {
            if (MeadowEditorUI.SegmentedActionField("覆盖档位", new[] { "疏草", "草甸", "茂密" }, out int coverageIdx))
            {
                EndStroke();
                Undo.RecordObject(data, "草地覆盖预设");
                MeadowPaintBuilder.ApplyCoveragePreset(data, coverageIdx);
                data.scatter.density = data.settings.tuftsPerSquareMeter;
                settingsChanged = true;
                EditorUtility.SetDirty(data);
            }

            float curDensity = scatter ? data.scatter.density : data.settings.tuftsPerSquareMeter;
            Vector2 curHeight = data.settings.height;
            float curSlope = data.settings.maximumSlope;

            EditorGUI.BeginChangeCheck();
            float nextDensity = EditorGUILayout.Slider("密度 / 簇每平方米", curDensity, 1f, 60f);
            Vector2 nextHeight = MeadowEditorUI.InlineVector2("草高范围 / 米", curHeight, "最小", "最大");
            float nextSlope = EditorGUILayout.Slider("最大坡度 / 度", curSlope, 0f, 85f);
            if (EditorGUI.EndChangeCheck())
            {
                bool changed = !Mathf.Approximately(nextDensity, curDensity)
                    || nextHeight != curHeight
                    || !Mathf.Approximately(nextSlope, curSlope);
                if (changed)
                {
                    EndStroke();
                    RecordDataEdit("草地生长设置");
                    if (scatter) data.scatter.density = nextDensity;
                    else data.settings.tuftsPerSquareMeter = nextDensity;
                    if (nextHeight != curHeight)
                    {
                        data.settings.height = nextHeight;
                        settingsChanged = true;
                    }
                    data.settings.maximumSlope = nextSlope;
                }
            }
        }

        private void DrawScatterPage()
        {
            var sc = data.scatter;

            if (MeadowEditorUI.DrawSectionHeader(ref scatterBoundsOpen, "散布范围"))
            {
                using (new MeadowEditorUI.SectionBodyScope())
                {
                    EditorGUI.BeginChangeCheck();
                    Vector2 nextCenter = MeadowEditorUI.InlineVector2("中心坐标 / 米", sc.center, "X", "Z");
                    Vector2 nextSize = MeadowEditorUI.InlineVector2("区域尺寸 / 米", sc.size, "宽", "长");
                    bool nextPreview = EditorGUILayout.Toggle("显示范围框", scatterPreview);
                    if (EditorGUI.EndChangeCheck())
                    {
                        if (nextCenter != sc.center || nextSize != sc.size)
                        {
                            RecordDataEdit("调整散布范围");
                            sc.center = nextCenter;
                            sc.size = nextSize;
                            scatterBoundValid = false;
                        }
                        scatterPreview = nextPreview;
                        SceneView.RepaintAll();
                    }

                    GUILayout.Space(4f);
                    using (new EditorGUILayout.HorizontalScope())
                    {
                        if (GUILayout.Button("定位到视图", GUILayout.Height(23f))) CenterScatterOnView();
                        using (new EditorGUI.DisabledScope(surface == null))
                        {
                            if (GUILayout.Button("匹配整个地面", GUILayout.Height(23f)))
                            {
                                Undo.RecordObject(data, "设置散布范围");
                                sc.center = new Vector2(surface.bounds.center.x, surface.bounds.center.z);
                                sc.size = new Vector2(surface.bounds.size.x, surface.bounds.size.z);
                                scatterBoundValid = false;
                                EditorUtility.SetDirty(data);
                                SceneView.RepaintAll();
                            }
                        }
                    }
                }
            }

            if (MeadowEditorUI.DrawSectionHeader(ref scatterFilterOpen, "生态筛选"))
            {
                using (new MeadowEditorUI.SectionBodyScope())
                {
                    DrawGrowth(true);

                    EditorGUI.BeginChangeCheck();
                    float nextCoverage = EditorGUILayout.Slider("斑块覆盖", sc.coverage, 0f, 1f);
                    float nextPatchSize = sc.patchSize;
                    if (nextCoverage < 0.999f)
                    {
                        EditorGUI.indentLevel++;
                        nextPatchSize = EditorGUILayout.Slider("斑块尺度 / 米", sc.patchSize, 0.5f, 64f);
                        EditorGUI.indentLevel--;
                    }
                    float nextEdgeFade = EditorGUILayout.Slider("边缘过渡 / 米", sc.edgeFade, 0f, 20f);
                    Vector2 nextElevation = MeadowEditorUI.InlineVector2("海拔范围 / 米", sc.elevation, "最小", "最大");
                    var nextLayer = (TerrainLayer)EditorGUILayout.ObjectField(
                        new GUIContent("地表图层", "留空则不按 Terrain 图层筛选"), sc.terrainLayer, typeof(TerrainLayer), false);
                    var nextMask = (Texture2D)EditorGUILayout.ObjectField(
                        new GUIContent("密度遮罩", "白色种草、黑色留空；纹理需开启 Read/Write"), sc.mask, typeof(Texture2D), false);
                    int nextSeed = EditorGUILayout.IntField("随机种子", data.settings.seed);
                    int nextReplaceIdx = MeadowEditorUI.SegmentedField("写入方式", sc.replaceRegion ? 1 : 0, new[] { "追加种植", "替换框内" });
                    bool nextReplace = nextReplaceIdx == 1;
                    if (EditorGUI.EndChangeCheck())
                    {
                        bool changed = !Mathf.Approximately(nextCoverage, sc.coverage)
                            || !Mathf.Approximately(nextPatchSize, sc.patchSize)
                            || !Mathf.Approximately(nextEdgeFade, sc.edgeFade)
                            || nextElevation != sc.elevation
                            || nextLayer != sc.terrainLayer
                            || nextMask != sc.mask
                            || nextSeed != data.settings.seed
                            || nextReplace != sc.replaceRegion;
                        if (changed)
                        {
                            RecordDataEdit("调整散布筛选");
                            sc.coverage = nextCoverage;
                            sc.patchSize = nextPatchSize;
                            sc.edgeFade = nextEdgeFade;
                            sc.elevation = nextElevation;
                            sc.terrainLayer = nextLayer;
                            sc.mask = nextMask;
                            data.settings.seed = nextSeed;
                            sc.replaceRegion = nextReplace;
                        }
                    }
                }
            }

            long estimate = MeadowAreaFill.Estimate(sc.Region, sc.density);
            bool tooLarge = MeadowProceduralBuilder.IsProcedural(data) && estimate > MeadowScatter.MaximumCandidates;
            MeadowEditorUI.DrawStaticHeader("执行散布", $"约 {estimate:N0} 簇");
            using (new MeadowEditorUI.SectionBodyScope())
            {
                EditorGUILayout.LabelField("预计记录量", $"约 {estimate * 48d / 1048576:N1} MiB（未计遮罩与坡度过滤）", MeadowEditorUI.MutedStyle);
                if (tooLarge)
                    EditorGUILayout.HelpBox("范围超过单份数据纹理容量，请缩小范围或分区散布。", MessageType.Warning);
                GUILayout.Space(4f);
                using (new EditorGUI.DisabledScope(!SurfaceReady() || estimate < 1 || tooLarge))
                {
                    if (MeadowEditorUI.TintedButton(sc.replaceRegion ? "重新散布此区域" : "执行散布生成", true, null, 25f))
                        RunScatter();
                }
            }
        }

        private void CenterScatterOnView()
        {
            if (data == null) return;
            Undo.RecordObject(data, "设置散布中心");
            Vector3 center = surface == null ? Vector3.zero : surface.bounds.center;
            var view = SceneView.lastActiveSceneView;
            if (view != null && view.camera != null && surface != null && surface.enabled && surface.gameObject.activeInHierarchy)
            {
                Ray ray = view.camera.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
                if (surface.Raycast(ray, out var hit, 10000f)) center = hit.point;
                else center = surface.ClosestPoint(view.pivot);
            }
            data.scatter.center = new Vector2(center.x, center.z);
            scatterBoundValid = false;
            EditorUtility.SetDirty(data); SceneView.RepaintAll();
        }

        private void RunScatter()
        {
            EndStroke(); painting = false;
            try
            {
                error = null;
                if (settingsChanged) RebuildAll();
                if (!string.IsNullOrEmpty(error)) return;
                Undo.IncrementCurrentGroup(); int group = Undo.GetCurrentGroup();
                Undo.RegisterCompleteObjectUndo(data, "自动散布草地");
                var result = MeadowScatter.Apply(data, surface, p => EditorUtility.DisplayCancelableProgressBar("自动散布", "计算生长位置", p));
                if (!result.cancelled)
                {
                    EditorUtility.SetDirty(data);
                    RebuildAll();
                    feedback = $"新增 {result.added:N0} 簇；过滤 {result.masked + result.steep + result.missed:N0} 个候选。";
                }
                else feedback = "已取消，草地保持原状。";
                Undo.CollapseUndoOperations(group);
            }
            catch (Exception e) { error = e.Message; Debug.LogException(e); }
            finally { EditorUtility.ClearProgressBar(); Repaint(); }
        }

        private void DrawLookPage()
        {
            if (data.material == null)
            {
                using (new MeadowEditorUI.SectionBodyScope())
                    EditorGUILayout.HelpBox("请在「设置」页指定草地材质。", MessageType.Warning);
                return;
            }

            if (data.material.HasProperty("_LightingStyle")
                && MeadowEditorUI.DrawSectionHeader(ref presetsOpen, "生态预设", null, "更多 ▾", ShowQuickPresetMenu))
            {
                using (new MeadowEditorUI.SectionBodyScope())
                {
                    biomeCategoryTab = MeadowEditorUI.SegmentedButtons(Mathf.Clamp(biomeCategoryTab, 0, 2),
                        new[] { "写实", "手绘", "地貌" }, 21f);
                    GUILayout.Space(5f);
                    if (biomeCategoryTab == 0)
                    {
                        DrawBiomeButtonRow(
                            "雪芒原野", MeadowBiomePreset.SilverPampas, "高垂银白芒穗配深绿细叶",
                            "红花石蒜", MeadowBiomePreset.CrimsonSpiderLily, "深绿细草配成簇红花石蒜");
                        DrawBiomeButtonRow(
                            "秋风长草", MeadowBiomePreset.WindSweptSedge, "无花穗，修长偏黄秋草",
                            "枯秋芦苇", MeadowBiomePreset.AutumnMarshReed, "较高枯黄芦苇与成簇白穗");
                    }
                    else if (biomeCategoryTab == 1)
                    {
                        DrawBiomeButtonRow(
                            "田园花甸", MeadowBiomePreset.PastoralWildflower, "柔和色块草毯配多色野花",
                            "晴空草坡", MeadowBiomePreset.SunlitHillside, "手绘草坡，带风向麦浪高光");
                        DrawBiomeButtonRow(
                            "清风草甸", MeadowBiomePreset.BreezyCelMeadow, "分层手绘明暗与柔和风浪",
                            "暖绒柔坡", MeadowBiomePreset.VelvetCloudSlope, "圆尖草团，受光均匀平缓");
                    }
                    else
                    {
                        DrawBiomeButtonRow(
                            "黄金高地", MeadowBiomePreset.GoldenHighland, "深褐草根过渡到金黄草尖",
                            "暮蓝星花", MeadowBiomePreset.TwilightBluebloom, "深青细草配低亮蓝花簇");
                        DrawBiomeButtonRow(
                            "精修草坪", MeadowBiomePreset.ManicuredLawn, "高密平剪草坪，带交替压纹",
                            "极地苔原", MeadowBiomePreset.ArcticTundra, "低矮垫状苔藓、褐红斑块与稀疏棉草");
                    }
                }
            }

            if (MeadowEditorUI.DrawSectionHeader(ref colorsOpen, "色彩与地表融色"))
            {
                using (new MeadowEditorUI.SectionBodyScope())
                {
                    MatColor("_RootColor", "草根颜色");
                    MatColor("_TipColor", "草尖颜色");
                    MatColor("_DryColor", "干草颜色");
                    MatSlider("_DryAmount", "干草比例", 0f, 1f);
                    if (data.material.HasProperty("_MacroColorMix"))
                        MatSlider("_MacroColorMix", "大范围色带", 0f, 1f, "用大尺度噪波打散小块重复斑点。");
                    if (data.material.HasProperty("_StylizedColorMix"))
                    {
                        MatSlider("_StylizedColorMix", "冷暖斑块混合", 0f, 1f, "在底色上叠加世界空间冷暖两层色块。");
                        if (data.material.GetFloat("_StylizedColorMix") > 0.001f)
                        {
                            EditorGUI.indentLevel++;
                            MatColor("_StylizedWarmColor", "暖色斑块");
                            MatColor("_StylizedCoolColor", "冷色斑块");
                            EditorGUI.indentLevel--;
                        }
                    }
                    if (data.material.HasProperty("_LawnStripeStrength"))
                    {
                        MatSlider("_LawnStripeStrength", "草坪压纹条带", 0f, 1f, "交替明暗修剪条纹，0 为关闭。");
                        if (data.material.GetFloat("_LawnStripeStrength") > 0.001f)
                        {
                            EditorGUI.indentLevel++;
                            MatSlider("_LawnStripeWidth", "条带宽度 / 米", 0.5f, 12f);
                            EditorGUI.indentLevel--;
                        }
                    }

                    if (data.material.HasProperty("_GroundColorBlend"))
                    {
                        bool hasGroundMap = data.material.GetTexture("_GroundColorMap") != null;
                        MeadowEditorUI.SubSection("地表融色");
                        MatSlider("_GroundColorBlend", "草根融地强度", 0f, 1f, "0 关闭；调高后草根颜色向地表贴合。");
                        if (data.material.GetFloat("_GroundColorBlend") > 0.001f)
                        {
                            EditorGUI.indentLevel++;
                            MatSlider("_GroundColorHeight", "融地过渡高度", 0.15f, 2f, "控制地表色向上过渡的范围。");
                            EditorGUI.indentLevel--;
                        }
                        Rect bakeRow = EditorGUILayout.GetControlRect(true, 22f);
                        Rect bakeField = EditorGUI.PrefixLabel(bakeRow, new GUIContent("地表色图", hasGroundMap ? "已绑定烘焙地表色图" : "未烘焙"));
                        float clearW = hasGroundMap ? 54f : 0f;
                        float gap = hasGroundMap ? 4f : 0f;
                        using (new EditorGUI.DisabledScope(surface == null))
                        {
                            if (GUI.Button(new Rect(bakeField.x, bakeField.y, bakeField.width - clearW - gap, bakeField.height),
                                new GUIContent(hasGroundMap ? "重新烘焙地表色图" : "烘焙地形融合色图",
                                    "采样当前地形或地面材质，生成 512x512 地表色图并同步远景")))
                            {
                                try
                                {
                                    var res = MeadowTerrainColorBaker.Bake(data, MeadowTerrainColorBaker.DefaultResolution, surface);
                                    feedback = $"已从 {res.sourceSummary} 烘焙地形融合色图。";
                                    error = null;
                                }
                                catch (Exception ex) { error = ex.Message; Debug.LogException(ex); }
                                Repaint();
                            }
                        }
                        if (hasGroundMap && GUI.Button(new Rect(bakeField.xMax - clearW, bakeField.y, clearW, bakeField.height),
                            new GUIContent("清除", "关闭草根融地并解绑色图")))
                        {
                            MeadowTerrainColorBaker.Clear(data);
                            feedback = "已清除地形融合色图。";
                            Repaint();
                        }
                    }
                }
            }

            if (MeadowEditorUI.DrawSectionHeader(ref shapeOpen, "草叶与花冠形态", data.settings.plumes ? "含花穗" : "纯草叶"))
            {
                using (new MeadowEditorUI.SectionBodyScope())
                {
                    if (data.material.HasProperty("_BladeStyle"))
                    {
                        EditorGUI.BeginChangeCheck();
                        int nextBladeStyle = EditorGUILayout.Popup(
                            new GUIContent("草簇造型", "实时切换叶片轮廓与排布，无需重建网格。"),
                            Mathf.Clamp(Mathf.RoundToInt(data.material.GetFloat("_BladeStyle")), 0, 5),
                            new[]
                            {
                                "0 · 自然细叶",
                                "1 · 饱满手绘",
                                "2 · 放射草簇",
                                "3 · 圆尖草团",
                                "4 · 平剪草坪",
                                "5 · 垫状苔藓"
                            });
                        if (EditorGUI.EndChangeCheck())
                        {
                            Undo.RecordObject(data.material, "切换草簇造型");
                            data.material.SetFloat("_BladeStyle", nextBladeStyle);
                            MaterialChanged();
                        }
                    }
                    MatSlider("_HeightScale", "高度倍率", 0.1f, 3f);
                    MatSlider("_WidthScale", "宽度倍率", 0.1f, 3f);
                    MatSlider("_Bend", "自然弯曲", 0f, 1f);
                    MatSlider("_TipDroop", "草尖下垂", 0f, 1f);
                    if (data.material.HasProperty("_CanopyVariation"))
                        MatSlider("_CanopyVariation", "高低层次", 0f, 1f, "拉开底层短草与表层长草的高度差。");
                    if (data.material.HasProperty("_ClumpCoherence"))
                    {
                        MatSlider("_SideCurve", "横向弧度", 0f, 0.6f);
                        MatSlider("_BladeTwist", "草尖扭转", 0f, 1.5f);
                        MatSlider("_BladeTaper", "收尖程度", 0.3f, 2f);
                        MatSlider("_InterleavedDirections", "叶片交错朝向", 0f, 1f, "错开同簇叶面朝向，保留草根和花穗位置。");
                    }
                    if (data.material.HasProperty("_MainTex"))
                    {
                        EditorGUI.BeginChangeCheck();
                        Texture nextBladeTex = (Texture)EditorGUILayout.ObjectField(
                            new GUIContent("叶片表面贴图", "可选草叶表面纹理；未开启贴图裁切时不触发透明裁切。"),
                            data.material.GetTexture("_MainTex"), typeof(Texture), false);
                        if (EditorGUI.EndChangeCheck())
                        {
                            Undo.RecordObject(data.material, "切换叶片表面贴图");
                            data.material.SetTexture("_MainTex", nextBladeTex);
                            MaterialChanged();
                        }
                    }

                    if (data.material.HasProperty("_ClumpCoherence"))
                    {
                        MeadowEditorUI.SubSection("花穗与顶冠");
                        EditorGUI.BeginChangeCheck();
                        bool plumes = EditorGUILayout.Toggle("启用花穗几何", data.settings.plumes);
                        if (EditorGUI.EndChangeCheck())
                        {
                            EndStroke();
                            Undo.RecordObject(data, "切换花穗几何");
                            data.settings.plumes = plumes;
                            EditorUtility.SetDirty(data);
                            settingsChanged = true;
                        }
                        if (plumes)
                        {
                            EditorGUI.indentLevel++;
                            EditorGUI.BeginChangeCheck();
                            int nextCrownStyle = EditorGUILayout.Popup(
                                new GUIContent("顶冠形态", "切换后自动重建网格，中远景随 LOD 简化。"),
                                Mathf.Clamp(data.settings.plumeStyle, 0, 4),
                                new[]
                                {
                                    "0 · 单穗",
                                    "1 · 垂芒穗",
                                    "2 · 石蒜花",
                                    "3 · 野花簇",
                                    "4 · 棉草球"
                                });
                            if (EditorGUI.EndChangeCheck())
                            {
                                EndStroke();
                                Undo.RecordObjects(new UnityEngine.Object[] { data, data.material }, "切换顶冠几何形态");
                                data.settings.plumeStyle = nextCrownStyle;
                                if (data.material.HasProperty("_MeadowPlumeStyle"))
                                    data.material.SetFloat("_MeadowPlumeStyle", nextCrownStyle);
                                EditorUtility.SetDirty(data);
                                settingsChanged = true;
                                MaterialChanged();
                                RebuildAll();
                            }
                            MatColor("_PlumeColor", "花穗颜色");
                            MatSlider("_PlumeDensity", "带穗比例", 0f, 1f, "启用穗部压缩后，修改需点击底栏更新。");
                            if (data.material.HasProperty("_CrownCluster"))
                                MatSlider("_CrownCluster", "聚落集中度", 0f, 1f, "0 均匀分布；调高后按片成簇分布。");
                            MatSlider("_PlumeWidth", "顶冠宽度 / 米", 0.02f, 0.25f);
                            MatSlider("_PlumeLength", "顶冠尺寸比例", 0.1f, 0.55f);
                            MatSlider("_PlumeHeight", "穗秆高度倍率", 0.8f, 1.6f);
                            MatSlider("_PlumeFeather", "羽化与收尖", 0f, 1f);
                            MatSlider("_PlumeVariation", "形态随机度", 0f, 1f);
                            MatSlider("_PlumeArch", "垂散弧度", 0f, 1f);
                            if (data.material.HasProperty("_CrownColorVariation"))
                                MatSlider("_CrownColorVariation", "多色野花混播", 0f, 1f, "按区域混播多种野花颜色。");
                            MatSlider("_CrownEmission", "花冠自发光", 0f, 3f, "仅对花冠生效，0 为关闭。");
                            EditorGUI.indentLevel--;
                        }
                    }
                }
            }

            bool isNpr = data.material.HasProperty("_LightingStyle") && data.material.GetFloat("_LightingStyle") > 0.5f;
            if (MeadowEditorUI.DrawSectionHeader(ref lightingOpen, "光照、云影与抗闪烁", isNpr ? "NPR" : "PBR"))
            {
                using (new MeadowEditorUI.SectionBodyScope())
                {
                    if (data.material.HasProperty("_LightingStyle"))
                    {
                        int curStyle = isNpr ? 1 : 0;
                        int nextStyle = MeadowEditorUI.SegmentedField("光照模式", curStyle, new[] { "PBR 物理", "NPR 手绘" });
                        if (nextStyle != curStyle)
                        {
                            Undo.RecordObject(data.material, "切换草地光照");
                            data.material.SetFloat("_LightingStyle", nextStyle);
                            MaterialChanged();
                            isNpr = nextStyle == 1;
                        }
                    }

                    MatSlider("_Translucency", "背光透亮", 0f, 2f);
                    if (!isNpr)
                    {
                        MatSlider("_Roughness", "叶片粗糙度", 0.15f, 1f);
                        if (data.material.HasProperty("_RoughnessGradient"))
                            MatSlider("_RoughnessGradient", "根尖光泽渐变", 0f, 1f, "草根偏哑光，草尖偏亮。");
                        if (data.material.HasProperty("_WindSheen"))
                            MatSlider("_WindSheen", "风浪扫光", 0f, 1.5f, "受风倒伏区域增加柔和反光。");
                        if (data.material.HasProperty("_LeafVeinStrength"))
                            MatSlider("_LeafVeinStrength", "叶脉微细节", 0f, 1f, "程序化纵向叶脉细节，远处自动淡出。");
                        if (data.material.HasProperty("_BladeSilkSheen"))
                        {
                            MatSlider("_BladeSilkSheen", "叶面掠射高光", 0f, 2f, "增强弯曲叶面的掠射反光。");
                            if (data.material.GetFloat("_BladeSilkSheen") > 0.001f)
                            {
                                EditorGUI.indentLevel++;
                                MatColor("_BladeSilkColor", "掠射高光色");
                                EditorGUI.indentLevel--;
                            }
                        }
                        if (data.material.HasProperty("_ShadowTintStrength"))
                        {
                            MatSlider("_ShadowTintStrength", "暗部冷色", 0f, 1f, "给草根与背光面压一点冷色暗部。");
                            if (data.material.GetFloat("_ShadowTintStrength") > 0.001f)
                            {
                                EditorGUI.indentLevel++;
                                MatColor("_ShadowTintColor", "暗部色调");
                                EditorGUI.indentLevel--;
                            }
                        }
                        MatSlider("_ReflectionStrength", "反射探针强度", 0f, 2f);
                    }
                    else
                    {
                        MatSlider("_Specular", "叶片高光", 0f, 1f);
                        if (data.material.HasProperty("_NPRBands"))
                        {
                            MatColor("_NPRShadowColor", "暗部染色");
                            MatSlider("_NPRBands", "明暗层数", 2f, 5f);
                            MatSlider("_NPRSoftness", "边缘柔度", 0.01f, 1f);
                            MatSlider("_NPRThreshold", "亮面阈值", 0f, 1f);
                            MatSlider("_StylizedRimStrength", "风格化边缘光", 0f, 2f);
                            if (data.material.HasProperty("_StylizedRimStrength") && data.material.GetFloat("_StylizedRimStrength") > 0.001f)
                            {
                                EditorGUI.indentLevel++;
                                MatSlider("_StylizedRimPower", "边缘光锐度", 0.5f, 8f);
                                MatColor("_StylizedRimColor", "边缘光颜色");
                                EditorGUI.indentLevel--;
                            }
                        }
                    }

                    if (data.material.HasProperty("_StylizedWindHighlight"))
                    {
                        MatSlider("_StylizedWindHighlight", "风浪高光带", 0f, 2f);
                        if (data.material.GetFloat("_StylizedWindHighlight") > 0.001f)
                        {
                            EditorGUI.indentLevel++;
                            MatColor("_StylizedWindHighlightColor", "高光带颜色");
                            EditorGUI.indentLevel--;
                        }
                    }
                    if (data.material.HasProperty("_NormalWaveStrength"))
                    {
                        MatSlider("_NormalWaveStrength", "草尖法线麦浪", 0f, 1.5f, "随风微偏草尖法线，表现翻滚草浪；草根保持稳定。");
                        MatSlider("_WindSparkle", "每簇亮度起伏", 0f, 1f, "按簇加轻微亮度差，避免风浪高光过平。");
                    }

                    if (data.material.HasProperty("_CloudShadowStrength"))
                    {
                        MeadowEditorUI.SubSection("飘动云影");
                        MatSlider("_CloudShadowStrength", "云影强度", 0f, 1f, "大范围缓慢移动的云影遮挡，0 为关闭。");
                        if (data.material.GetFloat("_CloudShadowStrength") > 0.001f)
                        {
                            EditorGUI.indentLevel++;
                            MatSlider("_CloudShadowScale", "云影尺度 / 米", 15f, 240f);
                            MatSlider("_CloudShadowSpeed", "漂移速度", 0f, 2f);
                            EditorGUI.indentLevel--;
                        }
                    }

                    if (data.material.HasProperty("_ThinLeafTransmission"))
                    {
                        MeadowEditorUI.SubSection("薄叶透光与远景抗闪");
                        MatSlider("_ThinLeafTransmission", "薄叶透光", 0f, 1f);
                        MatSlider("_LeafThickness", "光学厚度", 0f, 2f, "越薄透光越多，不改变几何厚度。");
                        MatColor("_TransmissionTint", "透射颜色");
                        MatSlider("_TransmissionDistortion", "透光展开", 0f, 0.95f);
                        MatSlider("_TransmissionShadow", "透光阴影权重", 0f, 1f, "1 完整接收方向光阴影，点光与聚光保留距离衰减。");
                        MatSlider("_DistanceRoughness", "远处最低粗糙度", 0f, 1f);
                        MatSlider("_DistanceSpecularFade", "远处高光减弱", 0f, 1f);
                        MatSlider("_SpecularAntialiasing", "细碎高光过滤", 0f, 1f);
                        MatSlider("_LightingDistanceStart", "高光过渡起点 / 米", 0f, 300f);
                        MatSlider("_LightingDistanceEnd", "高光过渡终点 / 米", 1f, 600f);
                    }
                }
            }

            if (MeadowEditorUI.DrawSectionHeader(ref distantOpen, "远景补色与 VRChat 镜面"))
            {
                using (new MeadowEditorUI.SectionBodyScope())
                {
                    if (data.material.HasProperty("_GroundCover"))
                    {
                        EditorGUI.BeginChangeCheck();
                        bool cover = EditorGUILayout.Toggle("启用远景地表补色", data.material.GetFloat("_GroundCover") > 0.5f);
                        if (EditorGUI.EndChangeCheck())
                        {
                            Undo.RecordObject(data.material, "远景地表补色");
                            data.material.SetFloat("_GroundCover", cover ? 1f : 0f);
                            MaterialChanged();
                        }
                        if (cover)
                        {
                            EditorGUI.indentLevel++;
                            MatSlider("_CoverStart", "开始距离 / 米", 0f, 300f);
                            MatSlider("_CoverEnd", "完整距离 / 米", 1f, 600f);
                            MatSlider("_CoverStrength", "补色强度", 0f, 1f);
                            EditorGUI.indentLevel--;
                            if (data.material.HasProperty("_CoverStart") && data.material.GetFloat("_CoverStart") < 10f)
                            {
                                EditorGUILayout.HelpBox("地表补色起点过近会在近景叠加一层半透明网格，建议设为 25～35 米。", MessageType.Warning);
                                if (GUILayout.Button("设为 30 米", GUILayout.Height(22f)))
                                {
                                    Undo.RecordObject(data.material, "优化地表补色起点");
                                    data.material.SetFloat("_CoverStart", 30f);
                                    if (data.material.HasProperty("_CoverEnd"))
                                        data.material.SetFloat("_CoverEnd", Mathf.Max(90f, data.material.GetFloat("_CoverEnd")));
                                    MaterialChanged();
                                }
                            }
                        }
                    }

                    if (data.material.HasProperty("_CullInMirror"))
                    {
                        EditorGUI.BeginChangeCheck();
                        bool mirrorCull = EditorGUILayout.Toggle(
                            new GUIContent("镜中隐藏几何草", "镜中隐藏草叶几何，仅保留地表补色以降低开销。"),
                            data.material.GetFloat("_CullInMirror") > 0.5f);
                        if (EditorGUI.EndChangeCheck())
                        {
                            Undo.RecordObject(data.material, "VRChat 镜面优化");
                            data.material.SetFloat("_CullInMirror", mirrorCull ? 1f : 0f);
                            MaterialChanged();
                        }
                    }

                    GUILayout.Space(4f);
                    if (GUILayout.Button("在 Inspector 中选中材质", GUILayout.Height(23f)))
                        Selection.activeObject = data.material;
                }
            }
        }

        private void ShowQuickPresetMenu()
        {
            if (data == null || data.material == null) return;
            var menu = new GenericMenu();
            menu.AddItem(new GUIContent("光照基准/写实物理 (PBR)"), false, () =>
            {
                Undo.RecordObject(data.material, "应用写实物理预设");
                MeadowStylePresets.ApplyRealistic(data.material, data);
                activeBiomePreset = -1;
                MaterialChanged();
            });
            menu.AddItem(new GUIContent("光照基准/手绘风格 (NPR)"), false, () =>
            {
                Undo.RecordObject(data.material, "应用风格化光照预设");
                MeadowStylePresets.ApplyStylized(data.material, data);
                activeBiomePreset = -1;
                MaterialChanged();
            });
            if (data.material.HasProperty("_ThinLeafTransmission"))
            {
                menu.AddItem(new GUIContent("光照基准/仅应用薄叶透光与抗闪"), false, () =>
                {
                    Undo.RecordObject(data.material, "应用叶片透光与抗闪参数");
                    MeadowShapePresets.ApplyReferenceLighting(data.material);
                    MaterialChanged();
                });
            }

            string[] shapes = { "细叶", "长草", "宽叶", "芒穗" };
            for (int i = 0; i < shapes.Length; i++)
            {
                int idx = i;
                menu.AddItem(new GUIContent("基础草形/" + shapes[idx]), false, () =>
                {
                    EndStroke();
                    Undo.RecordObjects(new UnityEngine.Object[] { data, data.material }, "应用草形");
                    MeadowShapePresets.Apply(data, idx);
                    activeBiomePreset = -1;
                    MaterialChanged();
                    RebuildAll();
                });
            }
            menu.AddItem(new GUIContent("基础草形/银白芒草"), false, () =>
            {
                EndStroke();
                Undo.RecordObjects(new UnityEngine.Object[] { data, data.material }, "应用银白芒草外观");
                MeadowShapePresets.ApplySilverMeadow(data);
                activeBiomePreset = -1;
                MaterialChanged();
                RebuildAll();
            });

            string[] palettes = { "初夏", "秋草", "庭院" };
            for (int i = 0; i < palettes.Length; i++)
            {
                int idx = i;
                menu.AddItem(new GUIContent("快捷配色/" + palettes[idx]), false, () =>
                {
                    Undo.RecordObject(data.material, "切换基础配色");
                    MeadowGrassShaderGUI.ApplyColors(data.material, idx);
                    MaterialChanged();
                });
            }
            menu.ShowAsContext();
        }

        private void DrawBiomeButtonRow(string labelA, MeadowBiomePreset biomeA, string tipA,
            string labelB, MeadowBiomePreset biomeB, string tipB)
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                if (MeadowEditorUI.PresetButton(labelA, activeBiomePreset == (int)biomeA, tipA))
                    ApplyBiomePreset(labelA, biomeA);
                if (MeadowEditorUI.PresetButton(labelB, activeBiomePreset == (int)biomeB, tipB))
                    ApplyBiomePreset(labelB, biomeB);
            }
        }

        private void ApplyBiomePreset(string label, MeadowBiomePreset biome)
        {
            EndStroke();
            Undo.RecordObjects(new UnityEngine.Object[] { data, data.material }, "应用生态预设：" + label);
            MeadowStylePresets.ApplyBiome(data, biome);
            activeBiomePreset = (int)biome;
            MaterialChanged();
            RebuildAll();
        }

        private void MatSlider(string property, string label, float min, float max, string tooltip = null)
        {
            if (data == null || data.material == null || !data.material.HasProperty(property)) return;
            EditorGUI.BeginChangeCheck();
            float value = EditorGUILayout.Slider(new GUIContent(label, tooltip), data.material.GetFloat(property), min, max);
            if (EditorGUI.EndChangeCheck())
            {
                Undo.RecordObject(data.material, label);
                data.material.SetFloat(property, value);
                MaterialChanged();
                if (property == "_PlumeDensity" && data.settings.compactPlumes) settingsChanged = true;
            }
        }

        private void MatColor(string property, string label)
        {
            if (data == null || data.material == null || !data.material.HasProperty(property)) return;
            EditorGUI.BeginChangeCheck();
            Color value = EditorGUILayout.ColorField(label, data.material.GetColor(property));
            if (EditorGUI.EndChangeCheck())
            {
                Undo.RecordObject(data.material, label);
                data.material.SetColor(property, value);
                MaterialChanged();
            }
        }

        private void MaterialChanged()
        {
            if (data == null || data.material == null) return;
            MeadowGrassShaderGUI.ValidateMaterialSettings(data.material);
            EditorUtility.SetDirty(data.material);
            SceneView.RepaintAll();
            EditorApplication.QueuePlayerLoopUpdate();
        }

        private void DrawAdvancedPage()
        {
            var cfg = data.settings;

            if (MeadowEditorUI.DrawSectionHeader(ref qualityOpen, "草簇与质量"))
            {
                using (new MeadowEditorUI.SectionBodyScope())
                {
                    if (MeadowEditorUI.SegmentedActionField("质量档位", new[] { "性能", "均衡", "高质量" }, out int qIdx))
                    {
                        EndStroke();
                        Undo.RecordObject(data, "草地质量预设");
                        MeadowPaintBuilder.ApplyProfile(data, qIdx);
                        settingsChanged = true;
                        EditorUtility.SetDirty(data);
                    }
                    EditorGUI.BeginChangeCheck();
                    int nextBlades = EditorGUILayout.IntField("每簇叶数", cfg.bladesPerTuft);
                    Vector2 nextWidth = MeadowEditorUI.InlineVector2("草宽范围 / 米", cfg.width, "最小", "最大");
                    float nextRadius = EditorGUILayout.FloatField("草簇半径 / 米", cfg.tuftRadius);
                    float nextAlign = EditorGUILayout.Slider("跟随坡面", cfg.alignment, 0f, 1f);
                    float nextClump = EditorGUILayout.FloatField("成片尺度 / 米", cfg.clumpSize);
                    if (EditorGUI.EndChangeCheck())
                    {
                        bool changed = nextBlades != cfg.bladesPerTuft || nextWidth != cfg.width
                            || !Mathf.Approximately(nextRadius, cfg.tuftRadius)
                            || !Mathf.Approximately(nextAlign, cfg.alignment)
                            || !Mathf.Approximately(nextClump, cfg.clumpSize);
                        if (changed)
                        {
                            RecordDataEdit("调整草簇质量");
                            cfg.bladesPerTuft = nextBlades;
                            cfg.width = nextWidth;
                            cfg.tuftRadius = nextRadius;
                            cfg.alignment = nextAlign;
                            cfg.clumpSize = nextClump;
                            settingsChanged = true;
                        }
                    }
                }
            }

            if (MeadowEditorUI.DrawSectionHeader(ref lodOpen, "分块、LOD 与投影"))
            {
                using (new MeadowEditorUI.SectionBodyScope())
                {
                    EditorGUI.BeginChangeCheck();
                    float nextChunk = EditorGUILayout.FloatField("区块边长 / 米", cfg.chunkSize);
                    int nextSegs = EditorGUILayout.IntSlider("近景分段", cfg.segments, 2, 6);
                    float nextMidDen = EditorGUILayout.Slider("中景保留比例", cfg.middleDensity, 0.01f, 1f);
                    float nextFarDen = EditorGUILayout.Slider("远景保留比例", cfg.farDensity, 0.01f, nextMidDen);
                    float nextComp = EditorGUILayout.Slider("宽度补偿", cfg.coverageCompensation, 0f, 1f);
                    float nextNearTh = EditorGUILayout.Slider("近景屏幕占比", cfg.nearThreshold, 0.02f, 0.9f);
                    float nextMidTh = EditorGUILayout.Slider("中景屏幕占比", cfg.middleThreshold, 0.009f, Mathf.Max(0.01f, nextNearTh - 0.001f));
                    float nextCullTh = EditorGUILayout.Slider(
                        new GUIContent("剔除屏幕占比", "区块占屏幕高度低于此比例时停止提交绘制。"),
                        cfg.cullThreshold, 0.001f, Mathf.Max(0.002f, nextMidTh - 0.001f));
                    bool nextShadows = EditorGUILayout.Toggle("草地投影", cfg.nearShadows);
                    int nextMaxTufts = EditorGUILayout.IntField("数量上限 / 0 不限", cfg.maximumTufts);

                    bool nextReduce = cfg.reduceDistantBlades;
                    bool nextCompact = cfg.compactPlumes;
                    bool nextSimp = cfg.simplifyShadowGeometry;
                    int nextShadowSegs = cfg.shadowSegments;
                    if (MeadowProceduralBuilder.IsProcedural(data))
                    {
                        nextReduce = EditorGUILayout.Toggle(
                            new GUIContent("中远景嵌套减叶", "在中远景真实减少提交的草叶顶点数量，平滑无跳变。"), cfg.reduceDistantBlades);
                        nextCompact = EditorGUILayout.Toggle(
                            new GUIContent("压缩花穗几何", "仅提交带穗候选，修改比例后需应用更新。"), cfg.compactPlumes);
                        nextSimp = EditorGUILayout.Toggle(
                            new GUIContent("简化投影几何", "使用独立低分段投影网格，草叶画面保持原细节。"), cfg.simplifyShadowGeometry);
                        if (nextSimp)
                        {
                            EditorGUI.indentLevel++;
                            nextShadowSegs = EditorGUILayout.IntSlider("投影分段", cfg.shadowSegments, 1, 2);
                            EditorGUI.indentLevel--;
                        }
                    }

                    if (EditorGUI.EndChangeCheck())
                    {
                        bool changed = !Mathf.Approximately(nextChunk, cfg.chunkSize)
                            || nextSegs != cfg.segments
                            || !Mathf.Approximately(nextMidDen, cfg.middleDensity)
                            || !Mathf.Approximately(nextFarDen, cfg.farDensity)
                            || !Mathf.Approximately(nextComp, cfg.coverageCompensation)
                            || !Mathf.Approximately(nextNearTh, cfg.nearThreshold)
                            || !Mathf.Approximately(nextMidTh, cfg.middleThreshold)
                            || !Mathf.Approximately(nextCullTh, cfg.cullThreshold)
                            || nextShadows != cfg.nearShadows
                            || nextMaxTufts != cfg.maximumTufts
                            || nextReduce != cfg.reduceDistantBlades
                            || nextCompact != cfg.compactPlumes
                            || nextSimp != cfg.simplifyShadowGeometry
                            || nextShadowSegs != cfg.shadowSegments;
                        if (changed)
                        {
                            RecordDataEdit("调整分块与 LOD 设置");
                            cfg.chunkSize = nextChunk;
                            cfg.segments = nextSegs;
                            cfg.middleDensity = nextMidDen;
                            cfg.farDensity = nextFarDen;
                            cfg.coverageCompensation = nextComp;
                            cfg.nearThreshold = nextNearTh;
                            cfg.middleThreshold = nextMidTh;
                            cfg.cullThreshold = nextCullTh;
                            cfg.nearShadows = nextShadows;
                            cfg.maximumTufts = nextMaxTufts;
                            cfg.reduceDistantBlades = nextReduce;
                            cfg.compactPlumes = nextCompact;
                            cfg.simplifyShadowGeometry = nextSimp;
                            cfg.shadowSegments = nextShadowSegs;
                            settingsChanged = true;
                        }
                    }

                    if (data.material != null)
                    {
                        MeadowEditorUI.SubSection("距离淡出");
                        MatSlider("_DensityStart", "密度简化起点 / 米", 0f, 300f);
                        MatSlider("_DensityEnd", "密度简化终点 / 米", 1f, 600f);
                        MatSlider("_FadeStart", "淡出起点 / 米", 0f, 500f);
                        MatSlider("_FadeEnd", "淡出终点 / 米", 1f, 1000f);
                    }
                }
            }

            if (MeadowEditorUI.DrawSectionHeader(ref statsOpen, "资产统计与维护", stats != null ? $"{stats.uniqueMeshes:N0} 模板" : null))
            {
                using (new MeadowEditorUI.SectionBodyScope())
                {
                    EditorGUI.BeginChangeCheck();
                    var nextMat = (Material)EditorGUILayout.ObjectField("草地材质", data.material, typeof(Material), false);
                    if (EditorGUI.EndChangeCheck() && nextMat != data.material)
                    {
                        Undo.RecordObject(data, "切换草地材质");
                        data.material = nextMat;
                        settingsChanged = true;
                        EditorUtility.SetDirty(data);
                    }

                    if (stats != null)
                    {
                        GUILayout.Space(4f);
                        EditorGUILayout.LabelField("共享模板 / 缓存", $"{stats.uniqueMeshes:N0} 模板 · {(stats.meshBytes + stats.textureBytes) / 1048576d:N1} MiB");
                        EditorGUILayout.LabelField("三角形 (近/中/远)", $"{stats.nearTriangles:N0} / {stats.middleTriangles:N0} / {stats.farTriangles:N0}");
                        if (cfg.simplifyShadowGeometry)
                            EditorGUILayout.LabelField("投影代理", $"{stats.shadowTriangles:N0} 三角形");
                    }
                    GUILayout.Space(6f);
                    using (new EditorGUI.DisabledScope(data.tufts.Count == 0))
                    {
                        if (GUILayout.Button(new GUIContent("清空这份草地", "仅清空当前种植数据，可按 Ctrl+Z 撤销"), GUILayout.Height(23f)))
                        {
                            if (Application.isBatchMode || EditorUtility.DisplayDialog("清空草地数据",
                                "确定要清空当前草地中的全部种植数据吗？\n（清空后仍可按 Ctrl+Z 撤销恢复。）", "确认清空", "取消"))
                                ClearCurrent();
                        }
                    }
                }
            }
        }

        private void ClearCurrent()
        {
            EndStroke(); painting = false;
            Undo.RegisterCompleteObjectUndo(data, "清空草地");
            data.tufts.Clear(); EditorUtility.SetDirty(data); RebuildAll(); feedback = "草地已清空。";
        }

        private void DrawFooter()
        {
            if (MeadowProceduralBuilder.IsProcedural(data) && data.settings.plumes && data.settings.compactPlumes
                && data.material != null && data.material.HasProperty("_PlumeDensity"))
            {
                var cache = GetCachedProceduralCache();
                if (cache != null && cache.bakedPlumeDensity != data.material.GetFloat("_PlumeDensity")) settingsChanged = true;
            }
            var activeScene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            bool sceneUnsaved = activeScene.IsValid() && activeScene.isDirty;

            if (Event.current.type == EventType.Repaint)
                EditorGUI.DrawRect(new Rect(0f, 0f, position.width, 1f), MeadowEditorUI.SplitterColor);

            using (new EditorGUILayout.HorizontalScope(EditorStyles.toolbar, GUILayout.Height(FooterHeight)))
            {
                GUILayout.Space(4f);
                GUILayout.Label($"{data.tufts.Count:N0} 簇", EditorStyles.miniLabel);
                if (settingsChanged)
                    GUILayout.Label(" · 待更新", MeadowEditorUI.ToolbarWarnStyle);
                else if (sceneUnsaved)
                    GUILayout.Label(" · 场景未保存", MeadowEditorUI.ToolbarWarnStyle);

                GUILayout.FlexibleSpace();

                using (new EditorGUI.DisabledScope(EditorApplication.isPlaying))
                {
                    Color prevBg = GUI.backgroundColor;
                    if (settingsChanged) GUI.backgroundColor = MeadowEditorUI.ActiveButtonTint;
                    if (GUILayout.Button(new GUIContent(settingsChanged ? "应用更新" : "刷新", "重建网格并刷新缓存"), EditorStyles.toolbarButton))
                    {
                        EndStroke();
                        RebuildAll();
                    }
                    GUI.backgroundColor = prevBg;

                    if (!settingsChanged && sceneUnsaved) GUI.backgroundColor = MeadowEditorUI.ActiveButtonTint;
                    if (GUILayout.Button(new GUIContent("保存", "同时保存草地资源与当前 .unity 场景"), EditorStyles.toolbarButton))
                        SaveAssetsAndScene();
                    GUI.backgroundColor = prevBg;
                }
            }
        }

        private void SaveAssetsAndScene()
        {
            EndStroke();
            if (settingsChanged) RebuildAll();
            if (string.IsNullOrEmpty(error))
            {
                AssetDatabase.SaveAssets();
                EditorSceneManager.SaveScene(UnityEngine.SceneManagement.SceneManager.GetActiveScene());
                feedback = "草地资源与当前场景已保存。";
            }
        }

        private void CreateQuickData()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            EndStroke(); painting = false;
            MeadowGrassBuilder.EnsureFolder("Assets/MeadowGrass/Meadows");
            string folder = AssetDatabase.GenerateUniqueAssetPath("Assets/MeadowGrass/Meadows/Meadow");
            MeadowGrassBuilder.EnsureFolder(folder);
            var created = CreateInstance<MeadowPaintData>();
            created.rootName = "Meadow " + Guid.NewGuid().ToString("N").Substring(0, 8);
            created.outputFolder = folder + "/Generated";
            created.settings.chunkSize = 8; created.settings.segments = 4;
            created.settings.height = new Vector2(0.6f, 1.05f);
            created.settings.reduceDistantBlades = true;
            created.settings.simplifyShadowGeometry = true;
            created.settings.shadowSegments = 1;
            created.material = new Material(Shader.Find(MeadowProceduralBuilder.ShaderName)) { enableInstancing = true };
            MeadowShapePresets.Apply(created, 0);
            if (created.material.HasProperty("_MeadowPlumesActive"))
                created.material.SetFloat("_MeadowPlumesActive", created.settings.plumes ? 1f : 0f);
            if (created.material.HasProperty("_NestedLodThinning"))
                created.material.SetFloat("_NestedLodThinning", created.settings.reduceDistantBlades ? 1f : 0f);
            MeadowGrassShaderGUI.ValidateMaterialSettings(created.material);
            AssetDatabase.CreateAsset(created.material, folder + "/Grass.mat");
            AssetDatabase.CreateAsset(created, folder + "/Paint.asset");
            SelectData(created);
            Collider target = Selection.activeGameObject == null ? null : Selection.activeGameObject.GetComponent<Collider>();
            if (target == null && Terrain.activeTerrain != null) target = Terrain.activeTerrain.GetComponent<Collider>();
            BindSurface(target); AssetDatabase.SaveAssets(); page = 0;
        }

        private void DrawScatterBounds()
        {
            if (page != 1 || !scatterPreview || data == null || surface == null || data.scatter == null) return;
            if (Event.current != null && Event.current.type != EventType.Repaint) return;
            Rect region = data.scatter.Region;
            if (region.width <= 0f || region.height <= 0f) return;

            Matrix4x4 surfMatrix = surface.transform.localToWorldMatrix;
            if (!scatterBoundValid || scatterBoundSurface != surface
                || scatterBoundCenter != data.scatter.center
                || scatterBoundSize != data.scatter.size
                || scatterBoundMatrix != surfMatrix)
            {
                Vector2 c0 = region.min;
                Vector2 c1 = new Vector2(region.xMax, region.yMin);
                Vector2 c2 = region.max;
                Vector2 c3 = new Vector2(region.xMin, region.yMax);
                float maxY = surface.bounds.max.y + 10f;
                float rayLen = surface.bounds.size.y + 30f;
                float fallbackY = surface.bounds.center.y;
                for (int i = 0; i <= 64; i++)
                {
                    Vector2 p;
                    if (i == 64) p = c0;
                    else
                    {
                        int seg = i >> 4;
                        float t = (i & 15) / 16f;
                        p = seg == 0 ? Vector2.Lerp(c0, c1, t)
                          : seg == 1 ? Vector2.Lerp(c1, c2, t)
                          : seg == 2 ? Vector2.Lerp(c2, c3, t)
                          : Vector2.Lerp(c3, c0, t);
                    }
                    var ray = new Ray(new Vector3(p.x, maxY, p.y), Vector3.down);
                    scatterBoundPoints[i] = surface.Raycast(ray, out var hit, rayLen)
                        ? hit.point + Vector3.up * 0.1f
                        : new Vector3(p.x, fallbackY, p.y);
                }
                scatterBoundSurface = surface;
                scatterBoundMatrix = surfMatrix;
                scatterBoundCenter = data.scatter.center;
                scatterBoundSize = data.scatter.size;
                scatterBoundValid = true;
            }

            Color old = Handles.color;
            Handles.color = MeadowEditorUI.SceneAccent;
            Handles.DrawAAPolyLine(2.5f, scatterBoundPoints);
            Handles.color = old;
        }
    }
}
