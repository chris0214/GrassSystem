using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace MeadowGrass.Editor
{
    public static class MeadowPaintBuilder
    {
        public sealed class Statistics
        {
            public int tufts, blades, chunks, nearTriangles, middleTriangles, farTriangles, shadowTriangles;
            public long meshBytes;
            public long textureBytes;
            public int uniqueMeshes;
        }

        public static Vector2Int Cell(Vector3 p, float size)
        {
            return new Vector2Int(Mathf.FloorToInt(p.x / size), Mathf.FloorToInt(p.z / size));
        }

        public static GameObject FindRoot(MeadowPaintData data)
        {
            if (data == null || string.IsNullOrEmpty(data.rootName)) return null;
            foreach (GameObject go in UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects())
                if (go.name == data.rootName) return go;
            return null;
        }

        public static Statistics Rebuild(MeadowPaintData data, HashSet<Vector2Int> dirty = null, bool recordUndo = true, bool updateGroundCover = true)
        {
            if (MeadowProceduralBuilder.IsProcedural(data))
                return MeadowProceduralBuilder.Rebuild(data, dirty, recordUndo, updateGroundCover);
            bool upgrade = data != null && data.formatVersion < MeadowPaintData.CurrentFormat;
            if (upgrade)
            {
                if (recordUndo) Undo.RegisterCompleteObjectUndo(data, "修复旧版草地参数与网格");
                MeadowPaintSettings s = data.settings;
                s.continuousDensity = true;
                if (!Finite(s.coverageCompensation) || s.coverageCompensation < 0 || s.coverageCompensation > 1)
                    s.coverageCompensation = 0.7f;
                if (!Finite(s.nearThreshold) || s.nearThreshold <= 0.002f || s.nearThreshold >= 1)
                    s.nearThreshold = 0.2f;
                if (!Finite(s.middleThreshold) || s.middleThreshold <= 0.001f || s.middleThreshold >= s.nearThreshold)
                    s.middleThreshold = Mathf.Min(0.07f, s.nearThreshold * 0.5f);
                if (!Finite(s.cullThreshold) || s.cullThreshold <= 0 || s.cullThreshold >= s.middleThreshold)
                    s.cullThreshold = Mathf.Min(0.008f, s.middleThreshold * 0.25f);
                if (s.maximumTufts < 0) s.maximumTufts = 0;
                dirty = null;
            }
            Validate(data);
            var groups = new Dictionary<Vector2Int, List<MeadowTuft>>();
            foreach (MeadowTuft tuft in data.tufts)
            {
                Vector2Int key = Cell(tuft.position, data.settings.chunkSize);
                if (dirty != null && !dirty.Contains(key)) continue;
                if (!groups.TryGetValue(key, out List<MeadowTuft> list))
                    groups.Add(key, list = new List<MeadowTuft>());
                list.Add(tuft);
            }
            GameObject root = FindRoot(data);
            if (root == null)
            {
                // The renderer root is a reproducible cache, not a separate edit.
                root = new GameObject(data.rootName);
            }
            // Meshes are reproducible caches; paint data is the only editable authority.
            for (int i = root.transform.childCount - 1; i >= 0; i--)
            {
                Transform child = root.transform.GetChild(i);
                if (dirty == null || dirty.Contains(ParseCell(child.name)))
                    UnityEngine.Object.DestroyImmediate(child.gameObject);
            }
            MeadowGrassBuilder.EnsureFolder(data.outputFolder);
            foreach (KeyValuePair<Vector2Int, List<MeadowTuft>> pair in groups)
                BuildChunk(data, root, pair.Key, pair.Value);
            data.formatVersion = MeadowPaintData.CurrentFormat;
            EditorUtility.SetDirty(data);
            EditorSceneManager.MarkSceneDirty(root.scene);
            return GetStatistics(data);
        }

        public static Statistics GetStatistics(MeadowPaintData data)
        {
            if (data == null) return new Statistics();
            if (MeadowProceduralBuilder.IsProcedural(data)) return MeadowProceduralBuilder.GetStatistics(data);
            var stats = new Statistics
            {
                tufts = data.tufts != null ? data.tufts.Count : 0,
                blades = (data.tufts != null ? data.tufts.Count : 0) * (data.settings != null ? data.settings.bladesPerTuft : 0)
            };
            GameObject root = FindRoot(data);
            if (root == null) return stats;
            stats.chunks = root.transform.childCount;
            foreach (MeshFilter filter in root.GetComponentsInChildren<MeshFilter>())
            {
                Mesh mesh = filter.sharedMesh;
                if (mesh == null) continue;
                int triangles = (int)mesh.GetIndexCount(0) / 3;
                if (filter.name == "Near") stats.nearTriangles += triangles;
                if (filter.name == "Middle") stats.middleTriangles += triangles;
                if (filter.name == "Far") stats.farTriangles += triangles;
                stats.meshBytes += (long)mesh.vertexCount * (mesh.HasVertexAttribute(VertexAttribute.TexCoord3) ? 80 : 64) + mesh.GetIndexCount(0) *
                    (mesh.indexFormat == IndexFormat.UInt32 ? 4L : 2L);
            }
            return stats;
        }

        public static void ApplyProfile(MeadowPaintData data, int profile)
        {
            if (data == null || data.settings == null) return;
            MeadowPaintSettings s = data.settings;
            s.segments = profile == 0 ? 2 : profile == 1 ? 3 : 4;
            s.middleDensity = profile == 0 ? 0.38f : profile == 1 ? 0.55f : 0.75f;
            s.farDensity = profile == 0 ? 0.12f : profile == 1 ? 0.22f : 0.35f;
            s.nearThreshold = profile == 0 ? 0.28f : profile == 1 ? 0.2f : 0.14f;
            s.middleThreshold = profile == 0 ? 0.1f : profile == 1 ? 0.07f : 0.045f;
            s.cullThreshold = profile == 0 ? 0.014f : profile == 1 ? 0.008f : 0.004f;
            s.nearShadows = profile != 0;
            s.middleShadows = profile == 2;
            s.reduceDistantBlades = profile <= 1;
        }

        public static void ApplyCoveragePreset(MeadowPaintData data, int preset)
        {
            if (data == null || data.settings == null) return;
            MeadowPaintSettings s = data.settings;
            s.tuftsPerSquareMeter = preset == 0 ? 8 : preset == 1 ? 18 : 30;
            s.middleDensity = preset == 0 ? 0.55f : preset == 1 ? 0.75f : 0.9f;
            s.farDensity = preset == 0 ? 0.22f : preset == 1 ? 0.4f : 0.6f;
            s.coverageCompensation = 0.7f;
            s.continuousDensity = true;
        }

        private static void BuildChunk(MeadowPaintData data, GameObject root, Vector2Int cell, List<MeadowTuft> tufts)
        {
            MeadowPaintSettings s = data.settings;
            Vector3 origin = new Vector3((cell.x + 0.5f) * s.chunkSize, 0, (cell.y + 0.5f) * s.chunkSize);
            float minimum = float.MaxValue, maximum = float.MinValue;
            foreach (MeadowTuft t in tufts) { minimum = Mathf.Min(minimum, t.position.y); maximum = Mathf.Max(maximum, t.position.y); }
            origin.y = minimum;
            var chunk = new GameObject(cell.x + "_" + cell.y);
            chunk.transform.SetParent(root.transform, false);
            chunk.transform.position = origin;
            var lods = new LOD[3];
            string[] names = { "Near", "Middle", "Far" };
            float[] ratios = { 1, s.middleDensity, s.farDensity };
            float[] thresholds = { s.nearThreshold, s.middleThreshold, s.cullThreshold };
            List<MeadowGrassBuilder.Blade> blades = ExpandTufts(tufts, s);
            for (int level = 0; level < 3; level++)
            {
                float widthMultiplier = s.continuousDensity ? 1
                    : Mathf.Lerp(1, Mathf.Min(2.4f, 1 / Mathf.Sqrt(ratios[level])), s.coverageCompensation);
                var buildSettings = new MeadowGrassSettings { height = s.height, width = s.width * widthMultiplier };
                var adjusted = new List<MeadowGrassBuilder.Blade>(blades.Count);
                foreach (MeadowGrassBuilder.Blade blade in blades)
                {
                    MeadowGrassBuilder.Blade b = blade;
                    b.width *= widthMultiplier;
                    adjusted.Add(b);
                }
                Mesh mesh = MeadowGrassBuilder.CreateMesh(adjusted, origin, Mathf.Max(1, s.segments - level),
                    s.continuousDensity ? 1 : ratios[level], buildSettings,
                    s.continuousDensity ? new Vector4(s.middleDensity, s.farDensity, s.coverageCompensation, 1) : Vector4.zero);
                mesh.name = cell.x + "_" + cell.y + "_" + level;
                string path = data.outputFolder + "/" + cell.x + "_" + cell.y + "_" + level + ".asset";
                Mesh cached = AssetDatabase.LoadAssetAtPath<Mesh>(path);
                if (cached == null) AssetDatabase.CreateAsset(mesh, path);
                else
                {
                    EditorUtility.CopySerialized(mesh, cached);
                    UnityEngine.Object.DestroyImmediate(mesh);
                    mesh = cached;
                    EditorUtility.SetDirty(mesh);
                }
                var go = new GameObject(names[level]);
                go.transform.SetParent(chunk.transform, false);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                MeshRenderer renderer = go.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = data.material;
                renderer.shadowCastingMode = (s.continuousDensity && s.nearShadows)
                    || (!s.continuousDensity && ((level == 0 && s.nearShadows) || (level == 1 && s.middleShadows)))
                    ? ShadowCastingMode.TwoSided : ShadowCastingMode.Off;
                renderer.receiveShadows = true;
                renderer.lightProbeUsage = LightProbeUsage.BlendProbes;
                lods[level] = new LOD(thresholds[level], new Renderer[] { renderer }) { fadeTransitionWidth = 0.18f };
            }
            LODGroup lod = chunk.AddComponent<LODGroup>();
            lod.SetLODs(lods);
            lod.fadeMode = LODFadeMode.CrossFade;
            lod.animateCrossFading = false;
            lod.localReferencePoint = new Vector3(0, (maximum - minimum) * 0.5f + s.height.y * 0.5f, 0);
            lod.size = Mathf.Max(s.chunkSize, maximum - minimum + s.height.y);
        }

        public static List<MeadowGrassBuilder.Blade> ExpandTufts(List<MeadowTuft> tufts, MeadowPaintSettings s)
        {
            var blades = new List<MeadowGrassBuilder.Blade>(tufts.Count * s.bladesPerTuft);
            foreach (MeadowTuft tuft in tufts)
            {
                var random = new System.Random(tuft.seed);
                Vector3 up = Vector3.Slerp(Vector3.up, tuft.normal, s.alignment).normalized;
                Vector3 right = Vector3.Cross(tuft.normal, Mathf.Abs(tuft.normal.z) > 0.95f ? Vector3.right : Vector3.forward).normalized;
                Vector3 forward = Vector3.Cross(right, tuft.normal).normalized;
                for (int i = 0; i < s.bladesPerTuft; i++)
                {
                    float angle = (i * 2.399963f + Next(random) * 0.65f);
                    float radius = Mathf.Sqrt(Next(random)) * s.tuftRadius;
                    float height = Mathf.Lerp(s.height.x, s.height.y, Next(random)) * tuft.scale;
                    blades.Add(new MeadowGrassBuilder.Blade
                    {
                        root = tuft.position + (right * Mathf.Cos(angle) + forward * Mathf.Sin(angle)) * radius,
                        up = up,
                        angle = tuft.yaw + angle * Mathf.Rad2Deg * 0.35f + Next(random) * 55,
                        height = height,
                        width = Mathf.Lerp(s.width.x, s.width.y, Next(random)) * Mathf.Sqrt(tuft.scale),
                        seed = Next(random),
                        lodSeed = Next(random)
                    });
                }
            }
            return blades;
        }

        private static float Next(System.Random random) => (float)random.NextDouble();

        private static Vector2Int ParseCell(string name)
        {
            string[] parts = name.Split('_');
            return parts.Length == 2 && int.TryParse(parts[0], out int x) && int.TryParse(parts[1], out int y)
                ? new Vector2Int(x, y) : new Vector2Int(int.MinValue, int.MinValue);
        }

        public static void Validate(MeadowPaintData data)
        {
            if (data == null || data.material == null || data.material.shader == null
                || (data.material.shader.name != "Meadow/Grass (BIRP)"
                && !MeadowProceduralBuilder.IsProcedural(data)))
                throw new InvalidOperationException("请选择草地数据和 Meadow 草地材质。");
            MeadowPaintSettings s = data.settings;
            if (!Finite(s.coverageCompensation) || s.coverageCompensation < 0 || s.coverageCompensation > 1)
                throw new InvalidOperationException($"宽度补偿必须在 0 到 1 之间，当前为 {s.coverageCompensation}。");
            if (!Finite(s.nearThreshold) || !Finite(s.middleThreshold) || !Finite(s.cullThreshold)
                || s.nearThreshold >= 1 || s.cullThreshold <= 0
                || s.nearThreshold <= s.middleThreshold || s.middleThreshold <= s.cullThreshold)
                throw new InvalidOperationException($"LOD 占比必须满足 1 > 近景 > 中景 > 剔除 > 0。当前：{s.nearThreshold} / {s.middleThreshold} / {s.cullThreshold}。");
            if (s.chunkSize < 2 || s.chunkSize > 64 || s.bladesPerTuft < 1 || s.bladesPerTuft > 20
                || s.segments < 1 || s.segments > 6 || s.height.x <= 0 || s.height.y < s.height.x
                || s.width.x <= 0 || s.width.y < s.width.x || s.middleDensity <= 0 || s.middleDensity > 1
                || s.farDensity <= 0 || s.farDensity > s.middleDensity || s.cullThreshold <= 0
                || s.nearThreshold <= s.middleThreshold || s.middleThreshold <= s.cullThreshold
                || s.tuftsPerSquareMeter <= 0 || s.maximumTufts < 0)
                throw new InvalidOperationException("检查尺寸、分段和 LOD 顺序：近景阈值 > 中景阈值 > 剔除阈值。");
            if (s.maximumTufts > 0 && data.tufts.Count > s.maximumTufts)
                throw new InvalidOperationException("草簇数量超过预算。请调高预算或擦除部分草地。");
            if (string.IsNullOrEmpty(data.outputFolder) || !data.outputFolder.StartsWith("Assets/", StringComparison.Ordinal)
                || data.outputFolder.Contains("..") || data.outputFolder.Contains("\\") || string.IsNullOrEmpty(data.rootName))
                throw new InvalidOperationException("草地输出路径需要位于 Assets 下，并设置场景根物体名称。");
        }

        private static bool Finite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);
    }
}
