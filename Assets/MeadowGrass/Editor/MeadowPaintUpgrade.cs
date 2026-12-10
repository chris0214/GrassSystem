using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace MeadowGrass.Editor
{
    [InitializeOnLoad]
    public static class MeadowPaintUpgrade
    {
        static MeadowPaintUpgrade()
        {
            EditorSceneManager.sceneSaved += MeadowProceduralBuilder.PruneUnusedMeshesForScene;
            if (Application.isBatchMode) return;
            EditorApplication.delayCall += UpgradeLoadedScene;
            EditorSceneManager.sceneOpened += (scene, mode) => EditorApplication.delayCall += () => CheckSceneIntegrity(scene);
            EditorApplication.playModeStateChanged += state =>
            {
                if (state == PlayModeStateChange.EnteredEditMode)
                    EditorApplication.delayCall += UpgradeLoadedScene;
            };
        }

        private static void UpgradeLoadedScene()
        {
            if (EditorApplication.isCompiling || EditorApplication.isUpdating)
            {
                EditorApplication.delayCall += UpgradeLoadedScene;
                return;
            }
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            CheckSceneIntegrity(UnityEngine.SceneManagement.SceneManager.GetActiveScene());
        }

        private static void CheckSceneIntegrity(UnityEngine.SceneManagement.Scene scene)
        {
            if (EditorApplication.isCompiling || EditorApplication.isUpdating)
            {
                EditorApplication.delayCall += () => CheckSceneIntegrity(scene);
                return;
            }
            if (EditorApplication.isPlayingOrWillChangePlaymode || !scene.IsValid() || !scene.isLoaded) return;
            string scenePath = scene.path;
            if (string.IsNullOrEmpty(scenePath)) return;
            foreach (string guid in AssetDatabase.FindAssets("t:MeadowPaintData"))
            {
                string assetPath = AssetDatabase.GUIDToAssetPath(guid);
                if (!MeadowProceduralBuilder.MatchesScenePathFast(assetPath, scenePath)) continue;
                var data = AssetDatabase.LoadAssetAtPath<MeadowPaintData>(assetPath);
                if (data == null || data.scenePath != scenePath || data.formatVersion >= MeadowPaintData.CurrentFormat
                    || MeadowPaintBuilder.FindRoot(data) == null) continue;
                UpgradeData(data);
            }
            MeadowProceduralBuilder.TryAutoHealScene(scene);
        }

        public static bool UpgradeData(MeadowPaintData data)
        {
            if (data == null) return false;
            if (data.formatVersion >= MeadowPaintData.CurrentFormat) return true;
            string scenePath = UnityEngine.SceneManagement.SceneManager.GetActiveScene().path;
            if (data.scenePath != scenePath || MeadowPaintBuilder.FindRoot(data) == null) return false;
            try
                {
                    string backup = "Assets/MeadowGrass Recovery/" + DateTime.Now.ToString("yyyyMMdd-HHmmss");
                    MeadowGrassBuilder.EnsureFolder(backup);
                    File.WriteAllText(backup + "/" + data.name + ".json", JsonUtility.ToJson(data));
                    if (!EditorSceneManager.SaveScene(UnityEngine.SceneManagement.SceneManager.GetActiveScene(),
                        backup + "/" + Path.GetFileName(scenePath), true))
                        throw new IOException("无法保存升级前场景副本。");
                    int count = data.tufts.Count;
                    EditorUtility.DisplayProgressBar("更新草地", "保留种植数据，重建连续密度网格", 0.5f);
                    MeadowPaintBuilder.Rebuild(data);
                    AssetDatabase.SaveAssets();
                    if (!EditorSceneManager.SaveScene(UnityEngine.SceneManagement.SceneManager.GetActiveScene()))
                        throw new IOException("网格已更新，但场景保存失败。请保存当前场景。");
                    Debug.Log($"MEADOW_UPGRADE_SUCCESS format={data.formatVersion} tufts={count}->{data.tufts.Count} backup={backup}", data);
                    SceneView.RepaintAll();
                    return true;
                }
                catch (Exception e)
                {
                    Debug.LogError("草地升级未完成：" + e.Message + "。在草地画笔顶部点击重新生成可重试。", data);
                    return false;
                }
                finally { EditorUtility.ClearProgressBar(); }
        }
    }
}
