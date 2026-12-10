using System;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace MeadowGrass.Editor
{
    /// <summary>
    /// One-click baker that captures the bound Unity Terrain splatmap (or ground MeshRenderer material)
    /// into a world-aligned color texture for seamless grass-root-to-ground blending (zero runtime overhead when disabled).
    /// </summary>
    public static class MeadowTerrainColorBaker
    {
        public const int DefaultResolution = 512;
        private const int LayerSampleSize = 64;

        public sealed class BakeResult
        {
            public Texture2D texture;
            public string assetPath;
            public Vector4 bounds;
            public string sourceSummary;
        }

        [MenuItem("Tools/GrassTool/烘焙地形融合色图", false, 35)]
        public static void BakeActiveSceneFromMenu()
        {
            Scene scene = SceneManager.GetActiveScene();
            if (!scene.IsValid() || !scene.isLoaded || string.IsNullOrEmpty(scene.path))
            {
                EditorUtility.DisplayDialog("烘焙地形融合色图", "请先打开一个已保存的 .unity 场景。", "好的");
                return;
            }
            MeadowPaintData target = Selection.activeObject as MeadowPaintData;
            if (target == null)
            {
                foreach (string guid in AssetDatabase.FindAssets("t:MeadowPaintData"))
                {
                    string path = AssetDatabase.GUIDToAssetPath(guid);
                    if (!MeadowProceduralBuilder.MatchesScenePathFast(path, scene.path)) continue;
                    var candidate = AssetDatabase.LoadAssetAtPath<MeadowPaintData>(path);
                    if (candidate != null && string.Equals(candidate.scenePath, scene.path, StringComparison.OrdinalIgnoreCase))
                    { target = candidate; break; }
                }
            }
            if (target == null)
            {
                EditorUtility.DisplayDialog("烘焙地形融合色图", "当前场景未找到绑定的草地数据（MeadowPaintData）。请在 GrassTool 窗口中选择草地后重试。", "好的");
                return;
            }
            try
            {
                BakeResult res = Bake(target, DefaultResolution);
                EditorUtility.DisplayDialog("烘焙完成",
                    $"已从 {res.sourceSummary} 烘焙地形融合色图并自动绑定到材质：\n{res.assetPath}\n\n草根已与地形底色无缝过渡，可在 GrassTool 中微调「草根融地强度」。",
                    "好的");
            }
            catch (Exception ex)
            {
                Debug.LogException(ex);
                EditorUtility.DisplayDialog("烘焙失败", ex.Message, "好的");
            }
        }

        public static BakeResult Bake(MeadowPaintData data, int resolution = DefaultResolution, Collider surfaceOverride = null)
        {
            if (data == null || data.material == null)
                throw new InvalidOperationException("需要有效的草地数据与草地材质。");
            Collider surface = surfaceOverride != null ? surfaceOverride : data.ResolveSurface();
            if (surface == null)
                throw new InvalidOperationException("请先在 GrassTool 中绑定生长地面（Terrain 或 MeshCollider）。");
            if (string.IsNullOrEmpty(data.outputFolder))
                throw new InvalidOperationException("草地数据缺少 outputFolder 输出目录。");

            int res = Mathf.Clamp(resolution, 64, 2048);
            MeadowGrassBuilder.EnsureFolder(data.outputFolder);
            string assetPath = data.outputFolder.TrimEnd('/') + "/Terrain Ground Color.png";

            Color[] pixels;
            Vector4 worldBounds;
            string sourceSummary;

            Terrain terrain = surface.GetComponent<Terrain>();
            if (terrain != null && terrain.terrainData != null)
            {
                pixels = BakeFromTerrain(terrain, res, out worldBounds);
                sourceSummary = $"Terrain「{terrain.name}」（{terrain.terrainData.terrainLayers.Length} 层地表）";
            }
            else
            {
                pixels = BakeFromColliderRenderer(surface, res, out worldBounds);
                sourceSummary = $"地面物体「{surface.name}」";
            }

            byte[] png;
            Texture2D tex = null;
            try
            {
                tex = new Texture2D(res, res, TextureFormat.RGBA32, false, false);
                tex.SetPixels(pixels);
                tex.Apply(false, false);
                png = tex.EncodeToPNG();
            }
            finally
            {
                if (tex != null) Object.DestroyImmediate(tex);
            }

            string fullDiskPath = Path.GetFullPath(assetPath);
            Directory.CreateDirectory(Path.GetDirectoryName(fullDiskPath));
            File.WriteAllBytes(fullDiskPath, png);
            AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceUpdate);

            var importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (importer != null)
            {
                importer.textureType = TextureImporterType.Default;
                importer.sRGBTexture = true;
                importer.wrapMode = TextureWrapMode.Clamp;
                importer.filterMode = FilterMode.Bilinear;
                importer.mipmapEnabled = true;
                importer.maxTextureSize = Mathf.Max(512, res);
                importer.textureCompression = TextureImporterCompression.CompressedHQ;
                importer.SaveAndReimport();
            }

            Texture2D imported = AssetDatabase.LoadAssetAtPath<Texture2D>(assetPath);
            if (imported == null)
                throw new IOException("烘焙色图写入成功但导入失败：" + assetPath);

            Material mat = data.material;
            Undo.RecordObject(mat, "烘焙并绑定地形融合色图");
            if (mat.HasProperty("_GroundColorMap")) mat.SetTexture("_GroundColorMap", imported);
            if (mat.HasProperty("_GroundColorBounds")) mat.SetVector("_GroundColorBounds", worldBounds);
            if (mat.HasProperty("_GroundColorBlend") && mat.GetFloat("_GroundColorBlend") < 0.05f)
                mat.SetFloat("_GroundColorBlend", 0.72f);
            if (mat.HasProperty("_GroundColorHeight") && mat.GetFloat("_GroundColorHeight") < 0.16f)
                mat.SetFloat("_GroundColorHeight", 0.75f);
            EditorUtility.SetDirty(mat);
            MeadowGroundCover.Sync(mat);
            MeadowGrassShaderGUI.ValidateMaterialSettings(mat);
            AssetDatabase.SaveAssetIfDirty(mat);
            SceneView.RepaintAll();

            return new BakeResult
            {
                texture = imported,
                assetPath = assetPath,
                bounds = worldBounds,
                sourceSummary = sourceSummary
            };
        }

        public static void Clear(MeadowPaintData data)
        {
            if (data == null || data.material == null) return;
            Material mat = data.material;
            Undo.RecordObject(mat, "清除地形融合色图");
            if (mat.HasProperty("_GroundColorMap")) mat.SetTexture("_GroundColorMap", null);
            if (mat.HasProperty("_GroundColorBlend")) mat.SetFloat("_GroundColorBlend", 0f);
            EditorUtility.SetDirty(mat);
            MeadowGroundCover.Sync(mat);
            MeadowGrassShaderGUI.ValidateMaterialSettings(mat);
            SceneView.RepaintAll();
        }

        private static Color[] BakeFromTerrain(Terrain terrain, int res, out Vector4 worldBounds)
        {
            TerrainData td = terrain.terrainData;
            Vector3 pos = terrain.transform.position;
            Vector3 size = td.size;
            worldBounds = new Vector4(pos.x, pos.z, Mathf.Max(0.01f, size.x), Mathf.Max(0.01f, size.z));

            int aw = td.alphamapWidth;
            int ah = td.alphamapHeight;
            int layersCount = td.alphamapLayers;
            TerrainLayer[] layers = td.terrainLayers;
            Color[] output = new Color[res * res];

            if (layersCount <= 0 || layers == null || layers.Length == 0 || aw <= 0 || ah <= 0)
            {
                Color fallback = new Color(0.22f, 0.34f, 0.14f, 1f);
                for (int i = 0; i < output.Length; i++) output[i] = fallback;
                return output;
            }

            float[,,] alphas = td.GetAlphamaps(0, 0, aw, ah);
            int validLayers = Mathf.Min(layersCount, layers.Length);
            var layerBuffers = new Color[validLayers][];
            var layerTile = new Vector2[validLayers];
            var layerOffset = new Vector2[validLayers];
            var layerTint = new Color[validLayers];

            for (int l = 0; l < validLayers; l++)
            {
                TerrainLayer layer = layers[l];
                layerTile[l] = layer != null ? new Vector2(Mathf.Max(0.01f, layer.tileSize.x), Mathf.Max(0.01f, layer.tileSize.y)) : new Vector2(15f, 15f);
                layerOffset[l] = layer != null ? layer.tileOffset : Vector2.zero;
                Color remap = layer != null ? new Color(layer.diffuseRemapMax.x, layer.diffuseRemapMax.y, layer.diffuseRemapMax.z, 1f) : Color.white;
                if (remap.r + remap.g + remap.b <= 0.01f) remap = Color.white;
                layerTint[l] = remap;
                layerBuffers[l] = layer != null && layer.diffuseTexture != null
                    ? ReadTextureToSrgbBuffer(layer.diffuseTexture, LayerSampleSize)
                    : null;
            }

            for (int y = 0; y < res; y++)
            {
                float v = (y + 0.5f) / res;
                float fy = Mathf.Clamp(v * (ah - 1), 0f, ah - 1.0001f);
                int ay0 = Mathf.FloorToInt(fy);
                int ay1 = Mathf.Min(ah - 1, ay0 + 1);
                float ty = fy - ay0;

                for (int x = 0; x < res; x++)
                {
                    float u = (x + 0.5f) / res;
                    float fx = Mathf.Clamp(u * (aw - 1), 0f, aw - 1.0001f);
                    int ax0 = Mathf.FloorToInt(fx);
                    int ax1 = Mathf.Min(aw - 1, ax0 + 1);
                    float tx = fx - ax0;

                    float r = 0f, g = 0f, b = 0f, wSum = 0f;
                    for (int l = 0; l < validLayers; l++)
                    {
                        float a00 = alphas[ay0, ax0, l];
                        float a10 = alphas[ay0, ax1, l];
                        float a01 = alphas[ay1, ax0, l];
                        float a11 = alphas[ay1, ax1, l];
                        float w = Mathf.Lerp(Mathf.Lerp(a00, a10, tx), Mathf.Lerp(a01, a11, tx), ty);
                        if (w <= 0.0005f) continue;

                        Color c = layerTint[l];
                        Color[] buf = layerBuffers[l];
                        if (buf != null)
                        {
                            float tu = (u * size.x - layerOffset[l].x) / layerTile[l].x;
                            float tv = (v * size.z - layerOffset[l].y) / layerTile[l].y;
                            tu -= Mathf.Floor(tu);
                            tv -= Mathf.Floor(tv);
                            int sx = Mathf.Clamp(Mathf.FloorToInt(tu * LayerSampleSize), 0, LayerSampleSize - 1);
                            int sy = Mathf.Clamp(Mathf.FloorToInt(tv * LayerSampleSize), 0, LayerSampleSize - 1);
                            Color sample = buf[sy * LayerSampleSize + sx];
                            c = new Color(sample.r * c.r, sample.g * c.g, sample.b * c.b, 1f);
                        }
                        r += c.r * w; g += c.g * w; b += c.b * w; wSum += w;
                    }
                    if (wSum > 0.0001f)
                        output[y * res + x] = new Color(r / wSum, g / wSum, b / wSum, 1f);
                    else
                        output[y * res + x] = new Color(0.22f, 0.34f, 0.14f, 1f);
                }
            }
            return output;
        }

        private static Color[] BakeFromColliderRenderer(Collider surface, int res, out Vector4 worldBounds)
        {
            Bounds b = surface.bounds;
            worldBounds = new Vector4(b.min.x, b.min.z, Mathf.Max(0.01f, b.size.x), Mathf.Max(0.01f, b.size.z));
            Renderer rend = surface.GetComponent<Renderer>();
            Color tint = new Color(0.22f, 0.34f, 0.14f, 1f);
            Texture mainTex = null;
            if (rend != null && rend.sharedMaterial != null)
            {
                Material m = rend.sharedMaterial;
                if (m.HasProperty("_BaseColor")) tint = m.GetColor("_BaseColor");
                else if (m.HasProperty("_Color")) tint = m.GetColor("_Color");
                if (m.HasProperty("_BaseMap")) mainTex = m.GetTexture("_BaseMap");
                else if (m.HasProperty("_MainTex")) mainTex = m.GetTexture("_MainTex");
            }
            if (mainTex != null)
            {
                Color[] sampled = ReadTextureToSrgbBuffer(mainTex, res);
                for (int i = 0; i < sampled.Length; i++)
                {
                    Color s = sampled[i];
                    sampled[i] = new Color(s.r * tint.r, s.g * tint.g, s.b * tint.b, 1f);
                }
                return sampled;
            }
            Color[] solid = new Color[res * res];
            for (int i = 0; i < solid.Length; i++) solid[i] = tint;
            return solid;
        }

        private static Color[] ReadTextureToSrgbBuffer(Texture source, int size)
        {
            RenderTexture rt = RenderTexture.GetTemporary(size, size, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            RenderTexture prev = RenderTexture.active;
            Texture2D tmp = null;
            try
            {
                Graphics.Blit(source, rt);
                RenderTexture.active = rt;
                tmp = new Texture2D(size, size, TextureFormat.RGBA32, false, false);
                tmp.ReadPixels(new Rect(0, 0, size, size), 0, 0);
                tmp.Apply(false, false);
                return tmp.GetPixels();
            }
            finally
            {
                if (tmp != null) Object.DestroyImmediate(tmp);
                RenderTexture.active = prev;
                RenderTexture.ReleaseTemporary(rt);
            }
        }
    }
}
