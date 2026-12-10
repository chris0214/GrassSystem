using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace MeadowGrass.Editor
{
    [InitializeOnLoad]
    internal static class MeadowPainterBootstrap
    {
        static MeadowPainterBootstrap()
        {
            MeadowPainterWindow.InitializeHooks();
        }
    }

    public sealed partial class MeadowPainterWindow
    {
        private const string DraftUndoName = "绘制草地笔迹";
        private const string GenerationUndoName = "生成草地笔迹";
        private static readonly Dictionary<MeadowBrushDraft, int> draftHistory = new Dictionary<MeadowBrushDraft, int>();
        private static readonly HashSet<MeadowPaintData> restoredDraftOwners = new HashSet<MeadowPaintData>();
        private static string historyError;
        private static bool hooksInitialized;
        [SerializeField] private bool lightweightPreview = true;
        [SerializeField] private MeadowBrushDraft brushDraft;
        private MeadowBrushDraft.Stroke draftStroke, applyingStroke;
        private MeadowDraftPreview draftPreview;
        private bool drawingDraft, revertingDraft;
        private int observedDraftRevision, observedGeneration, observedDataDirty, observedTufts;
        private float BrushDensity => applyingStroke == null ? data.settings.tuftsPerSquareMeter : applyingStroke.density;
        private float BrushSlope => applyingStroke == null ? data.settings.maximumSlope : applyingStroke.maximumSlope;
        private int BrushLimit => applyingStroke == null ? data.settings.maximumTufts : applyingStroke.maximumTufts;
        private bool HasDraft => brushDraft != null && brushDraft.owner == data && brushDraft.strokes.Count > 0;

        private static bool startupWindowOpened;

        internal static void InitializeHooks()
        {
            if (hooksInitialized) return;
            hooksInitialized = true;
            Undo.undoRedoEvent += RestoreDraftHistory;
            EditorSceneManager.sceneOpened += (_, __) => RestoreDraftHistory(default);
            EditorApplication.delayCall += () =>
            {
                foreach (var draft in Resources.FindObjectsOfTypeAll<MeadowBrushDraft>()) TrackDraft(draft);
                if (!Application.isBatchMode && Array.IndexOf(Environment.GetCommandLineArgs(), "-openMeadowStudio") >= 0)
                    OpenOnStartup();
            };
        }

        private static void OpenOnStartup()
        {
            if (startupWindowOpened) return;
            if (EditorApplication.isCompiling || EditorApplication.isUpdating)
            {
                EditorApplication.delayCall += OpenOnStartup;
                return;
            }
            startupWindowOpened = true;
            Open();
        }

        private static void TrackDraft(MeadowBrushDraft draft)
        {
            if (draft != null && !draftHistory.ContainsKey(draft)) draftHistory.Add(draft, draft.generation);
        }

        private static void RestoreDraftHistory(in UndoRedoInfo info)
        {
            restoredDraftOwners.Clear(); historyError = null;
            foreach (var pair in new List<KeyValuePair<MeadowBrushDraft, int>>(draftHistory))
            {
                var draft = pair.Key;
                if (draft == null) { draftHistory.Remove(pair.Key); continue; }
                if (draft.generation == pair.Value || draft.owner == null) continue;
                var owner = draft.owner;
                var target = owner.ResolveSurface();
                if (target == null || !target.gameObject.scene.isLoaded) continue;
                Scene previous = SceneManager.GetActiveScene();
                try
                {
                    SceneManager.SetActiveScene(target.gameObject.scene);
                    MeadowPlantIndex.Invalidate(owner);
                    if (owner.material != null) MeadowGrassShaderGUI.ValidateMaterialSettings(owner.material);
                    MeadowPaintBuilder.Rebuild(owner, null, false);
                    SaveDraftResult(owner); draft.Save();
                    draftHistory[draft] = draft.generation;
                    restoredDraftOwners.Add(owner);
                }
                catch (Exception exception) { historyError = exception.Message; Debug.LogException(exception); }
                finally { if (previous.IsValid() && previous.isLoaded) SceneManager.SetActiveScene(previous); }
            }
            if (restoredDraftOwners.Count > 0) SceneView.RepaintAll();
        }

        private static void SaveDraftResult(MeadowPaintData owner)
        {
            // Persist this data set's generated assets without saving unrelated open work.
            if (AssetDatabase.IsValidFolder(owner.outputFolder))
                foreach (string guid in AssetDatabase.FindAssets("", new[] { owner.outputFolder }))
                {
                    var asset = AssetDatabase.LoadMainAssetAtPath(AssetDatabase.GUIDToAssetPath(guid));
                    if (asset != null) AssetDatabase.SaveAssetIfDirty(asset);
                }
            if (owner.material != null) AssetDatabase.SaveAssetIfDirty(owner.material);
            AssetDatabase.SaveAssetIfDirty(owner);
        }

        private void LoadDraft()
        {
            brushDraft = MeadowBrushDraft.Load(data, false);
            TrackDraft(brushDraft);
            draftPreview?.Invalidate();
            ObserveDraft();
        }

        private void ObserveDraft()
        {
            observedDraftRevision = brushDraft == null ? 0 : brushDraft.revision;
            observedGeneration = brushDraft == null ? 0 : brushDraft.generation;
            observedDataDirty = data == null ? 0 : EditorUtility.GetDirtyCount(data);
            observedTufts = data == null ? 0 : data.tufts.Count;
        }

        private void BeginDraftStroke(Vector3 point, Vector3 normal, int brushMode)
        {
            brushDraft = MeadowBrushDraft.Load(data, true);
            if (brushDraft == null) throw new InvalidOperationException("请先保存草地数据。");
            TrackDraft(brushDraft);
            if (HasDraft && brushDraft.surfaceId != data.surfaceId)
                throw new InvalidOperationException("待生成笔迹属于其他地面，请先恢复原地面或清除笔迹。");
            Undo.IncrementCurrentGroup();
            undoGroup = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName(DraftUndoName);
            Undo.RegisterCompleteObjectUndo(brushDraft, DraftUndoName);
            brushDraft.surfaceId = data.surfaceId;
            draftStroke = new MeadowBrushDraft.Stroke
            {
                radius = radius, strength = strength, hardness = hardness, targetHeight = targetHeight,
                density = data.settings.tuftsPerSquareMeter, maximumSlope = data.settings.maximumSlope,
                maximumTufts = data.settings.maximumTufts, uniformDensity = uniformBrush,
                seed = data.settings.seed ^ data.tufts.Count ^ brushDraft.revision
            };
            brushDraft.strokes.Add(draftStroke);
            drawingDraft = stroke = true;
            AppendDraftPoint(point, normal, brushMode, true);
            ObserveDraft();
        }

        private void SplitDraftStroke(Vector3 point, Vector3 normal, int brushMode)
        {
            if (brushDraft == null) return;
            draftStroke = new MeadowBrushDraft.Stroke
            {
                radius = radius, strength = strength, hardness = hardness, targetHeight = targetHeight,
                density = data.settings.tuftsPerSquareMeter, maximumSlope = data.settings.maximumSlope,
                maximumTufts = data.settings.maximumTufts, uniformDensity = uniformBrush,
                seed = data.settings.seed ^ data.tufts.Count ^ brushDraft.revision
            };
            brushDraft.strokes.Add(draftStroke);
            AppendDraftPoint(point, normal, brushMode, true);
        }

        private void AppendDraftPoint(Vector3 point, Vector3 normal, int brushMode, bool stationary = false)
        {
            if (!drawingDraft || draftStroke == null) return;
            var points = draftStroke.points;
            if (!stationary && points.Count > 0 && points[points.Count - 1].mode == brushMode
                && Vector3.Distance(points[points.Count - 1].position, point) < Mathf.Max(0.05f, draftStroke.radius * 0.05f)) return;
            points.Add(new MeadowBrushDraft.Point { position = point, normal = normal, mode = brushMode });
            brushDraft.revision++;
            EditorUtility.SetDirty(brushDraft);
            feedback = $"待生成 {brushDraft.strokes.Count:N0} 笔";
            ObserveDraft();
            Repaint();
            SceneView.RepaintAll();
        }

        private void FinishDraftStroke()
        {
            drawingDraft = false;
            draftStroke = null;
            Undo.CollapseUndoOperations(undoGroup);
            if (brushDraft != null) brushDraft.Save();
            ObserveDraft();
            Repaint();
        }

        private void DrawDraft()
        {
            if (!HasDraft || EditorApplication.isPlayingOrWillChangePlaymode
                || surface == null || brushDraft.surfaceId != data.surfaceId) return;
            if (draftPreview == null) draftPreview = new MeadowDraftPreview();
            draftPreview.Draw(brushDraft, surface);
        }

        private void ClearDraft()
        {
            EndStroke();
            if (!HasDraft) return;
            Undo.IncrementCurrentGroup();
            Undo.RegisterCompleteObjectUndo(brushDraft, DraftUndoName);
            brushDraft.strokes.Clear();
            brushDraft.revision++;
            brushDraft.Save();
            ObserveDraft();
            feedback = "待生成笔迹已清除。";
            Repaint(); SceneView.RepaintAll();
        }

        private bool ApplyDraft(Func<float, bool> cancelled)
        {
            EndStroke();
            if (!HasDraft) return false;
            if (!SurfaceReady() || brushDraft.surfaceId != data.surfaceId
                || surface != data.ResolveSurface())
            { error = "请打开笔迹对应的场景并绑定原生长地面。"; return false; }
            int group = -1;
            bool rebuilt = false;
            try
            {
                MeadowPaintBuilder.Validate(data);
                Undo.IncrementCurrentGroup(); group = Undo.GetCurrentGroup();
                Undo.SetCurrentGroupName(GenerationUndoName);
                Undo.RegisterCompleteObjectUndo(new UnityEngine.Object[] { data, brushDraft }, GenerationUndoName);
                Physics.SyncTransforms();
                planted = rejectedSlope = rejectedOccupied = rejectedSurface = changedTufts = 0;
                int total = 0, completed = 0;
                foreach (var pending in brushDraft.strokes) total += pending.points.Count;
                foreach (var pending in brushDraft.strokes)
                {
                    if (pending.radius <= 0 || pending.radius > 50 || !Finite(pending.radius)
                        || pending.density <= 0 || !Finite(pending.density) || pending.maximumTufts < 0)
                        throw new InvalidOperationException("笔迹参数无效，未完成生成。");
                    applyingStroke = pending;
                    activeStrokeContext = BrushStrokeContext.FromStroke(pending);
                    random = new System.Random(pending.seed);
                    BuildOccupancy();
                    for (int i = 0; i < pending.points.Count; i++)
                    {
                        var point = pending.points[i];
                        Vector3 start = i == 0 ? point.position : pending.points[i - 1].position;
                        int steps = Mathf.Max(1, Mathf.CeilToInt(Vector3.Distance(start, point.position) / Mathf.Max(0.15f, pending.radius * 0.22f)));
                        for (int step = 1; step <= steps; step++)
                        {
                            if (cancelled != null && cancelled((completed + (step - 1f) / steps) / Mathf.Max(1, total)))
                                throw new OperationCanceledException();
                            Stamp(Vector3.Lerp(start, point.position, step / (float)steps), point.mode);
                        }
                        completed++;
                    }
                }
                rebuilt = true;
                if (settingsChanged)
                { stats = MeadowPaintBuilder.Rebuild(data); dirty.Clear(); settingsChanged = false; }
                else if (dirty.Count > 0)
                { stats = MeadowPaintBuilder.Rebuild(data, dirty); dirty.Clear(); }
                EditorUtility.SetDirty(data);
                SaveDraftResult(data);
                if (EditorUtility.IsDirty(data)) throw new InvalidOperationException("草地数据保存失败，已恢复笔迹。");
                brushDraft.strokes.Clear();
                brushDraft.generation++; brushDraft.revision++;
                brushDraft.Save();
                if (EditorUtility.IsDirty(brushDraft)) throw new InvalidOperationException("笔迹保存失败，已恢复生成前状态。");
                draftHistory[brushDraft] = brushDraft.generation;
                Undo.CollapseUndoOperations(group);
                error = null;
                feedback = $"生成完成 · 新增 {planted:N0} 簇（请按 Ctrl+S 或点底部「保存」保存场景）";
                return true;
            }
            catch (Exception exception)
            {
                string recoveryError = null;
                if (group >= 0)
                {
                    revertingDraft = true;
                    try
                    {
                        Undo.RevertAllDownToGroup(group);
                        MeadowPlantIndex.Invalidate(data);
                        try { AssetDatabase.SaveAssetIfDirty(data); }
                        finally { if (brushDraft != null) brushDraft.Save(); }
                        if (rebuilt)
                        {
                            try { stats = MeadowPaintBuilder.Rebuild(data, null, false); SaveDraftResult(data); }
                            catch (Exception cacheError)
                            { recoveryError = "草地缓存需重新生成：" + cacheError.Message; Debug.LogException(cacheError); }
                        }
                    }
                    catch (Exception restoreError)
                    { recoveryError = "恢复保存未完成：" + restoreError.Message; Debug.LogException(restoreError); }
                    finally { revertingDraft = false; }
                }
                error = recoveryError ?? (exception is OperationCanceledException ? null : exception.Message);
                feedback = exception is OperationCanceledException ? "已取消生成，原有草地与待生成笔迹已恢复。" : "生成未完成，笔迹已保留。";
                if (!(exception is OperationCanceledException)) Debug.LogException(exception);
                return false;
            }
            finally
            {
                activeStrokeContext = null; applyingStroke = null; occupancy = null; dirty.Clear();
                EditorUtility.ClearProgressBar();
                ObserveDraft();
                Repaint(); SceneView.RepaintAll();
            }
        }

        private void GenerateDraft()
        {
            ApplyDraft(progress => EditorUtility.DisplayCancelableProgressBar("生成草地", "计算种植并更新草叶", progress));
        }

        private static bool Finite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);

        private void OnUndoRedoEvent(in UndoRedoInfo info)
        {
            if (revertingDraft) return;
            if (info.undoName == GenerationUndoName || (data != null && restoredDraftOwners.Contains(data)))
            {
                stroke = drawingDraft = liveHit = false; draftStroke = null; occupancy = null; dirty.Clear();
                if (GUIUtility.hotControl == strokeControl) GUIUtility.hotControl = 0;
                if (data != null) stats = MeadowPaintBuilder.GetStatistics(data);
                error = historyError; ObserveDraft(); Repaint(); SceneView.RepaintAll();
                return;
            }
            bool draftOnly = brushDraft != null && info.undoName == DraftUndoName
                && brushDraft.revision != observedDraftRevision && brushDraft.generation == observedGeneration
                && data != null && data.tufts.Count == observedTufts
                && EditorUtility.GetDirtyCount(data) == observedDataDirty;
            if (draftOnly)
            {
                stroke = drawingDraft = liveHit = false; draftStroke = null;
                if (GUIUtility.hotControl == strokeControl) GUIUtility.hotControl = 0;
                brushDraft.Save();
                feedback = $"待生成 {brushDraft.strokes.Count:N0} 笔";
                ObserveDraft(); Repaint(); SceneView.RepaintAll();
                return;
            }
            OnUndoRedo();
            ObserveDraft();
        }
    }
}
