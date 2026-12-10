using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace MeadowGrass.Editor
{
    public static class MeadowGroundCover
    {
        public const string RootName = "Ground Cover";
        public const string ShaderName = "Meadow/Distant Ground Cover (BIRP)";

        private struct CachedCoverBinding
        {
            public Texture grassDataTex;
            public Material coverMaterial;
        }

        private static readonly Dictionary<int, CachedCoverBinding> CoverBindingCache = new Dictionary<int, CachedCoverBinding>();

        private static readonly string[] VectorProps =
            { "_LocalGustA", "_LocalGustB", "_LocalFlowA", "_LocalFlowB", "_GroundColorBounds" };

        private static readonly string[] FloatProps =
        {
            "_LightingStyle", "_Roughness", "_RoughnessGradient", "_ReflectionStrength", "_NPRBands", "_NPRSoftness", "_NPRThreshold",
            "_DistanceRoughness", "_DistanceSpecularFade", "_LightingDistanceStart", "_LightingDistanceEnd", "_SpecularAntialiasing",
            "_GroundCover", "_CoverStart", "_CoverEnd", "_CoverStrength", "_DryAmount", "_ColorVariation", "_PatchSize", "_MacroColorMix", "_ColorMapSize", "_GradientPower",
            "_LightWrap", "_AmbientStrength", "_RootOcclusion", "_ShadowStrength", "_Translucency", "_TranslucencyPower", "_Specular", "_SpecularPower",
            "_ThinLeafTransmission", "_LeafThickness", "_TransmissionDistortion", "_TransmissionShadow",
            "_StylizedRimStrength", "_StylizedRimPower", "_StylizedWindHighlight", "_WindSheen", "_BladeSilkSheen", "_ShadowTintStrength",
            "_CloudShadowStrength", "_CloudShadowScale", "_CloudShadowSpeed",
            "_StylizedColorMix", "_NormalWaveStrength", "_WindSparkle", "_GroundColorBlend", "_GroundColorHeight", "_LawnStripeStrength", "_LawnStripeWidth",
            "_WindSpeed", "_WindDirection", "_GustStrength", "_WindMapSize", "_LocalPulseSpeed", "_LocalPulseAmount",
            "_AutoGustEnabled", "_AutoGustStrength", "_AutoGustScale", "_AutoGustSpeed", "_AutoGustDensity", "_AutoGustInterval", "_AutoGustVariation", "_AutoGustSeed",
            "_CullInMirror"
        };

        private static readonly string[] ColorProps =
        {
            "_RootColor", "_TipColor", "_DryColor", "_NPRShadowColor", "_TransmissionTint", "_StylizedRimColor",
            "_StylizedWindHighlightColor", "_WindSheenColor", "_BladeSilkColor", "_ShadowTintColor", "_StylizedWarmColor", "_StylizedCoolColor"
        };

        private static readonly string[] TexProps = { "_ColorMap", "_VectorWind", "_GroundColorMap" };

        public static void Sync(Material source, Material destination = null)
        {
            if (source == null || !source.HasProperty("_GroundCover")) return;
            if (destination == null)
            {
                Texture grassDataTex = source.HasProperty("_GrassData") ? source.GetTexture("_GrassData") : null;
                if (grassDataTex == null) return;
                int key = source.GetInstanceID();
                if (CoverBindingCache.TryGetValue(key, out var cached)
                    && cached.grassDataTex == grassDataTex && cached.coverMaterial != null)
                {
                    destination = cached.coverMaterial;
                }
                else
                {
                    string path = AssetDatabase.GetAssetPath(grassDataTex);
                    if (string.IsNullOrEmpty(path)) return;
                    var cache = AssetDatabase.LoadAssetAtPath<MeadowProceduralCache>(Path.GetDirectoryName(path).Replace('\\', '/') + "/Atlas Cache.asset");
                    if (cache == null || cache.coverMaterial == null) return;
                    destination = cache.coverMaterial;
                    CoverBindingCache[key] = new CachedCoverBinding { grassDataTex = grassDataTex, coverMaterial = destination };
                }
            }
            if (destination == null) return;
            bool changed = false;
            for (int i = 0; i < VectorProps.Length; i++)
            {
                string p = VectorProps[i];
                if (source.HasProperty(p) && destination.HasProperty(p) && destination.GetVector(p) != source.GetVector(p))
                { destination.SetVector(p, source.GetVector(p)); changed = true; }
            }
            for (int i = 0; i < FloatProps.Length; i++)
            {
                string p = FloatProps[i];
                if (source.HasProperty(p) && destination.HasProperty(p) && destination.GetFloat(p) != source.GetFloat(p))
                { destination.SetFloat(p, source.GetFloat(p)); changed = true; }
            }
            for (int i = 0; i < ColorProps.Length; i++)
            {
                string p = ColorProps[i];
                if (source.HasProperty(p) && destination.HasProperty(p) && destination.GetColor(p) != source.GetColor(p))
                { destination.SetColor(p, source.GetColor(p)); changed = true; }
            }
            for (int i = 0; i < TexProps.Length; i++)
            {
                string p = TexProps[i];
                if (source.HasProperty(p) && destination.HasProperty(p) && destination.GetTexture(p) != source.GetTexture(p))
                { destination.SetTexture(p, source.GetTexture(p)); changed = true; }
            }
            bool npr = source.HasProperty("_LightingStyle") && source.GetFloat("_LightingStyle") > 0.5f;
            if (npr != destination.IsKeywordEnabled("_MEADOW_NPR"))
            {
                if (npr) destination.EnableKeyword("_MEADOW_NPR"); else destination.DisableKeyword("_MEADOW_NPR");
                changed = true;
            }
            if (!destination.enableInstancing)
            {
                destination.enableInstancing = true;
                changed = true;
            }
            if (changed) EditorUtility.SetDirty(destination);
        }

        public static HashSet<string> ExpectedCoverCellNames(MeadowProceduralCache cache, float chunkSize)
        {
            var names = new HashSet<string>(StringComparer.Ordinal);
            if (cache == null || cache.cells == null || cache.cells.Count == 0) return names;
            int grouping = Mathf.Clamp(Mathf.FloorToInt(32 / Mathf.Max(0.25f, chunkSize)), 1, 4);
            var cellCoords = new List<Vector2Int>(cache.cells.Count);
            foreach (var rec in cache.cells) cellCoords.Add(rec.cell);
            foreach (var c in CoverCells(Expand(cellCoords), grouping))
                names.Add(c.x + "_" + c.y);
            return names;
        }

        public static void SyncSceneFromDisk(MeadowPaintData data, MeadowProceduralCache cache, GameObject root)
        {
            if (data == null || root == null) return;
            Transform container = root.transform.Find(RootName);
            if (data.tufts == null || data.tufts.Count == 0 || cache == null || cache.cells == null || cache.cells.Count == 0)
            {
                if (container != null) Object.DestroyImmediate(container.gameObject);
                return;
            }
            Material coverMat = cache.coverMaterial;
            if (coverMat == null && !string.IsNullOrEmpty(data.outputFolder))
                coverMat = AssetDatabase.LoadAssetAtPath<Material>(data.outputFolder.TrimEnd('/') + "/Ground Cover.mat");
            if (coverMat == null)
            {
                if (data.ResolveSurface() != null) Rebuild(data, cache, root, null);
                return;
            }
            var expected = ExpectedCoverCellNames(cache, data.settings.chunkSize);
            if (container == null)
            {
                container = new GameObject(RootName).transform;
                container.SetParent(root.transform, false);
            }
            for (int i = container.childCount - 1; i >= 0; i--)
            {
                Transform child = container.GetChild(i);
                if (!expected.Contains(child.name)) Object.DestroyImmediate(child.gameObject);
            }
            string folder = data.outputFolder.TrimEnd('/');
            int mounted = 0;
            foreach (string name in expected)
            {
                Mesh saved = AssetDatabase.LoadAssetAtPath<Mesh>(folder + "/Cover-" + name + ".asset");
                Transform child = container.Find(name);
                if (saved == null)
                {
                    if (child != null) Object.DestroyImmediate(child.gameObject);
                    continue;
                }
                if (child == null)
                {
                    child = new GameObject(name).transform;
                    child.SetParent(container, false);
                }
                var filter = child.GetComponent<MeshFilter>();
                if (filter == null) filter = child.gameObject.AddComponent<MeshFilter>();
                filter.sharedMesh = saved;
                var renderer = child.GetComponent<MeshRenderer>();
                if (renderer == null) renderer = child.gameObject.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = coverMat;
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.lightProbeUsage = LightProbeUsage.BlendProbes;
                renderer.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
                mounted++;
            }
            if (mounted == 0 && data.ResolveSurface() != null)
                Rebuild(data, cache, root, null);
        }

        public static void Rebuild(MeadowPaintData data, MeadowProceduralCache cache, GameObject root, HashSet<Vector2Int> dirty)
        {
            Transform container = root.transform.Find(RootName);
            Collider surface = data.ResolveSurface();
            HashSet<string> protectedGuids = MeadowProceduralBuilder.CollectSavedSceneReferencedGuids(root, data, out bool unknownFormatDirty);
            if (data.tufts.Count == 0 || surface == null)
            {
                if (container != null) Object.DestroyImmediate(container.gameObject);
                if (!unknownFormatDirty) DeleteAllCoverMeshes(data.outputFolder, protectedGuids);
                return;
            }
            if (cache.coverMaterial == null)
            {
                cache.coverMaterial = new Material(Shader.Find(ShaderName)) { enableInstancing = true };
                AssetDatabase.CreateAsset(cache.coverMaterial, data.outputFolder + "/Ground Cover.mat");
            }
            Sync(data.material, cache.coverMaterial);
            if (container == null)
            {
                container = new GameObject(RootName).transform; container.SetParent(root.transform, false);
                dirty = null;
            }
            var index = MeadowPlantIndex.Get(data);
            int grouping = Mathf.Clamp(Mathf.FloorToInt(32 / data.settings.chunkSize), 1, 4);
            var allowed = CoverCells(Expand(index.cells.Keys), grouping);
            var update = dirty == null ? allowed : CoverCells(Expand(dirty), grouping);
            for (int i = container.childCount - 1; i >= 0; i--)
            {
                Transform child = container.GetChild(i);
                string[] key = child.name.Split('_');
                if (key.Length != 2 || !int.TryParse(key[0], out int x) || !int.TryParse(key[1], out int z)
                    || !allowed.Contains(new Vector2Int(x, z)))
                {
                    if (!unknownFormatDirty) DeleteCoverMesh(data.outputFolder, child.name, protectedGuids);
                    Object.DestroyImmediate(child.gameObject);
                }
            }
            Physics.SyncTransforms();
            foreach (Vector2Int cell in update)
            {
                if (!allowed.Contains(cell)) continue;
                Mesh mesh = Generate(data, index, surface, cell, data.settings.chunkSize * grouping);
                string name = cell.x + "_" + cell.y;
                Transform child = container.Find(name);
                if (mesh == null)
                {
                    if (child != null) Object.DestroyImmediate(child.gameObject);
                    if (!unknownFormatDirty) DeleteCoverMesh(data.outputFolder, name, protectedGuids);
                    continue;
                }
                string path = data.outputFolder + "/Cover-" + name + ".asset";
                Mesh saved = AssetDatabase.LoadAssetAtPath<Mesh>(path);
                if (saved == null) { saved = mesh; AssetDatabase.CreateAsset(saved, path); }
                else
                {
                    // Mesh setters invalidate live GPU buffers; CopySerialized can leave old geometry visible until reload.
                    saved.Clear(); saved.vertices = mesh.vertices; saved.normals = mesh.normals;
                    saved.colors = mesh.colors; saved.triangles = mesh.triangles; saved.bounds = mesh.bounds;
                    Object.DestroyImmediate(mesh); EditorUtility.SetDirty(saved);
                }
                if (child == null) { child = new GameObject(name).transform; child.SetParent(container, false); }
                var filter = child.GetComponent<MeshFilter>();
                if (filter == null) filter = child.gameObject.AddComponent<MeshFilter>();
                filter.sharedMesh = saved;
                var renderer = child.GetComponent<MeshRenderer>();
                if (renderer == null) renderer = child.gameObject.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = cache.coverMaterial;
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.lightProbeUsage = LightProbeUsage.BlendProbes;
                renderer.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
            }
        }

        private static void DeleteCoverMesh(string outputFolder, string cellName, HashSet<string> protectedGuids = null)
        {
            if (string.IsNullOrEmpty(outputFolder) || string.IsNullOrEmpty(cellName)) return;
            string path = outputFolder.TrimEnd('/') + "/Cover-" + cellName + ".asset";
            if (protectedGuids != null && protectedGuids.Count > 0)
            {
                string guid = AssetDatabase.AssetPathToGUID(path);
                if (!string.IsNullOrEmpty(guid) && protectedGuids.Contains(guid)) return;
            }
            if (AssetDatabase.LoadAssetAtPath<Mesh>(path) != null) AssetDatabase.DeleteAsset(path);
        }

        private static void DeleteAllCoverMeshes(string outputFolder, HashSet<string> protectedGuids = null)
        {
            if (string.IsNullOrEmpty(outputFolder) || !AssetDatabase.IsValidFolder(outputFolder)) return;
            string expectedFolder = outputFolder.TrimEnd('/');
            foreach (string guid in AssetDatabase.FindAssets("t:Mesh", new[] { expectedFolder }))
            {
                if (protectedGuids != null && protectedGuids.Contains(guid)) continue;
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (string.IsNullOrEmpty(path)) continue;
                int slash = path.LastIndexOf('/');
                string folder = slash > 0 ? path.Substring(0, slash) : "";
                if (!string.Equals(folder, expectedFolder, StringComparison.OrdinalIgnoreCase)) continue;
                string file = slash >= 0 ? path.Substring(slash + 1) : path;
                if (file.StartsWith("Cover-", StringComparison.Ordinal)) AssetDatabase.DeleteAsset(path);
            }
        }

        private static HashSet<Vector2Int> Expand(IEnumerable<Vector2Int> source)
        {
            var result = new HashSet<Vector2Int>();
            foreach (var p in source) for (int z = -1; z <= 1; z++) for (int x = -1; x <= 1; x++) result.Add(p + new Vector2Int(x, z));
            return result;
        }

        private static HashSet<Vector2Int> CoverCells(IEnumerable<Vector2Int> source, int grouping)
        {
            var result = new HashSet<Vector2Int>();
            foreach (var p in source) result.Add(new Vector2Int(Mathf.FloorToInt(p.x / (float)grouping), Mathf.FloorToInt(p.y / (float)grouping)));
            return result;
        }

        public static Mesh Generate(MeadowPaintData data, MeadowPlantIndex index, Collider surface, Vector2Int cell, float sizeOverride = 0)
        {
            float size = sizeOverride > 0 ? sizeOverride : data.settings.chunkSize;
            int steps = Mathf.Clamp(Mathf.CeilToInt(size), 2, 64), row = steps + 1;
            float step = size / steps, radius = Mathf.Max(1.1f, step * 1.15f);
            Vector2 origin = new Vector2(cell.x * size, cell.y * size);
            var candidates = index.Query(new Rect(origin.x - radius, origin.y - radius, size + radius * 2, size + radius * 2));
            if (candidates.Count == 0) return null;
            var vertices = new Vector3[row * row]; var normals = new Vector3[vertices.Length];
            var colors = new Color[vertices.Length]; var weights = new float[vertices.Length]; var hits = new bool[vertices.Length];
            for (int z = 0; z <= steps; z++) for (int x = 0; x <= steps; x++)
            {
                int i = z * row + x;
                var ray = new Ray(new Vector3(origin.x + x * step, surface.bounds.max.y + 10, origin.y + z * step), Vector3.down);
                if (!surface.Raycast(ray, out var hit, surface.bounds.size.y + 30)) continue;
                hits[i] = true; vertices[i] = hit.point + Vector3.up * 0.06f; normals[i] = hit.normal;
            }
            foreach (int id in candidates)
            {
                Vector3 p = data.tufts[id].position;
                int x0 = Mathf.Max(0, Mathf.CeilToInt((p.x - radius - origin.x) / step));
                int x1 = Mathf.Min(steps, Mathf.FloorToInt((p.x + radius - origin.x) / step));
                int z0 = Mathf.Max(0, Mathf.CeilToInt((p.z - radius - origin.y) / step));
                int z1 = Mathf.Min(steps, Mathf.FloorToInt((p.z + radius - origin.y) / step));
                for (int z = z0; z <= z1; z++) for (int x = x0; x <= x1; x++)
                {
                    int i = z * row + x;
                    if (!hits[i] || Mathf.Abs(vertices[i].y - p.y) > radius * 2) continue;
                    float dx = vertices[i].x - p.x, dz = vertices[i].z - p.z;
                    float weight = Mathf.Max(0, 1 - (dx * dx + dz * dz) / (radius * radius));
                    weights[i] += weight * weight;
                }
            }
            for (int i = 0; i < colors.Length; i++) colors[i] = new Color(1, 1, 1, 1 - Mathf.Exp(-weights[i] * 0.35f));
            var triangles = new List<int>();
            for (int z = 0; z < steps; z++) for (int x = 0; x < steps; x++)
            {
                int a = z * row + x, b = a + 1, c = a + row, d = c + 1;
                var ray = new Ray(new Vector3(origin.x + (x + 0.5f) * step, surface.bounds.max.y + 10, origin.y + (z + 0.5f) * step), Vector3.down);
                if (!surface.Raycast(ray, out var center, surface.bounds.size.y + 30)) continue;
                float middle = center.point.y + 0.06f;
                if (Mathf.Abs((vertices[a].y + vertices[d].y) * 0.5f - middle) < Mathf.Abs((vertices[b].y + vertices[c].y) * 0.5f - middle))
                { Add(a, c, d); Add(a, d, b); }
                else { Add(a, c, b); Add(b, c, d); }
            }
            if (triangles.Count == 0) return null;
            var mesh = new Mesh { name = "Painted Ground Cover" };
            mesh.vertices = vertices; mesh.normals = normals; mesh.colors = colors; mesh.SetTriangles(triangles, 0); mesh.RecalculateBounds();
            return mesh;
            void Add(int a, int b, int c)
            {
                if (hits[a] && hits[b] && hits[c] && weights[a] + weights[b] + weights[c] > 0.005f) triangles.AddRange(new[] { a, b, c });
            }
        }
    }
}
