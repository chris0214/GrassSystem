using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace MeadowGrass.Editor
{
    public sealed partial class MeadowPainterWindow : EditorWindow
    {
        [SerializeField] private MeadowPaintData data;
        [SerializeField] private Collider surface;
        [SerializeField] private bool painting;
        [SerializeField] private int mode;
        [SerializeField] private float radius = 3;
        [SerializeField] private float strength = 1f;
        [SerializeField] private float hardness = 0.8f;
        [SerializeField] private float targetHeight = 1;
        [SerializeField] private bool uniformBrush = true;
        private bool stroke, settingsChanged;
        private Vector2 scroll, lastMousePosition;
        private Vector3 lastStamp;
        private int undoGroup;
        private double lastRebuild;
        private readonly HashSet<Vector2Int> dirty = new HashSet<Vector2Int>();
        private readonly HashSet<Vector2Int> strokeDirty = new HashSet<Vector2Int>();
        private MeadowOccupancyGrid occupancy;
        private readonly HashSet<Vector2Int> occupiedCells = new HashSet<Vector2Int>();
        private float spacing;
        private System.Random random;
        private MeadowPaintBuilder.Statistics stats;
        private string error;
        private string feedback, rangeWarning;
        private int planted, rejectedSlope, rejectedOccupied, rejectedSurface, changedTufts;
        private int strokeControl;
        [SerializeField] private bool fullPreview;
        private Vector3 livePoint, liveNormal;
        private int liveMode;
        private bool liveHit, strokeDiscontinuity;
        private float lastHitDistance;
        private double lastLiveStamp;
        private BrushStrokeContext? activeStrokeContext;
        private readonly Stack<float> previewStack = new Stack<float>();
        private readonly Vector3[] outerCursorRing = new Vector3[37];
        private readonly Vector3[] innerCursorRing = new Vector3[37];

        private readonly struct BrushStrokeContext
        {
            public readonly float radius, strength, hardness, targetHeight, density, maximumSlope;
            public readonly int maximumTufts;
            public readonly bool uniformDensity;

            public BrushStrokeContext(float radius, float strength, float hardness, float targetHeight,
                float density, float maximumSlope, int maximumTufts, bool uniformDensity)
            {
                this.radius = radius; this.strength = strength; this.hardness = hardness;
                this.targetHeight = targetHeight; this.density = density;
                this.maximumSlope = maximumSlope; this.maximumTufts = maximumTufts;
                this.uniformDensity = uniformDensity;
            }

            public static BrushStrokeContext FromStroke(MeadowBrushDraft.Stroke s) =>
                new BrushStrokeContext(s.radius, s.strength, s.hardness, s.targetHeight,
                    s.density, s.maximumSlope, s.maximumTufts, s.uniformDensity);
        }

        private BrushStrokeContext CurrentStrokeContext => activeStrokeContext ?? new BrushStrokeContext(
            radius, strength, hardness, targetHeight,
            data != null && data.settings != null ? data.settings.tuftsPerSquareMeter : 24f,
            data != null && data.settings != null ? data.settings.maximumSlope : 48f,
            data != null && data.settings != null ? data.settings.maximumTufts : 0,
            uniformBrush);

        [MenuItem("Tools/GrassTool/打开 GrassTool", false, 0)]
        public static void Open()
        {
            var window = GetWindow<MeadowPainterWindow>("GrassTool");
            if (window.data == null)
            {
                var selected = Selection.activeObject as MeadowPaintData;
                if (selected == null)
                {
                    var found = AssetDatabase.FindAssets("t:MeadowPaintData", new[] { "Assets/MeadowGrass" });
                    if (found.Length == 1) selected = AssetDatabase.LoadAssetAtPath<MeadowPaintData>(AssetDatabase.GUIDToAssetPath(found[0]));
                }
                window.SelectData(selected);
            }
            window.Show();
        }

        public static void OpenWith(MeadowPaintData source)
        {
            var window = GetWindow<MeadowPainterWindow>("GrassTool");
            window.EndStroke();
            window.SelectData(source);
            window.painting = false;
            window.Show();
            if (source != null) EditorApplication.delayCall += window.UpgradeOpenData;
            SceneView.RepaintAll();
        }

        private void OnEnable()
        {
            SceneView.duringSceneGui += OnScene;
            EditorApplication.update += UpdateLivePreview;
            EditorApplication.playModeStateChanged += ClearPreviewOnPlayChange;
            Camera.onPreCull += BeforeCamera;
            Camera.onPostRender += AfterCamera;
            EditorApplication.delayCall += UpgradeOpenData;
            Undo.undoRedoEvent += OnUndoRedoEvent;
            InvalidatePanelCaches();
            if (data != null)
            {
                surface = data.ResolveSurface();
                stats = MeadowPaintBuilder.GetStatistics(data);
                MarkRendererUpdate();
            }
            LoadDraft();
        }

        private void OnDisable()
        {
            ClearInteractionPreview();
            EndStroke();
            SceneView.duringSceneGui -= OnScene;
            EditorApplication.update -= UpdateLivePreview;
            EditorApplication.playModeStateChanged -= ClearPreviewOnPlayChange;
            Camera.onPreCull -= BeforeCamera;
            Camera.onPostRender -= AfterCamera;
            Shader.SetGlobalFloat("_MeadowPaintPreview", 0);
            previewStack.Clear();
            draftPreview?.Dispose();
            draftPreview = null;
            Undo.undoRedoEvent -= OnUndoRedoEvent;
        }

        private void MarkRendererUpdate()
        {
            if (!MeadowProceduralBuilder.IsProcedural(data)) return;
            var cache = MeadowProceduralBuilder.Cache(data);
            if (cache != null && cache.rendererVersion != MeadowProceduralBuilder.RendererVersion)
            {
                settingsChanged = true;
                feedback = "新版草形与远景衔接已就绪，点击底部更新按钮应用。种植位置会保留。";
            }
        }


        private static void Field(SerializedProperty settings, string name, string label)
        {
            EditorGUILayout.PropertyField(settings.FindPropertyRelative(name), new GUIContent(label));
        }

        private void CopyProcedural()
        {
            EndStroke();
            string path = EditorUtility.SaveFilePanelInProject("复制为程序化草地", data.name + " Procedural", "asset", "保存独立的程序化种植数据");
            if (string.IsNullOrEmpty(path)) return;
            var copy = Instantiate(data);
            copy.name = System.IO.Path.GetFileNameWithoutExtension(path);
            copy.rootName = "Procedural Meadow " + Guid.NewGuid().ToString("N").Substring(0, 10);
            copy.outputFolder = System.IO.Path.ChangeExtension(path, null) + " Procedural";
            copy.formatVersion = MeadowPaintData.CurrentFormat;
            copy.settings.continuousDensity = true;
            MeadowGrassBuilder.EnsureFolder(copy.outputFolder);
            var material = new Material(Shader.Find(MeadowProceduralBuilder.ShaderName));
            material.CopyPropertiesFromMaterial(data.material);
            material.SetFloat("_WindMapSize", 128);
            material.enableInstancing = true;
            MeadowGrassShaderGUI.ValidateMaterialSettings(material);
            copy.material = material;
            AssetDatabase.CreateAsset(material, copy.outputFolder + "/Grass.mat");
            AssetDatabase.CreateAsset(copy, path);
            data = copy;
            RebuildAll();
            feedback = "已生成独立副本。原草地与副本会同时显示，可在 Hierarchy 中切换各自根物体。";
        }

        private void UpgradeOpenData()
        {
            if (this == null || data == null || EditorApplication.isPlaying) return;
            if (data.formatVersion >= MeadowPaintData.CurrentFormat && string.IsNullOrEmpty(error)) return;
            if (data.formatVersion < MeadowPaintData.CurrentFormat)
            {
                if (!MeadowPaintUpgrade.UpgradeData(data))
                {
                    error = "旧版草地升级未完成，请查看 Console 中的具体原因。";
                    Repaint();
                    return;
                }
                error = null;
                settingsChanged = false;
                stats = MeadowPaintBuilder.GetStatistics(data);
                feedback = "原有种植数据已备份，连续密度网格已更新并保存。";
                Repaint();
                return;
            }
            EndStroke();
            RebuildAll();
            feedback = "连续密度网格已更新，原有种植数据已保留。";
            if (!string.IsNullOrEmpty(error))
            {
                feedback = "升级生成失败，请检查下方错误后重新生成。";
            }
            Repaint();
        }

        private void DensifyExisting()
        {
            EndStroke();
            try
            {
                if (settingsChanged || data.formatVersion < MeadowPaintData.CurrentFormat) RebuildAll();
                if (!string.IsNullOrEmpty(error)) return;
                Undo.RegisterCompleteObjectUndo(data, "补密已有草地");
                var result = MeadowAreaFill.Densify(data, surface, data.settings.tuftsPerSquareMeter,
                    progress => EditorUtility.DisplayCancelableProgressBar("补密已有草地", "补充原有草丛附近的空隙", progress));
                feedback = result.cancelled ? "补密已取消，原有草簇已保留。" : $"补密新增 {result.added:N0} 簇";
                if (!result.cancelled && result.added > 0)
                {
                    dirty.UnionWith(result.dirty);
                    Flush();
                    EditorUtility.SetDirty(data);
                }
            }
            catch (Exception e) { error = e.Message; Debug.LogException(e); }
            finally { EditorUtility.ClearProgressBar(); Repaint(); }
        }

        private void OnScene(SceneView view)
        {
            DrawScatterBounds();
            DrawEnvironmentHandles();
            DrawDraft();
            Event e = Event.current;
            if (e == null) return;
            // Only end an active stroke on an actual left-button release, loss of hotControl to another control,
            // or MouseLeaveWindow when our brush no longer holds hotControl. Never kill an active drag on
            // EventType.Ignore (SceneView overlays/gizmos routinely convert drag events to Ignore mid-stroke).
            if (ShouldEndStroke(e, stroke, strokeControl, GUIUtility.hotControl))
            {
                EndStroke();
                if (e.rawType == EventType.MouseUp && e.type != EventType.Ignore) e.Use();
                return;
            }
            if (!painting || page != 0 || data == null || surface == null || !surface.enabled
                || !surface.gameObject.activeInHierarchy || EditorApplication.isPlaying)
            {
                liveHit = false;
                return;
            }
            int control = GUIUtility.GetControlID("MeadowBrush".GetHashCode(), FocusType.Passive);
            if (e.type == EventType.Layout) HandleUtility.AddDefaultControl(control);
            if (e.alt || e.button == 1 || e.button == 2)
            {
                if (stroke) EndStroke();
                liveHit = false;
                return;
            }
            Ray ray = HandleUtility.GUIPointToWorldRay(e.mousePosition);
            bool hasHit = surface.Raycast(ray, out RaycastHit hit, 10000);
            bool occluded = false;
            Vector3 occludedPoint = Vector3.zero, occludedNormal = Vector3.up;
            float occlusionClearance = hasHit ? Mathf.Max(0.15f, hit.distance * 0.002f) : 0.15f;
            if (hasHit && Physics.Raycast(ray, out RaycastHit firstHit, Mathf.Max(0.01f, hit.distance - occlusionClearance), ~0, QueryTriggerInteraction.Ignore))
            {
                if (firstHit.collider != null && firstHit.collider != surface
                    && !firstHit.collider.transform.IsChildOf(surface.transform))
                {
                    occluded = true;
                    occludedPoint = firstHit.point;
                    occludedNormal = firstHit.normal;
                    hasHit = false;
                }
            }
            bool grazing = false;
            Vector3 grazingPoint = Vector3.zero, grazingNormal = Vector3.up;
            if (hasHit)
            {
                float viewIncidence = Vector3.Dot(-ray.direction.normalized, hit.normal.normalized);
                // Only reject extreme far-horizon grazing (< ~3.1 deg beyond 45m), never normal rolling hills.
                if (hit.distance > 45f && viewIncidence < 0.055f)
                {
                    grazing = true;
                    grazingPoint = hit.point;
                    grazingNormal = hit.normal;
                    hasHit = false;
                }
            }
            if (occluded || grazing)
            {
                liveHit = false;
                if (stroke) strokeDiscontinuity = true;
                Color oldColor = Handles.color;
                Handles.color = new Color(1f, 0.42f, 0.32f, 0.85f);
                Vector3 warnPt = occluded ? occludedPoint : grazingPoint;
                Vector3 warnN = occluded ? occludedNormal : grazingNormal;
                Handles.DrawWireDisc(warnPt + warnN * 0.04f, warnN, occluded ? 0.35f : Mathf.Min(radius, 2f));
                Handles.color = oldColor;
                string warn = grazing ? "视角过斜（掠射角），易把笔刷拉成长条；请抬高或拉近视角再刷。" : rangeWarning;
                if (grazing && rangeWarning != warn) { rangeWarning = warn; Repaint(); }
            }
            else if (hasHit)
            {
                liveHit = true;
                livePoint = hit.point;
                liveNormal = hit.normal;
                liveMode = e.shift ? 1 : mode;
                string previousWarning = rangeWarning;
                rangeWarning = null;
                if (!fullPreview && data.material != null && view != null && view.camera != null
                    && data.material.HasProperty("_DistanceFade") && data.material.HasProperty("_FadeEnd")
                    && data.material.GetFloat("_DistanceFade") > 0.5f)
                {
                    float distance = Vector3.Distance(view.camera.transform.position, hit.point);
                    float fadeEnd = data.material.GetFloat("_FadeEnd");
                    if (distance > fadeEnd)
                        rangeWarning = $"落点距镜头 {distance:N0} 米，超过材质淡出终点 {fadeEnd:N0} 米；草会写入数据，靠近后才显示。";
                }
                if (rangeWarning != previousWarning) Repaint();
                DrawBrushCursor(hit.point, hit.normal, radius, uniformBrush && mode != 2 ? 1f : hardness, mode == 1 || e.shift, mode == 2);
                if (e.type == EventType.MouseDown && e.button == 0)
                {
                    if (settingsChanged && !lightweightPreview)
                    {
                        RebuildAll();
                        if (!string.IsNullOrEmpty(error)) return;
                    }
                    try { MeadowPaintBuilder.Validate(data); error = null; }
                    catch (Exception exception) { error = exception.Message; Repaint(); return; }
                    if (lightweightPreview)
                    {
                        try { BeginDraftStroke(hit.point, hit.normal, e.shift ? 1 : mode); }
                        catch (Exception exception) { error = exception.Message; Repaint(); return; }
                    }
                    else
                    {
                        Undo.IncrementCurrentGroup();
                        undoGroup = Undo.GetCurrentGroup();
                        Undo.SetCurrentGroupName("绘制草地");
                        Undo.RegisterCompleteObjectUndo(data, "绘制草地");
                        strokeDirty.Clear();
                    }
                    stroke = true;
                    strokeDiscontinuity = false;
                    lastHitDistance = hit.distance;
                    lastMousePosition = e.mousePosition;
                    strokeControl = control;
                    GUIUtility.hotControl = control;
                    planted = rejectedSlope = rejectedOccupied = rejectedSurface = changedTufts = 0;
                    lastLiveStamp = EditorApplication.timeSinceStartup;
                    lastStamp = hit.point;
                    if (!drawingDraft)
                    {
                        Physics.SyncTransforms();
                        random = new System.Random(data.settings.seed ^ data.tufts.Count ^ undoGroup);
                        BuildOccupancy();
                        Stamp(hit.point, e.shift ? 1 : mode);
                    }
                    e.Use();
                }
                else if (stroke && e.button == 0
                    && (e.type == EventType.MouseDrag
                        || (e.type == EventType.Ignore && e.rawType == EventType.MouseDrag && GUIUtility.hotControl == strokeControl)))
                {
                    float mousePixels = Vector2.Distance(e.mousePosition, lastMousePosition);
                    float worldDelta = Vector3.Distance(hit.point, lastStamp);
                    float expectedWorldMove = EstimateWorldDragSpan(view, mousePixels, Mathf.Min(hit.distance, lastHitDistance));
                    float viewIncidence = Vector3.Dot(-ray.direction.normalized, hit.normal.normalized);
                    // Only reject true ridge/horizon depth teleports, never normal elevated-camera or fast swipes;
                    // and mark discontinuity instead of freezing lastStamp forever.
                    bool farHorizonSlip = (hit.distance > lastHitDistance * 2.4f && hit.distance - lastHitDistance > 25f)
                        || (viewIncidence < 0.14f && worldDelta > Mathf.Max(expectedWorldMove * 8f, radius * 6f, 28f));
                    if (farHorizonSlip)
                    {
                        strokeDiscontinuity = true;
                        lastMousePosition = e.mousePosition;
                        if (e.type != EventType.Ignore) e.Use();
                        return;
                    }
                    bool jumped = strokeDiscontinuity
                        || Mathf.Abs(hit.distance - lastHitDistance) > Mathf.Max(expectedWorldMove * 6f, radius * 5f, 24f);
                    int brushMode = e.shift ? 1 : mode;
                    if (drawingDraft)
                    {
                        if (jumped)
                        {
                            SplitDraftStroke(hit.point, hit.normal, brushMode);
                        }
                        else
                        {
                            // Sub-step fast continuous drags along screen rays so fast swipes over rolling hills never leave gaps.
                            float draftStep = Mathf.Max(0.4f, radius * 0.45f);
                            int subSteps = worldDelta > draftStep
                                ? Mathf.Clamp(Mathf.CeilToInt(worldDelta / draftStep), 1, 24)
                                : 1;
                            if (subSteps > 1 && mousePixels > 1f)
                            {
                                for (int i = 1; i < subSteps; i++)
                                {
                                    float t = i / (float)subSteps;
                                    Ray subRay = HandleUtility.GUIPointToWorldRay(Vector2.Lerp(lastMousePosition, e.mousePosition, t));
                                    if (surface.Raycast(subRay, out RaycastHit subHit, 10000))
                                        AppendDraftPoint(subHit.point, subHit.normal, brushMode);
                                }
                            }
                            AppendDraftPoint(hit.point, hit.normal, brushMode);
                        }
                        lastStamp = hit.point;
                        lastHitDistance = hit.distance;
                        lastMousePosition = e.mousePosition;
                        strokeDiscontinuity = false;
                        if (e.type != EventType.Ignore) e.Use();
                        return;
                    }
                    double flushInterval = data.tufts.Count > 200000 ? 0.28 : 0.16;
                    if (jumped)
                    {
                        Stamp(hit.point, brushMode);
                        lastStamp = hit.point;
                        lastHitDistance = hit.distance;
                        lastMousePosition = e.mousePosition;
                        strokeDiscontinuity = false;
                        if (EditorApplication.timeSinceStartup - lastRebuild > flushInterval) Flush(false);
                    }
                    else
                    {
                        float step = Mathf.Max(0.18f, radius * (uniformBrush ? 0.35f : 0.22f));
                        if (worldDelta >= step)
                        {
                            int count = Mathf.Clamp(Mathf.CeilToInt(worldDelta / step), 1, 24);
                            Vector3 start = lastStamp;
                            for (int i = 1; i <= count; i++)
                            {
                                float t = i / (float)count;
                                Vector3 samplePoint = Vector3.Lerp(start, hit.point, t);
                                if (i < count && mousePixels > 1f)
                                {
                                    Ray subRay = HandleUtility.GUIPointToWorldRay(Vector2.Lerp(lastMousePosition, e.mousePosition, t));
                                    if (surface.Raycast(subRay, out RaycastHit subHit, 10000)
                                        && Mathf.Abs(subHit.distance - Mathf.Lerp(lastHitDistance, hit.distance, t)) <= Mathf.Max(radius * 4f, 16f))
                                        samplePoint = subHit.point;
                                }
                                Stamp(samplePoint, brushMode);
                            }
                            lastStamp = hit.point;
                            lastHitDistance = hit.distance;
                            lastMousePosition = e.mousePosition;
                            if (EditorApplication.timeSinceStartup - lastRebuild > flushInterval) Flush(false);
                        }
                    }
                    if (e.type != EventType.Ignore) e.Use();
                }
            }
            else
            {
                liveHit = false;
                if (stroke) strokeDiscontinuity = true;
            }
            if (e.type == EventType.MouseMove && view != null) view.Repaint();
        }

        private static bool ShouldEndStroke(Event e, bool activeStroke, int activeStrokeControl, int currentHotControl)
        {
            if (!activeStroke || e == null) return false;
            if (e.rawType == EventType.MouseUp && e.button == 0) return true;
            if (currentHotControl != 0 && currentHotControl != activeStrokeControl) return true;
            if (e.type == EventType.MouseLeaveWindow && currentHotControl != activeStrokeControl) return true;
            return false;
        }

        private static float EstimateWorldDragSpan(SceneView view, float guiPointDelta, float referenceDistance)
        {
            float dist = Mathf.Max(1f, referenceDistance);
            float metersPerPixel = 0.05f;
            if (view != null && view.camera != null && view.camera.pixelHeight > 0)
            {
                metersPerPixel = view.camera.orthographic
                    ? (view.camera.orthographicSize * 2f) / view.camera.pixelHeight
                    : (2f * dist * Mathf.Tan(view.camera.fieldOfView * 0.5f * Mathf.Deg2Rad)) / view.camera.pixelHeight;
            }
            return Mathf.Max(1f, guiPointDelta * EditorGUIUtility.pixelsPerPoint) * metersPerPixel;
        }

        private void DrawBrushCursor(Vector3 center, Vector3 normal, float brushRadius, float brushHardness, bool erase, bool heightMode)
        {
            Color baseColor = erase ? new Color(1f, 0.36f, 0.28f, 0.95f)
                : heightMode ? new Color(0.95f, 0.74f, 0.22f, 0.95f) : new Color(0.32f, 0.92f, 0.62f, 0.95f);
            SampleTerrainRing(center, normal, brushRadius, outerCursorRing);
            SampleTerrainRing(center, normal, brushRadius * Mathf.Clamp01(brushHardness), innerCursorRing);
            Color oldColor = Handles.color;
            CompareFunction oldZTest = Handles.zTest;
            Handles.zTest = CompareFunction.Greater;
            Handles.color = new Color(baseColor.r, baseColor.g, baseColor.b, 0.24f);
            Handles.DrawAAPolyLine(2f, outerCursorRing);
            Handles.zTest = CompareFunction.LessEqual;
            Handles.color = baseColor;
            Handles.DrawAAPolyLine(3f, outerCursorRing);
            if (brushHardness > 0.02f && brushHardness < 0.99f)
            {
                Handles.color = new Color(baseColor.r, baseColor.g, baseColor.b, 0.55f);
                Handles.DrawAAPolyLine(2f, innerCursorRing);
            }
            Handles.zTest = oldZTest;
            Handles.color = oldColor;
        }

        private void SampleTerrainRing(Vector3 center, Vector3 normal, float ringRadius, Vector3[] buffer)
        {
            normal = normal.sqrMagnitude > 0.01f ? normal.normalized : Vector3.up;
            Vector3 right = Vector3.Cross(normal, Mathf.Abs(normal.y) < 0.95f ? Vector3.up : Vector3.forward).normalized;
            Vector3 forward = Vector3.Cross(normal, right);
            int segments = buffer.Length - 1;
            float rayTop = Mathf.Min(surface.bounds.max.y + 10f, center.y + Mathf.Max(ringRadius * 1.5f, 3f));
            float rayLength = Mathf.Max(ringRadius * 3f, 8f);
            float maxDeltaY = Mathf.Max(ringRadius * 1.6f, 3f);
            for (int i = 0; i < segments; i++)
            {
                float angle = i * Mathf.PI * 2f / segments;
                Vector3 sample = center + (right * Mathf.Cos(angle) + forward * Mathf.Sin(angle)) * ringRadius;
                Vector3 p = sample + normal * 0.05f;
                var ray = new Ray(new Vector3(sample.x, rayTop, sample.z), Vector3.down);
                if (surface.Raycast(ray, out RaycastHit ringHit, rayLength) && Mathf.Abs(ringHit.point.y - center.y) <= maxDeltaY)
                    p = ringHit.point + ringHit.normal * 0.05f;
                buffer[i] = p;
            }
            buffer[segments] = buffer[0];
        }

        private void BuildOccupancy()
        {
            var ctx = CurrentStrokeContext;
            float effectiveDensity = ctx.uniformDensity ? ctx.density : ctx.density * Mathf.Clamp(ctx.strength, 0.08f, 1f);
            spacing = 0.65f / Mathf.Sqrt(Mathf.Max(0.05f, effectiveDensity));
            occupancy = new MeadowOccupancyGrid(spacing);
            occupiedCells.Clear();
        }

        private static uint GridHash(int gx, int gz, int seed)
        {
            unchecked
            {
                uint h = (uint)(gx * 73856093) ^ (uint)(gz * 19349663) ^ (uint)(seed * 83492791);
                h ^= h >> 16; h *= 0x7feb352du; h ^= h >> 15; h *= 0x846ca68bu; h ^= h >> 16;
                return h;
            }
        }

        private static float Hash01(uint value) => (value & 0x00ffffffu) / 16777216f;

        private void Occupy(Vector3 position) => occupancy.Add(position);

        private bool Crowded(Vector3 position) => occupancy.IsCrowded(position);

        private float Falloff(float distance)
        {
            var ctx = CurrentStrokeContext;
            if (ctx.uniformDensity) return distance <= ctx.radius ? 1f : 0f;
            return 1 - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(Mathf.Min(ctx.hardness, 0.999f), 1, distance / ctx.radius));
        }

        private void Stamp(Vector3 center, int brushMode)
        {
            var ctx = CurrentStrokeContext;
            if (brushMode == 0)
            {
                var index = MeadowPlantIndex.Get(data);
                float extent = ctx.radius + spacing * 2;
                Vector2Int first = MeadowPaintBuilder.Cell(center - new Vector3(extent, 0, extent), data.settings.chunkSize);
                Vector2Int last = MeadowPaintBuilder.Cell(center + new Vector3(extent, 0, extent), data.settings.chunkSize);
                for (int z = first.y; z <= last.y; z++) for (int x = first.x; x <= last.x; x++)
                {
                    var cell = new Vector2Int(x, z);
                    if (!occupiedCells.Add(cell)) continue;
                    foreach (var t in index.ReadCell(cell)) Occupy(t.position);
                }
                float rayTop = Mathf.Min(surface.bounds.max.y + 10f, center.y + Mathf.Max(ctx.radius * 2.5f, 6f));
                float maxRayDistance = Mathf.Max(ctx.radius * 5f, 12f);
                float maxDeltaY = Mathf.Max(ctx.radius * 1.8f, 4f);
                if (ctx.uniformDensity)
                {
                    // World-anchored deterministic jittered grid: 0 where unpainted, exact target density (1) where painted, even across overlapping passes.
                    float cellStep = 1f / Mathf.Sqrt(Mathf.Max(0.05f, ctx.density));
                    int gx0 = Mathf.FloorToInt((center.x - ctx.radius) / cellStep);
                    int gx1 = Mathf.FloorToInt((center.x + ctx.radius) / cellStep);
                    int gz0 = Mathf.FloorToInt((center.z - ctx.radius) / cellStep);
                    int gz1 = Mathf.FloorToInt((center.z + ctx.radius) / cellStep);
                    float radiusSqr = ctx.radius * ctx.radius;
                    int worldSeed = data.settings.seed;
                    int evaluated = 0;
                    for (int gz = gz0; gz <= gz1 && evaluated < 100000 && (ctx.maximumTufts == 0 || data.tufts.Count < ctx.maximumTufts); gz++)
                    for (int gx = gx0; gx <= gx1 && evaluated < 100000 && (ctx.maximumTufts == 0 || data.tufts.Count < ctx.maximumTufts); gx++)
                    {
                        evaluated++;
                        uint h = GridHash(gx, gz, worldSeed);
                        float px = (gx + 0.12f + Hash01(h) * 0.76f) * cellStep;
                        float pz = (gz + 0.12f + Hash01(h ^ 0x9e3779b9u) * 0.76f) * cellStep;
                        float dx = px - center.x, dz = pz - center.z;
                        if (dx * dx + dz * dz > radiusSqr) continue;
                        var ray = new Ray(new Vector3(px, rayTop, pz), Vector3.down);
                        if (!surface.Raycast(ray, out RaycastHit hit, maxRayDistance)
                            || Mathf.Abs(hit.point.y - center.y) > maxDeltaY) { rejectedSurface++; continue; }
                        if (Vector3.Angle(hit.normal, Vector3.up) > ctx.maximumSlope) { rejectedSlope++; continue; }
                        if (Crowded(hit.point)) { rejectedOccupied++; continue; }
                        int tuftSeed = (int)(GridHash(gx, gz, worldSeed ^ 0x517cc1b7) & 0x7fffffff);
                        float yaw = Hash01(h ^ 0x7f4a7c15u) * 360f;
                        float scale = Mathf.Lerp(0.8f, 1.15f, Hash01(h ^ 0x6c62272eu));
                        index.Add(new MeadowTuft
                        {
                            position = hit.point, normal = hit.normal, seed = tuftSeed,
                            yaw = yaw, scale = scale
                        });
                        Occupy(hit.point);
                        dirty.Add(MeadowPaintBuilder.Cell(hit.point, data.settings.chunkSize));
                        planted++;
                    }
                }
                else
                {
                    int attempts = Mathf.Min(100000, Mathf.CeilToInt(Mathf.PI * ctx.radius * ctx.radius * ctx.density * ctx.strength));
                    for (int i = 0; i < attempts && (ctx.maximumTufts == 0 || data.tufts.Count < ctx.maximumTufts); i++)
                    {
                        float angle = (float)random.NextDouble() * Mathf.PI * 2;
                        float distance = Mathf.Sqrt((float)random.NextDouble()) * ctx.radius;
                        if (random.NextDouble() > Falloff(distance)) continue;
                        Vector3 candidate = center + new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle)) * distance;
                        var ray = new Ray(new Vector3(candidate.x, rayTop, candidate.z), Vector3.down);
                        if (!surface.Raycast(ray, out RaycastHit hit, maxRayDistance)
                            || Mathf.Abs(hit.point.y - center.y) > maxDeltaY) { rejectedSurface++; continue; }
                        if (Vector3.Angle(hit.normal, Vector3.up) > ctx.maximumSlope) { rejectedSlope++; continue; }
                        if (Crowded(hit.point)) { rejectedOccupied++; continue; }
                        index.Add(new MeadowTuft
                        {
                            position = hit.point, normal = hit.normal, seed = random.Next(),
                            yaw = (float)random.NextDouble() * 360, scale = Mathf.Lerp(0.8f, 1.15f, (float)random.NextDouble())
                        });
                        Occupy(hit.point);
                        dirty.Add(MeadowPaintBuilder.Cell(hit.point, data.settings.chunkSize));
                        planted++;
                    }
                }
                feedback = $"本笔新增 {planted:N0} 簇 · 坡度过滤 {rejectedSlope:N0} · 已有草地 {rejectedOccupied:N0} · 无地面 {rejectedSurface:N0}";
            }
            else
            {
                float effStrength = brushMode == 1 && ctx.uniformDensity ? 1f : ctx.strength;
                float effHardness = brushMode == 1 && ctx.uniformDensity ? 1f : ctx.hardness;
                var changed = EditTufts(data, center, ctx.radius, effStrength, effHardness, ctx.targetHeight, brushMode, random);
                dirty.UnionWith(changed);
                changedTufts += changed.Count;
                feedback = $"累计区块改动 {changedTufts:N0} 次";
                if (brushMode == 1) BuildOccupancy();
            }
            EditorUtility.SetDirty(data);
            Repaint();
        }

        private void UpdateLivePreview()
        {
            UpdateInteractionPreview();
            if (data == null || EditorApplication.isPlayingOrWillChangePlaymode) return;
            double now = EditorApplication.timeSinceStartup;
            double flushInterval = data.tufts.Count > 200000 ? 0.25 : 0.12;
            if (!drawingDraft && dirty.Count > 0 && now - lastRebuild >= flushInterval) Flush(!stroke);
            if (painting && page == 0 && stroke && liveHit && (drawingDraft || occupancy != null) && surface != null && surface.enabled
                && surface.gameObject.activeInHierarchy && now - lastLiveStamp >= 0.15)
            {
                if (drawingDraft)
                {
                    bool duplicate = draftStroke != null && draftStroke.points.Count > 0
                        && draftStroke.points[draftStroke.points.Count - 1].mode == liveMode
                        && (draftStroke.points[draftStroke.points.Count - 1].position - livePoint).sqrMagnitude < 0.01f;
                    if (!duplicate) AppendDraftPoint(livePoint, liveNormal, liveMode, true);
                }
                else if (!uniformBrush || liveMode == 2)
                {
                    Stamp(livePoint, liveMode);
                }
                lastLiveStamp = now;
                SceneView.RepaintAll();
                EditorApplication.QueuePlayerLoopUpdate();
            }
        }

        private void BeforeCamera(Camera camera)
        {
            previewStack.Push(Shader.GetGlobalFloat("_MeadowPaintPreview"));
            Shader.SetGlobalFloat("_MeadowPaintPreview", painting && page == 0 && !lightweightPreview && fullPreview && data != null
                && !EditorApplication.isPlaying && camera != null && camera.cameraType == CameraType.SceneView ? 1 : 0);
        }

        private void AfterCamera(Camera camera)
        {
            Shader.SetGlobalFloat("_MeadowPaintPreview", previewStack.Count > 0 ? previewStack.Pop() : 0);
        }

        public static HashSet<Vector2Int> EditTufts(MeadowPaintData source, Vector3 center, float brushRadius,
            float brushStrength, float brushHardness, float height, int brushMode, System.Random random)
        {
            var changed = new HashSet<Vector2Int>();
            if (source == null || source.tufts == null || source.settings == null || brushRadius <= 0f) return changed;
            if (random == null) random = new System.Random(0);
            var index = MeadowPlantIndex.Get(source);
            var candidates = index.Query(new Rect(center.x - brushRadius, center.z - brushRadius, brushRadius * 2, brushRadius * 2));
            candidates.Sort((a, b) => b.CompareTo(a));
            foreach (int i in candidates)
            {
                MeadowTuft t = source.tufts[i];
                float distance = Vector2.Distance(new Vector2(t.position.x, t.position.z), new Vector2(center.x, center.z));
                if (distance > brushRadius) continue;
                float weight = 1 - Mathf.SmoothStep(0, 1,
                    Mathf.InverseLerp(Mathf.Min(brushHardness, 0.999f), 1, distance / brushRadius));
                if (brushMode == 1)
                {
                    if (random.NextDouble() > weight * brushStrength) continue;
                    index.RemoveAt(i, changed);
                }
                else
                {
                    t.scale = Mathf.Lerp(t.scale, height, weight * brushStrength);
                    index.Set(i, t);
                }
                changed.Add(MeadowPaintBuilder.Cell(t.position, source.settings.chunkSize));
            }
            return changed;
        }

        private void Flush(bool updateGroundCover = true)
        {
            if (data == null) return;
            if (dirty.Count == 0 && (!updateGroundCover || strokeDirty.Count == 0)) return;
            try
            {
                if (updateGroundCover && strokeDirty.Count > 0)
                {
                    dirty.UnionWith(strokeDirty);
                    strokeDirty.Clear();
                }
                else if (!updateGroundCover)
                {
                    strokeDirty.UnionWith(dirty);
                }
                stats = MeadowPaintBuilder.Rebuild(data, dirty, true, updateGroundCover);
                error = null;
                dirty.Clear();
            }
            catch (Exception exception) { error = exception.Message; Debug.LogException(exception); }
            lastRebuild = EditorApplication.timeSinceStartup;
            Repaint();
            SceneView.RepaintAll();
        }

        private void EndStroke()
        {
            if (!stroke) return;
            stroke = false;
            liveHit = false;
            if (GUIUtility.hotControl == strokeControl) GUIUtility.hotControl = 0;
            if (drawingDraft) { FinishDraftStroke(); return; }
            Flush(true);
            Undo.CollapseUndoOperations(undoGroup);
            EditorUtility.SetDirty(data);
            occupancy = null;
        }

        private void OnUndoRedo()
        {
            MeadowPlantIndex.Invalidate(data);
            stroke = false;
            drawingDraft = false;
            draftStroke = null;
            liveHit = false;
            occupancy = null;
            if (GUIUtility.hotControl == strokeControl) GUIUtility.hotControl = 0;
            dirty.Clear();
            if (data != null)
            {
                if (data.material != null) MeadowGrassShaderGUI.ValidateMaterialSettings(data.material);
                RebuildAll();
            }
        }

        private void RebuildAll()
        {
            if (data == null) return;
            try
            {
                stats = MeadowPaintBuilder.Rebuild(data);
                InvalidatePanelCaches();
                settingsChanged = false;
                error = null;
                AssetDatabase.SaveAssets();
                SceneView.RepaintAll();
            }
            catch (Exception exception) { error = exception.Message; Debug.LogException(exception); }
            Repaint();
        }
    }

    [CustomEditor(typeof(MeadowPaintData))]
    public sealed class MeadowPaintDataInspector : UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            var source = target as MeadowPaintData;
            if (source == null) return;
            EditorGUILayout.LabelField("种植数量", $"{(source.tufts != null ? source.tufts.Count : 0):N0} 簇");
            EditorGUILayout.LabelField("渲染模式", MeadowProceduralBuilder.IsProcedural(source) ? "Procedural GPU Grass" : "Legacy Baked Mesh");
            using (new EditorGUI.DisabledScope(true))
                EditorGUILayout.ObjectField("草地材质", source.material, typeof(Material), false);
            EditorGUILayout.Space(6f);
            if (MeadowEditorUI.TintedButton("在 GrassTool 中打开", true, null, 26f))
                MeadowPainterWindow.OpenWith(source);
        }
    }
}
