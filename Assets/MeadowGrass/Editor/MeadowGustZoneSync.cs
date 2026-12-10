using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace MeadowGrass.Editor
{
    /// <summary>
    /// Collects unlimited MeadowGustZone scene objects into MeadowEnvironmentController arrays
    /// and drives live Top-8 nearest Edit-mode preview around the active SceneView camera.
    /// Non-ScriptableObject static bootstrap to remain 100% Play-mode domain-reload safe.
    /// </summary>
    [InitializeOnLoad]
    public static class MeadowGustZoneSync
    {
        private const int MaxActiveGusts = 8;
        private static bool ownsEditGlobals;
        private static bool sceneHasGustZones = true;
        private static double lastPreviewTime;
        private static MeadowGustZone[] cachedZones = Array.Empty<MeadowGustZone>();
        private static bool zonesCacheValid;
        private static MeadowEnvironmentController cachedController;
        private static bool controllerCacheValid;
        private static int lastPreviewSignature;
        private static bool hasPreviewSignature;

        static MeadowGustZoneSync()
        {
            EditorApplication.hierarchyChanged += OnHierarchyChanged;
            EditorSceneManager.sceneSaving += OnSceneSaving;
            EditorSceneManager.sceneOpened += OnSceneOpened;
            EditorApplication.playModeStateChanged += OnPlayModeStateChanged;
            SceneView.duringSceneGui += OnSceneGUI;
        }

        public static void InvalidateCache()
        {
            zonesCacheValid = false;
            controllerCacheValid = false;
            hasPreviewSignature = false;
        }

        public static MeadowEnvironmentController GetCachedController()
        {
            if (controllerCacheValid)
            {
                if (cachedController != null) return cachedController;
                return null;
            }
            cachedController = Object.FindObjectOfType<MeadowEnvironmentController>(true);
            controllerCacheValid = true;
            return cachedController;
        }

        private static void OnHierarchyChanged()
        {
            InvalidateCache();
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            SyncSceneControllers(false);
        }

        private static void OnSceneSaving(Scene scene, string path)
        {
            InvalidateCache();
            SyncSceneControllers(false);
        }

        private static void OnSceneOpened(Scene scene, OpenSceneMode mode)
        {
            InvalidateCache();
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            SyncSceneControllers(false);
            UpdateEditModePreview(SceneView.lastActiveSceneView);
        }

        private static void OnPlayModeStateChanged(PlayModeStateChange state)
        {
            InvalidateCache();
            if (state == PlayModeStateChange.ExitingEditMode)
            {
                SyncSceneControllers(false);
                ClearEditGlobals();
            }
            else if (state == PlayModeStateChange.EnteredEditMode)
            {
                EditorApplication.delayCall += () => UpdateEditModePreview(SceneView.lastActiveSceneView);
            }
        }

        private static void OnSceneGUI(SceneView view)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || !sceneHasGustZones) return;
            double now = EditorApplication.timeSinceStartup;
            if (now - lastPreviewTime < 0.08) return;
            lastPreviewTime = now;
            UpdateEditModePreview(view);
        }

        public static MeadowGustZone[] FindSceneZones()
        {
            if (zonesCacheValid)
            {
                bool allValid = true;
                for (int i = 0; i < cachedZones.Length; i++)
                {
                    MeadowGustZone z = cachedZones[i];
                    if (z == null || !z.enabled || !z.gameObject.activeInHierarchy || !z.gameObject.scene.IsValid())
                    {
                        allValid = false;
                        break;
                    }
                }
                if (allValid) return cachedZones;
            }

            var found = Object.FindObjectsOfType<MeadowGustZone>(false);
            if (found == null || found.Length == 0)
            {
                sceneHasGustZones = false;
                cachedZones = Array.Empty<MeadowGustZone>();
                zonesCacheValid = true;
                return cachedZones;
            }
            var list = new List<MeadowGustZone>(found.Length);
            foreach (MeadowGustZone z in found)
            {
                if (z != null && z.enabled && z.gameObject.activeInHierarchy && z.gameObject.scene.IsValid())
                    list.Add(z);
            }
            sceneHasGustZones = list.Count > 0;
            list.Sort((a, b) => string.CompareOrdinal(a.gameObject.name, b.gameObject.name));
            cachedZones = list.ToArray();
            zonesCacheValid = true;
            return cachedZones;
        }

        public static int SyncSceneControllers(bool recordUndo = false)
        {
            MeadowGustZone[] zones = FindSceneZones();
            if (zones.Length == 0) ClearEditGlobals();
            var controllers = Object.FindObjectsOfType<MeadowEnvironmentController>(true);
            if (controllers == null || controllers.Length == 0) return zones.Length;

            int count = zones.Length;
            var transforms = new Transform[count];
            var parameters = new Vector4[count];
            var extras = new Vector4[count];
            for (int i = 0; i < count; i++)
            {
                MeadowGustZone z = zones[i];
                Vector2 dir = z.ResolvedDirectionXZ();
                transforms[i] = z.transform;
                parameters[i] = new Vector4(Mathf.Max(0.5f, z.radius), z.strength, z.swirl, z.pulseSpeed);
                extras[i] = new Vector4(dir.x, dir.y, Mathf.Clamp01(z.pulseAmount), z.useTransformForward ? 1f : 0f);
            }

            foreach (MeadowEnvironmentController ctrl in controllers)
            {
                if (ctrl == null || !ctrl.autoCollectSceneGustZones) continue;
                if (ArraysEqual(ctrl.gustZoneTransforms, transforms)
                    && VectorsEqual(ctrl.gustZoneParams, parameters)
                    && VectorsEqual(ctrl.gustZoneExtra, extras))
                    continue;

                if (recordUndo) Undo.RecordObject(ctrl, "同步场景阵风区域");
                ctrl.gustZoneTransforms = transforms;
                ctrl.gustZoneParams = parameters;
                ctrl.gustZoneExtra = extras;
                EditorUtility.SetDirty(ctrl);
            }
            return count;
        }

        public static void UpdateEditModePreview(SceneView view)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            MeadowGustZone[] zones = FindSceneZones();
            if (zones.Length == 0)
            {
                ClearEditGlobals();
                return;
            }

            Vector3 refPos = view != null && view.camera != null ? view.camera.transform.position : Vector3.zero;
            int sig = 17;
            unchecked
            {
                sig = sig * 31 + Mathf.RoundToInt(refPos.x * 4f);
                sig = sig * 31 + Mathf.RoundToInt(refPos.y * 4f);
                sig = sig * 31 + Mathf.RoundToInt(refPos.z * 4f);
                for (int i = 0; i < zones.Length; i++)
                {
                    MeadowGustZone z = zones[i];
                    Vector3 zp = z.transform.position;
                    Vector2 zd = z.ResolvedDirectionXZ();
                    sig = sig * 31 + Mathf.RoundToInt(zp.x * 20f);
                    sig = sig * 31 + Mathf.RoundToInt(zp.y * 20f);
                    sig = sig * 31 + Mathf.RoundToInt(zp.z * 20f);
                    sig = sig * 31 + Mathf.RoundToInt(z.radius * 20f);
                    sig = sig * 31 + Mathf.RoundToInt(z.strength * 100f);
                    sig = sig * 31 + Mathf.RoundToInt(z.swirl * 100f);
                    sig = sig * 31 + Mathf.RoundToInt(z.pulseSpeed * 100f);
                    sig = sig * 31 + Mathf.RoundToInt(z.pulseAmount * 100f);
                    sig = sig * 31 + Mathf.RoundToInt(zd.x * 100f);
                    sig = sig * 31 + Mathf.RoundToInt(zd.y * 100f);
                }
            }
            if (hasPreviewSignature && ownsEditGlobals && sig == lastPreviewSignature)
                return;
            lastPreviewSignature = sig;
            hasPreviewSignature = true;

            var ranked = new List<KeyValuePair<float, MeadowGustZone>>(zones.Length);
            foreach (MeadowGustZone z in zones)
            {
                if (z.radius <= 0.001f || (Mathf.Abs(z.strength) <= 0.0001f && Mathf.Abs(z.swirl) <= 0.0001f)) continue;
                float score = Vector3.Distance(z.transform.position, refPos) - z.radius;
                ranked.Add(new KeyValuePair<float, MeadowGustZone>(score, z));
            }
            ranked.Sort((a, b) => a.Key.CompareTo(b.Key));

            int active = Mathf.Min(MaxActiveGusts, ranked.Count);
            for (int i = 0; i < active; i++)
            {
                MeadowGustZone z = ranked[i].Value;
                Vector3 p = z.transform.position;
                Vector2 dir = z.ResolvedDirectionXZ();
                Shader.SetGlobalVector("_UdonMeadowGustRegion" + i, new Vector4(p.x, p.y, p.z, z.radius));
                Shader.SetGlobalVector("_UdonMeadowGustFlow" + i, new Vector4(dir.x, dir.y, z.strength, z.swirl));
                Shader.SetGlobalVector("_UdonMeadowGustPulse" + i, new Vector4(z.pulseSpeed, Mathf.Clamp01(z.pulseAmount), 0f, 0f));
            }
            for (int i = active; i < MaxActiveGusts; i++)
            {
                Shader.SetGlobalVector("_UdonMeadowGustRegion" + i, Vector4.zero);
                Shader.SetGlobalVector("_UdonMeadowGustFlow" + i, Vector4.zero);
                Shader.SetGlobalVector("_UdonMeadowGustPulse" + i, Vector4.zero);
            }
            Shader.SetGlobalFloat("_UdonMeadowGustCount", active);
            ownsEditGlobals = true;
        }

        public static void ClearEditGlobals()
        {
            if (!ownsEditGlobals) return;
            Shader.SetGlobalFloat("_UdonMeadowGustCount", 0f);
            for (int i = 0; i < MaxActiveGusts; i++)
            {
                Shader.SetGlobalVector("_UdonMeadowGustRegion" + i, Vector4.zero);
                Shader.SetGlobalVector("_UdonMeadowGustFlow" + i, Vector4.zero);
                Shader.SetGlobalVector("_UdonMeadowGustPulse" + i, Vector4.zero);
            }
            ownsEditGlobals = false;
            hasPreviewSignature = false;
        }

        public static MeadowGustZone CreateZoneAt(Vector3 worldPos)
        {
            MeadowPainterWindow.SelectOrCreateEnvironmentController(false);
            int existingCount = FindSceneZones().Length;
            var go = new GameObject("Meadow Gust Zone " + (existingCount + 1));
            go.transform.position = worldPos;
            go.transform.rotation = Quaternion.Euler(0f, 65f, 0f);
            Undo.RegisterCreatedObjectUndo(go, "创建场景阵风区域");
            var zone = Undo.AddComponent<MeadowGustZone>(go);
            InvalidateCache();
            sceneHasGustZones = true;
            SyncSceneControllers(true);
            UpdateEditModePreview(SceneView.lastActiveSceneView);
            Selection.activeGameObject = go;
            SceneView.RepaintAll();
            return zone;
        }

        private static bool ArraysEqual(Transform[] a, Transform[] b)
        {
            if (ReferenceEquals(a, b)) return true;
            if (a == null || b == null || a.Length != b.Length) return false;
            for (int i = 0; i < a.Length; i++) if (a[i] != b[i]) return false;
            return true;
        }

        private static bool VectorsEqual(Vector4[] a, Vector4[] b)
        {
            if (ReferenceEquals(a, b)) return true;
            if (a == null || b == null || a.Length != b.Length) return false;
            for (int i = 0; i < a.Length; i++) if (a[i] != b[i]) return false;
            return true;
        }
    }

    [CustomEditor(typeof(MeadowGustZone))]
    [CanEditMultipleObjects]
    public sealed class MeadowGustZoneEditor : UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            serializedObject.Update();
            EditorGUILayout.HelpBox("可任意摆放或 Ctrl+D 复制，运行时按距离启用玩家周边最近 8 个；旋转物体即可调整风向。", MessageType.None);
            EditorGUILayout.PropertyField(serializedObject.FindProperty("radius"), new GUIContent("影响半径 / 米"));
            EditorGUILayout.PropertyField(serializedObject.FindProperty("strength"), new GUIContent("定向风力"));
            EditorGUILayout.PropertyField(serializedObject.FindProperty("swirl"), new GUIContent("旋涡力度（正逆/负顺）"));
            EditorGUILayout.PropertyField(serializedObject.FindProperty("pulseSpeed"), new GUIContent("阵风波动频率"));
            EditorGUILayout.PropertyField(serializedObject.FindProperty("pulseAmount"), new GUIContent("阵风起伏幅度"));
            var useForward = serializedObject.FindProperty("useTransformForward");
            EditorGUILayout.PropertyField(useForward, new GUIContent("跟随物体朝向（+Z 轴）"));
            if (!useForward.boolValue)
            {
                EditorGUI.indentLevel++;
                EditorGUILayout.PropertyField(serializedObject.FindProperty("directionDegrees"), new GUIContent("固定世界风向 / 度"));
                EditorGUI.indentLevel--;
            }

            EditorGUILayout.Space(4f);
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("同步到运行控制器", GUILayout.Height(23f)))
                {
                    MeadowPainterWindow.SelectOrCreateEnvironmentController(false);
                    MeadowGustZoneSync.SyncSceneControllers(true);
                    MeadowGustZoneSync.UpdateEditModePreview(SceneView.lastActiveSceneView);
                }
                if (GUILayout.Button("选中运行控制器", GUILayout.Height(23f)))
                    MeadowPainterWindow.SelectOrCreateEnvironmentController(true);
            }

            if (serializedObject.ApplyModifiedProperties())
            {
                MeadowGustZoneSync.SyncSceneControllers(false);
                MeadowGustZoneSync.UpdateEditModePreview(SceneView.lastActiveSceneView);
                SceneView.RepaintAll();
            }
        }

        private void OnSceneGUI()
        {
            var zone = target as MeadowGustZone;
            if (zone == null) return;
            Color old = Handles.color;
            Handles.color = new Color(0.25f, 0.90f, 1.0f, 0.9f);
            EditorGUI.BeginChangeCheck();
            float nextRadius = Handles.RadiusHandle(Quaternion.identity, zone.transform.position, Mathf.Max(0.5f, zone.radius));
            if (EditorGUI.EndChangeCheck())
            {
                Undo.RecordObject(zone, "调整阵风区域半径");
                zone.radius = Mathf.Clamp(nextRadius, 0.5f, 120f);
                EditorUtility.SetDirty(zone);
                MeadowGustZoneSync.SyncSceneControllers(false);
                MeadowGustZoneSync.UpdateEditModePreview(SceneView.lastActiveSceneView);
            }
            Handles.color = old;
        }
    }
}
