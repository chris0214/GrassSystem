using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace MeadowGrass.Editor
{
    public static class MeadowProceduralBuilder
    {
        public const string ShaderName = "Meadow/Procedural Grass (BIRP)";
        public const int AtlasWidth = 1024;
        public const int TexelsPerTuft = 3;
        public const int RendererVersion = 2;

        public static bool IsProcedural(MeadowPaintData data) => data != null && data.material != null
            && data.material.shader != null && data.material.shader.name == ShaderName;

        public static MeadowProceduralCache Cache(MeadowPaintData data) =>
            data == null || string.IsNullOrEmpty(data.outputFolder)
                ? null
                : AssetDatabase.LoadAssetAtPath<MeadowProceduralCache>(data.outputFolder + "/Atlas Cache.asset");

        public static string GeometrySignature(MeadowPaintSettings settings)
        {
            var copy = JsonUtility.FromJson<MeadowPaintSettings>(JsonUtility.ToJson(settings));
            copy.tuftsPerSquareMeter = 0; copy.maximumSlope = 0; copy.maximumTufts = 0;
            return JsonUtility.ToJson(copy);
        }

        public static MeadowPaintBuilder.Statistics Rebuild(MeadowPaintData data, HashSet<Vector2Int> dirty = null,
            bool recordUndo = true, bool updateGroundCover = true)
        {
            MeadowPaintBuilder.Validate(data);
            if (!IsProcedural(data)) throw new InvalidOperationException("需要程序化草地材质。");
            if (!Finite(data.settings.clumpSize) || data.settings.clumpSize < 0.25f)
                throw new InvalidOperationException("生长区域尺度至少为 0.25 米。");
            foreach (float value in new[] { data.settings.chunkSize, data.settings.height.x, data.settings.height.y,
                data.settings.width.x, data.settings.width.y, data.settings.tuftRadius, data.settings.alignment,
                data.settings.middleDensity, data.settings.farDensity, data.settings.tuftsPerSquareMeter })
                if (!Finite(value)) throw new InvalidOperationException("草地参数必须是有限数值。");
            if (data.settings.tuftRadius < 0 || data.settings.alignment < 0 || data.settings.alignment > 1)
                throw new InvalidOperationException("草簇半径不能为负，贴坡程度必须在 0 到 1 之间。");
            GameObject root = MeadowPaintBuilder.FindRoot(data);
            if (root != null && (root.transform.position != Vector3.zero || root.transform.rotation != Quaternion.identity
                || root.transform.lossyScale != Vector3.one))
                throw new InvalidOperationException("草地以世界坐标种植；请保持草地根物体的位置、旋转为零，缩放为一。");
            MeadowProceduralCache cache = Cache(data);
            string settingsJson = GeometrySignature(data.settings);
            bool compactPlumes = data.settings.plumes && data.settings.compactPlumes;
            float plumeDensity = data.material.GetFloat("_PlumeDensity");
            if (!Finite(plumeDensity) || plumeDensity < 0 || plumeDensity > 1)
                throw new InvalidOperationException("带穗草簇比例必须在 0 到 1 之间。");
            if (data.settings.shadowSegments < 1 || data.settings.shadowSegments > 2)
                throw new InvalidOperationException("简化投影分段必须在 1 到 2 之间。");
            bool full = dirty == null || cache == null || root == null || cache.settingsJson != settingsJson
                || cache.rendererVersion != RendererVersion
                || (compactPlumes && cache.bakedPlumeDensity != plumeDensity);
            if (full) MeadowPlantIndex.Invalidate(data);
            var index = MeadowPlantIndex.Get(data);
            var groups = new Dictionary<Vector2Int, List<MeadowTuft>>();
            foreach (var pair in index.cells)
            {
                List<MeadowTuft> list = full || dirty.Contains(pair.Key) ? index.ReadCell(pair.Key) : null;
                if (list != null) foreach (MeadowTuft tuft in list)
                    if (!Finite(tuft.position.x) || !Finite(tuft.position.y) || !Finite(tuft.position.z)
                        || !Finite(tuft.scale) || tuft.scale <= 0 || tuft.scale > 4
                        || !Finite(tuft.normal.sqrMagnitude) || tuft.normal.sqrMagnitude < 0.1f || !Finite(tuft.yaw))
                        throw new InvalidOperationException("种植数据包含无效位置、法线或高度。");
                groups.Add(pair.Key, list);
            }
            int minX = groups.Count == 0 ? 0 : groups.Keys.Min(p => p.x);
            int minZ = groups.Count == 0 ? 0 : groups.Keys.Min(p => p.y);
            long gridWidth = groups.Count == 0 ? 1 : (long)groups.Keys.Max(p => p.x) - minX + 1;
            long gridHeight = groups.Count == 0 ? 1 : (long)groups.Keys.Max(p => p.y) - minZ + 1;
            int textureLimit = Mathf.Min(8192, SystemInfo.maxTextureSize);
            if (gridWidth > textureLimit || gridHeight > textureLimit || gridWidth * gridHeight > 4194304)
                throw new InvalidOperationException("种植范围过于分散，请分成多份草地数据。");

            MeadowGrassBuilder.EnsureFolder(data.outputFolder);
            Texture boundData = data.material.GetTexture("_GrassData");
            if (boundData != null && AssetDatabase.Contains(boundData) && (cache == null || boundData != cache.roots))
            {
                // A material carries one atlas binding. Keep independently painted sets independent.
                if (recordUndo) Undo.RecordObject(data, "创建独立草地材质");
                Material independent = null;
                if (cache != null)
                    foreach (string guid in AssetDatabase.FindAssets("t:Material", new[] { data.outputFolder }))
                    {
                        var candidate = AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(guid));
                        if (candidate != null && candidate.shader == data.material.shader
                            && candidate.GetTexture("_GrassData") == cache.roots) { independent = candidate; break; }
                    }
                if (independent != null) independent.CopyPropertiesFromMaterial(data.material);
                else
                {
                    independent = new Material(data.material);
                    AssetDatabase.CreateAsset(independent, AssetDatabase.GenerateUniqueAssetPath(data.outputFolder + "/Grass.mat"));
                }
                data.material = independent;
            }
            if (cache == null)
            {
                cache = ScriptableObject.CreateInstance<MeadowProceduralCache>();
                AssetDatabase.CreateAsset(cache, data.outputFolder + "/Atlas Cache.asset");
            }
            // Plan allocations before replacing any renderer. Existing cells keep their addresses while painting.
            var records = new List<MeadowProceduralCache.CellRecord>(groups.Count);
            var old = new Dictionary<Vector2Int, MeadowProceduralCache.CellRecord>(cache.cells.Count);
            foreach (var cellRecord in cache.cells) old[cellRecord.cell] = cellRecord;
            var sortedCells = new List<KeyValuePair<Vector2Int, List<MeadowTuft>>>(groups);
            sortedCells.Sort((a, b) =>
            {
                int cmp = a.Key.y.CompareTo(b.Key.y);
                return cmp != 0 ? cmp : a.Key.x.CompareTo(b.Key.x);
            });
            int allocated = full ? 0 : cache.allocated;
            foreach (var pair in sortedCells)
            {
                old.TryGetValue(pair.Key, out var previous);
                int count = index.cells[pair.Key].Count;
                if (pair.Value == null && previous == null) groups[pair.Key] = index.ReadCell(pair.Key);
                var tufts = groups[pair.Key];
                int capacity = Mathf.NextPowerOfTwo(Mathf.Max(16, count));
                if (capacity > 8192) throw new InvalidOperationException("单区块超过 8192 簇，请减小分块边长。");
                bool reuse = !full && previous != null && previous.capacity >= count;
                var record = new MeadowProceduralCache.CellRecord
                {
                    cell = pair.Key, offset = reuse ? previous.offset : allocated,
                    capacity = reuse ? previous.capacity : capacity, count = count,
                    plumeCount = !compactPlumes ? 0 : tufts == null ? previous.plumeCount
                        : tufts.Count(t => SelectPlume(t.seed, plumeDensity)),
                    minimum = tufts == null ? previous.minimum : tufts.Min(t => t.position.y),
                    maximum = tufts == null ? previous.maximum : tufts.Max(t => t.position.y)
                };
                if (!reuse) allocated = checked(allocated + capacity);
                records.Add(record);
            }
            int rawRows = Mathf.Max(1, Mathf.CeilToInt((long)allocated * TexelsPerTuft / (float)AtlasWidth));
            if (rawRows > textureLimit)
                throw new InvalidOperationException("草地数据纹理已满。可重新生成以整理空间，或分成多份数据。");
            int atlasHeight = rawRows <= 64 ? Mathf.NextPowerOfTwo(rawRows)
                : Mathf.Min(textureLimit, ((rawRows + 63) / 64) * 64);
            cache.roots = EnsureTexture(cache.roots, AtlasWidth, atlasHeight, data.outputFolder + "/Grass Data.asset", !full);
            cache.lookup = EnsureTexture(cache.lookup, (int)gridWidth, (int)gridHeight, data.outputFolder + "/Cell Lookup.asset", false);
            Color[] lookup = new Color[gridWidth * gridHeight];
            foreach (var record in records)
            {
                lookup[(record.cell.y - minZ) * gridWidth + record.cell.x - minX] =
                    new Color(record.offset + 1, record.count, record.minimum, compactPlumes ? record.plumeCount : 1);
                if (full || dirty.Contains(record.cell) || !old.ContainsKey(record.cell))
                {
                    List<MeadowTuft> tufts = groups[record.cell];
                    // Keep per-tuft variation independent of list order and atlas address.
                    Color[] pixels = new Color[record.capacity * TexelsPerTuft];
                    Vector3 origin = Origin(record, data.settings.chunkSize);
                    for (int i = 0; i < tufts.Count; i++)
                    {
                        MeadowTuft t = tufts[i];
                        Vector3 local = t.position - origin;
                        Vector2 normal = EncodeNormal(t.normal.normalized);
                        pixels[i * 3] = new Color(local.x, local.y, local.z, t.scale);
                        pixels[i * 3 + 1] = new Color(normal.x, normal.y, t.yaw * Mathf.Deg2Rad,
                            Hash((uint)t.seed));
                        pixels[i * 3 + 2] = Cluster(t.position, data.settings.clumpSize, data.settings.seed);
                    }
                    if (compactPlumes)
                    {
                        // The spare clump channel maps compact flower slots to unchanged tuft addresses.
                        for (int i = 0; i < tufts.Count; i++) pixels[i * 3 + 2].a = 0;
                        int flower = 0;
                        for (int i = 0; i < tufts.Count; i++)
                            if (SelectPlume(tufts[i].seed, plumeDensity)) pixels[(flower++ * 3) + 2].a = i + 1;
                    }
                    WritePixels(cache.roots, record.offset * TexelsPerTuft, pixels);
                }
            }
            cache.roots.Apply(false, false);
            cache.lookup.SetPixels(lookup);
            cache.lookup.Apply(false, false);
            cache.cells = records;
            cache.allocated = allocated;
            cache.settingsJson = settingsJson;
            cache.bakedPlumeDensity = compactPlumes ? plumeDensity : -1;
            if (full || cache.wind == null || cache.windMaterial == null) EnsureWind(data, cache);
            else SyncWind(data.material);
            Material material = data.material;
            material.SetTexture("_GrassData", cache.roots);
            material.SetTexture("_CellLookup", cache.lookup);
            material.SetVector("_GridSpec", new Vector4(minX, minZ, gridWidth, gridHeight));
            material.SetFloat("_CellSize", data.settings.chunkSize);
            material.SetVector("_BladeSize", new Vector4(data.settings.height.x, data.settings.height.y,
                data.settings.width.x, data.settings.width.y));
            material.SetVector("_Population", new Vector4(data.settings.bladesPerTuft, data.settings.tuftRadius,
                data.settings.middleDensity, data.settings.farDensity));
            material.SetFloat("_Coverage", data.settings.coverageCompensation);
            material.SetFloat("_SlopeAlignment", data.settings.alignment);
            if (material.HasProperty("_MeadowPlumesActive"))
                material.SetFloat("_MeadowPlumesActive", data.settings.plumes ? 1f : 0f);
            if (material.HasProperty("_MeadowPlumeStyle"))
                material.SetFloat("_MeadowPlumeStyle", Mathf.Clamp(data.settings.plumeStyle, 0, 5));
            if (material.HasProperty("_NestedLodThinning"))
                material.SetFloat("_NestedLodThinning", data.settings.reduceDistantBlades ? 1f : 0f);
            material.enableInstancing = true;
            MeadowGrassShaderGUI.ValidateMaterialSettings(material);
            if (root == null)
            {
                // Rebuilt from paint data, including during Undo; never add a new history entry here.
                root = new GameObject(data.rootName);
            }
            for (int i = root.transform.childCount - 1; i >= 0; i--)
            {
                Transform child = root.transform.GetChild(i);
                if (child.name == MeadowGroundCover.RootName) continue;
                if (!groups.ContainsKey(ParseCell(child.name))) Object.DestroyImmediate(child.gameObject);
            }
            foreach (var record in records)
                if (full || dirty.Contains(record.cell) || !old.ContainsKey(record.cell) || IsCellMissingOrBroken(root, record))
                    BuildCell(data, root, record);
            if (updateGroundCover || full)
                MeadowGroundCover.Rebuild(data, cache, root, full ? null : dirty);
            if (full) CleanupUnusedMeshes(data, root);
            cache.rendererVersion = RendererVersion;
            EditorUtility.SetDirty(cache);
            EditorUtility.SetDirty(cache.roots);
            EditorUtility.SetDirty(cache.lookup);
            EditorUtility.SetDirty(material);
            EditorUtility.SetDirty(data);
            EditorSceneManager.MarkSceneDirty(root.scene);
            // Flush any pending ShaderGUIUtility.ValidateMaterial callback while Rebuild's validated state is current.
            material.GetFloat("_MeadowAlphaToMask");
            var _ = material.shaderKeywords;
            return GetStatistics(data);
        }

        internal static HashSet<string> CollectSavedSceneReferencedGuids(GameObject root, MeadowPaintData data, out bool unknownFormatDirty)
        {
            unknownFormatDirty = false;
            var guids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            bool sceneDirty = root != null && root.scene.IsValid() && root.scene.isDirty;
            string scenePath = root != null && root.scene.IsValid() && !string.IsNullOrEmpty(root.scene.path)
                ? root.scene.path
                : (data != null ? data.scenePath : null);
            if (string.IsNullOrEmpty(scenePath) || !File.Exists(scenePath)) return guids;
            try
            {
                string text = File.ReadAllText(scenePath);
                if (!text.StartsWith("%YAML", StringComparison.Ordinal))
                {
                    unknownFormatDirty = true;
                    return guids;
                }
                const string marker = "guid: ";
                int idx = 0;
                while ((idx = text.IndexOf(marker, idx, StringComparison.Ordinal)) >= 0)
                {
                    idx += marker.Length;
                    if (idx + 32 <= text.Length)
                    {
                        bool hex = true;
                        for (int k = 0; k < 32; k++)
                        {
                            char c = text[idx + k];
                            if (!((c >= '0' && c <= '9') || (c >= 'a' && c <= 'f') || (c >= 'A' && c <= 'F')))
                            { hex = false; break; }
                        }
                        if (hex)
                        {
                            guids.Add(text.Substring(idx, 32));
                            idx += 32;
                        }
                    }
                }
            }
            catch (Exception)
            {
                if (sceneDirty) unknownFormatDirty = true;
            }
            return guids;
        }

        internal static void CleanupUnusedMeshes(MeadowPaintData data, GameObject root, bool skipDiskProtection = false)
        {
            if (data == null || string.IsNullOrEmpty(data.outputFolder) || !AssetDatabase.IsValidFolder(data.outputFolder)) return;
            var referenced = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (root != null)
            {
                foreach (MeshFilter filter in root.GetComponentsInChildren<MeshFilter>(true))
                {
                    if (filter.sharedMesh == null) continue;
                    string path = AssetDatabase.GetAssetPath(filter.sharedMesh);
                    if (!string.IsNullOrEmpty(path)) referenced.Add(path);
                }
            }
            HashSet<string> savedSceneGuids = null;
            if (!skipDiskProtection)
            {
                savedSceneGuids = CollectSavedSceneReferencedGuids(root, data, out bool unknownFormatDirty);
                if (unknownFormatDirty) return;
            }
            string expectedFolder = data.outputFolder.TrimEnd('/');
            foreach (string guid in AssetDatabase.FindAssets("t:Mesh", new[] { expectedFolder }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (string.IsNullOrEmpty(path) || referenced.Contains(path)) continue;
                if (savedSceneGuids != null && savedSceneGuids.Contains(guid)) continue;
                int slash = path.LastIndexOf('/');
                string folder = slash > 0 ? path.Substring(0, slash) : "";
                if (!string.Equals(folder, expectedFolder, StringComparison.OrdinalIgnoreCase)) continue;
                string file = slash >= 0 ? path.Substring(slash + 1) : path;
                if (file.StartsWith("Template-", StringComparison.Ordinal) || file.StartsWith("Cover-", StringComparison.Ordinal))
                    AssetDatabase.DeleteAsset(path);
            }
        }

        internal static bool MatchesScenePathFast(string assetPath, string scenePath)
        {
            if (string.IsNullOrEmpty(assetPath) || string.IsNullOrEmpty(scenePath)) return false;
            try
            {
                if (!File.Exists(assetPath)) return false;
                using (var reader = new StreamReader(assetPath))
                {
                    string firstLine = reader.ReadLine();
                    if (firstLine == null || !firstLine.StartsWith("%YAML", StringComparison.Ordinal))
                        return true; // Binary asset: fall back to AssetDatabase.LoadAssetAtPath check.
                    for (int i = 0; i < 40; i++)
                    {
                        string line = reader.ReadLine();
                        if (line == null) break;
                        int idx = line.IndexOf("scenePath:", StringComparison.Ordinal);
                        if (idx >= 0)
                        {
                            string value = line.Substring(idx + "scenePath:".Length).Trim().Trim('\'', '"');
                            return string.Equals(value, scenePath, StringComparison.OrdinalIgnoreCase);
                        }
                        if (line.TrimStart().StartsWith("tufts:", StringComparison.Ordinal)) break;
                    }
                }
                return false;
            }
            catch (Exception)
            {
                return true;
            }
        }

        public static void PruneUnusedMeshesForScene(Scene scene)
        {
            if (!scene.IsValid() || !scene.isLoaded || string.IsNullOrEmpty(scene.path)) return;
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            foreach (string guid in AssetDatabase.FindAssets("t:MeadowPaintData"))
            {
                string assetPath = AssetDatabase.GUIDToAssetPath(guid);
                if (!MatchesScenePathFast(assetPath, scene.path)) continue;
                var data = AssetDatabase.LoadAssetAtPath<MeadowPaintData>(assetPath);
                if (data == null || !IsProcedural(data) || !string.Equals(data.scenePath, scene.path, StringComparison.OrdinalIgnoreCase))
                    continue;
                GameObject root = FindRootInScene(scene, data.rootName);
                if (root == null) continue;
                CleanupUnusedMeshes(data, root, skipDiskProtection: true);
            }
        }

        public static string ExpectedTemplateKey(MeadowPaintData data, MeadowProceduralCache.CellRecord record,
            int segments, int blades, int lodLevel = 0)
        {
            MeadowPaintSettings s = data.settings;
            int capacity = DrawCapacity(record.count);
            bool compact = s.plumes && s.compactPlumes;
            int flowers = compact ? (record.plumeCount == 0 ? 0 : DrawCapacity(record.plumeCount)) : capacity;
            int style = s.plumes ? Mathf.Clamp(s.plumeStyle, 0, 5) : 0;
            string styleTag = style == 0 ? "" : $"-Crown{style}L{Mathf.Clamp(lodLevel, 0, 2)}";
            return $"Template-{capacity}-{blades}-{segments}"
                + (s.plumes ? (compact ? "-PackedPlumes-" + flowers : "-Plumes") + styleTag : "");
        }

        public static bool NeedsSceneSync(MeadowPaintData data, out string reason)
        {
            return NeedsSceneSync(data, SceneManager.GetActiveScene(), out reason);
        }

        public static bool NeedsSceneSync(MeadowPaintData data, Scene scene, out string reason)
        {
            reason = null;
            if (data == null || !IsProcedural(data) || !scene.IsValid() || !scene.isLoaded) return false;
            GameObject root = FindRootInScene(scene, data.rootName);
            int tuftCount = data.tufts != null ? data.tufts.Count : 0;
            MeadowProceduralCache cache = Cache(data);
            if (tuftCount == 0)
            {
                if (root != null)
                {
                    for (int i = 0; i < root.transform.childCount; i++)
                    {
                        Transform c = root.transform.GetChild(i);
                        if (c.name == MeadowGroundCover.RootName)
                        {
                            if (c.childCount > 0) { reason = "草地数据已清空，但场景残留远景地表网格"; return true; }
                        }
                        else { reason = "草地数据已清空，但场景残留草地区块"; return true; }
                    }
                }
                return false;
            }
            if (root == null) { reason = "场景中缺少草地根物体"; return true; }
            if (cache == null || cache.roots == null || cache.lookup == null || cache.cells == null || cache.cells.Count == 0)
            { reason = "缺少程序化草地图集缓存"; return true; }
            if (cache.rendererVersion != RendererVersion)
            { reason = "草地渲染缓存版本不一致"; return true; }
            if (data.material.GetTexture("_GrassData") != cache.roots || data.material.GetTexture("_CellLookup") != cache.lookup)
            { reason = "材质未绑定最新草地图集纹理"; return true; }
            bool compactPlumes = data.settings.plumes && data.settings.compactPlumes;
            float plumeDensity = data.material.HasProperty("_PlumeDensity") ? data.material.GetFloat("_PlumeDensity") : 0f;
            if (compactPlumes && !Mathf.Approximately(cache.bakedPlumeDensity, plumeDensity))
            { reason = "压缩草穗比例与缓存不一致"; return true; }

            int cachedTufts = 0;
            int minX = int.MaxValue, minZ = int.MaxValue, maxX = int.MinValue, maxZ = int.MinValue;
            var expectedCells = new Dictionary<string, MeadowProceduralCache.CellRecord>(cache.cells.Count);
            foreach (var rec in cache.cells)
            {
                cachedTufts += rec.count;
                if (rec.cell.x < minX) minX = rec.cell.x;
                if (rec.cell.y < minZ) minZ = rec.cell.y;
                if (rec.cell.x > maxX) maxX = rec.cell.x;
                if (rec.cell.y > maxZ) maxZ = rec.cell.y;
                expectedCells[rec.cell.x + "_" + rec.cell.y] = rec;
            }
            if (cachedTufts != tuftCount)
            { reason = $"缓存草簇数（{cachedTufts:N0}）与种植数据（{tuftCount:N0}）不一致"; return true; }
            int gridW = maxX - minX + 1;
            int gridH = maxZ - minZ + 1;
            if (cache.lookup.width != gridW || cache.lookup.height != gridH)
            { reason = $"CellLookup 纹理尺寸（{cache.lookup.width}x{cache.lookup.height}）与区块网格（{gridW}x{gridH}）不一致"; return true; }
            Vector4 expectedGridSpec = new Vector4(minX, minZ, gridW, gridH);
            if (data.material.HasProperty("_GridSpec") && (data.material.GetVector("_GridSpec") - expectedGridSpec).sqrMagnitude > 1e-4f)
            { reason = "材质 _GridSpec 网格坐标与最新区块缓存不一致"; return true; }
            if (data.material.HasProperty("_CellSize") && !Mathf.Approximately(data.material.GetFloat("_CellSize"), data.settings.chunkSize))
            { reason = "材质区块边长 _CellSize 与配置不一致"; return true; }
            float expectedStyle = data.settings.plumes ? Mathf.Clamp(data.settings.plumeStyle, 0, 5) : 0f;
            if (data.material.HasProperty("_MeadowPlumeStyle") && !Mathf.Approximately(data.material.GetFloat("_MeadowPlumeStyle"), expectedStyle))
            { reason = "材质草穗造型参数与配置不一致"; return true; }
            float expectedThin = data.settings.reduceDistantBlades ? 1f : 0f;
            if (data.material.HasProperty("_NestedLodThinning") && !Mathf.Approximately(data.material.GetFloat("_NestedLodThinning"), expectedThin))
            { reason = "材质中远景减叶参数与配置不一致"; return true; }

            int missingMeshes = 0;
            foreach (MeshFilter mf in root.GetComponentsInChildren<MeshFilter>(true))
                if (mf.sharedMesh == null) missingMeshes++;
            if (missingMeshes > 0)
            { reason = $"场景存在 {missingMeshes} 个丢失网格引用（Missing Mesh）"; return true; }

            MeadowPaintSettings s = data.settings;
            int nearSegments = Mathf.Max(2, s.segments);
            int midBlades = s.reduceDistantBlades ? Mathf.Max(1, Mathf.CeilToInt(s.bladesPerTuft * Mathf.Clamp(s.middleDensity, 0.25f, 1f))) : s.bladesPerTuft;
            int farBlades = s.reduceDistantBlades ? Mathf.Max(1, Mathf.CeilToInt(s.bladesPerTuft * Mathf.Clamp(s.farDensity, 0.15f, 1f))) : s.bladesPerTuft;
            int shadowBlades = s.reduceDistantBlades ? Mathf.Max(1, Mathf.CeilToInt(s.bladesPerTuft * 0.65f)) : s.bladesPerTuft;
            bool wantShadow = s.simplifyShadowGeometry && s.nearShadows;

            int sceneCells = 0;
            Transform coverContainer = null;
            for (int i = 0; i < root.transform.childCount; i++)
            {
                Transform child = root.transform.GetChild(i);
                if (child.name == MeadowGroundCover.RootName) { coverContainer = child; continue; }
                sceneCells++;
                if (!expectedCells.TryGetValue(child.name, out var rec))
                { reason = $"场景存在过期草地区块（{child.name}）"; return true; }
                Vector3 expectedOrigin = Origin(rec, s.chunkSize);
                if ((child.position - expectedOrigin).sqrMagnitude > 1e-4f)
                { reason = $"场景区块 {child.name} 高度坐标与最新缓存不一致"; return true; }
                if (!MatchesTemplate(child.Find("Near"), ExpectedTemplateKey(data, rec, nearSegments, s.bladesPerTuft, 0), data.material)
                    || !MatchesTemplate(child.Find("Middle"), ExpectedTemplateKey(data, rec, 2, midBlades, 1), data.material)
                    || !MatchesTemplate(child.Find("Far"), ExpectedTemplateKey(data, rec, 1, farBlades, 2), data.material))
                { reason = $"场景区块 {child.name} 网格容量、材质或草穗造型与最新配置不一致"; return true; }
                Transform shadowTr = child.Find("Shadows");
                if (wantShadow)
                {
                    if (!MatchesTemplate(shadowTr, ExpectedTemplateKey(data, rec, s.shadowSegments, shadowBlades, 2), data.material))
                    { reason = $"场景区块 {child.name} 投影网格与最新配置不一致"; return true; }
                }
                else if (shadowTr != null)
                { reason = $"场景区块 {child.name} 残留已关闭的简化投影网格"; return true; }
            }
            if (sceneCells != expectedCells.Count)
            { reason = $"场景区块数（{sceneCells}）与最新草地数据（{expectedCells.Count}）不一致"; return true; }

            if (cache.coverMaterial != null && !string.IsNullOrEmpty(data.outputFolder))
            {
                var coverCells = MeadowGroundCover.ExpectedCoverCellNames(cache, s.chunkSize);
                string folder = data.outputFolder.TrimEnd('/');
                int diskExisting = 0;
                int mountedExisting = 0;
                foreach (string coverName in coverCells)
                {
                    if (AssetDatabase.LoadAssetAtPath<Mesh>(folder + "/Cover-" + coverName + ".asset") == null) continue;
                    diskExisting++;
                    Transform child = coverContainer != null ? coverContainer.Find(coverName) : null;
                    if (child != null)
                    {
                        var mf = child.GetComponent<MeshFilter>();
                        if (mf != null && mf.sharedMesh != null) mountedExisting++;
                    }
                }
                if (diskExisting > 0 && mountedExisting != diskExisting)
                { reason = $"远景地表区块（{mountedExisting}/{diskExisting}）与最新草地范围不同步"; return true; }
                if (coverContainer != null)
                {
                    for (int i = 0; i < coverContainer.childCount; i++)
                        if (!coverCells.Contains(coverContainer.GetChild(i).name))
                        { reason = "远景地表存在过期区块"; return true; }
                }
            }
            return false;
        }

        public static bool SyncSceneFromCache(MeadowPaintData data, Scene scene, out string reason)
        {
            if (!NeedsSceneSync(data, scene, out reason)) return false;
            Scene previous = SceneManager.GetActiveScene();
            bool switched = previous != scene && scene.IsValid() && scene.isLoaded;
            try
            {
                if (switched) SceneManager.SetActiveScene(scene);
                GameObject root = FindRootInScene(scene, data.rootName);
                int tuftCount = data.tufts != null ? data.tufts.Count : 0;
                if (tuftCount == 0)
                {
                    if (root != null)
                    {
                        for (int i = root.transform.childCount - 1; i >= 0; i--)
                            Object.DestroyImmediate(root.transform.GetChild(i).gameObject);
                        EditorSceneManager.MarkSceneDirty(scene);
                    }
                    return true;
                }

                MeadowProceduralCache cache = Cache(data);
                int cachedTufts = 0;
                int minX = int.MaxValue, minZ = int.MaxValue, maxX = int.MinValue, maxZ = int.MinValue;
                if (cache != null && cache.cells != null)
                    foreach (var rec in cache.cells)
                    {
                        cachedTufts += rec.count;
                        if (rec.cell.x < minX) minX = rec.cell.x;
                        if (rec.cell.y < minZ) minZ = rec.cell.y;
                        if (rec.cell.x > maxX) maxX = rec.cell.x;
                        if (rec.cell.y > maxZ) maxZ = rec.cell.y;
                    }
                int gridW = cache != null && cache.cells != null && cache.cells.Count > 0 ? maxX - minX + 1 : 0;
                int gridH = cache != null && cache.cells != null && cache.cells.Count > 0 ? maxZ - minZ + 1 : 0;
                bool compactPlumes = data.settings.plumes && data.settings.compactPlumes;
                float plumeDensity = data.material != null && data.material.HasProperty("_PlumeDensity") ? data.material.GetFloat("_PlumeDensity") : 0f;
                bool canFastSync = cache != null && cache.roots != null && cache.lookup != null
                    && cache.rendererVersion == RendererVersion
                    && cache.cells != null && cache.cells.Count > 0
                    && cachedTufts == tuftCount
                    && cache.lookup.width == gridW && cache.lookup.height == gridH
                    && data.material.GetTexture("_GrassData") == cache.roots
                    && data.material.GetTexture("_CellLookup") == cache.lookup
                    && !(compactPlumes && !Mathf.Approximately(cache.bakedPlumeDensity, plumeDensity))
                    && (root == null || (root.transform.position == Vector3.zero && root.transform.rotation == Quaternion.identity && root.transform.lossyScale == Vector3.one));

                if (canFastSync)
                {
                    bool matDrifted = false;
                    Material mat = data.material;
                    Vector4 expectedGridSpec = new Vector4(minX, minZ, gridW, gridH);
                    if (mat.HasProperty("_GridSpec") && (mat.GetVector("_GridSpec") - expectedGridSpec).sqrMagnitude > 1e-4f)
                    { mat.SetVector("_GridSpec", expectedGridSpec); matDrifted = true; }
                    if (mat.HasProperty("_CellSize") && !Mathf.Approximately(mat.GetFloat("_CellSize"), data.settings.chunkSize))
                    { mat.SetFloat("_CellSize", data.settings.chunkSize); matDrifted = true; }
                    float expectedStyle = data.settings.plumes ? Mathf.Clamp(data.settings.plumeStyle, 0, 5) : 0f;
                    if (mat.HasProperty("_MeadowPlumeStyle") && !Mathf.Approximately(mat.GetFloat("_MeadowPlumeStyle"), expectedStyle))
                    { mat.SetFloat("_MeadowPlumeStyle", expectedStyle); matDrifted = true; }
                    float expectedThin = data.settings.reduceDistantBlades ? 1f : 0f;
                    if (mat.HasProperty("_NestedLodThinning") && !Mathf.Approximately(mat.GetFloat("_NestedLodThinning"), expectedThin))
                    { mat.SetFloat("_NestedLodThinning", expectedThin); matDrifted = true; }
                    if (matDrifted)
                    {
                        MeadowGrassShaderGUI.ValidateMaterialSettings(mat);
                        EditorUtility.SetDirty(mat);
                    }
                    if (root == null) root = new GameObject(data.rootName);
                    var validCells = new HashSet<Vector2Int>();
                    foreach (var rec in cache.cells) validCells.Add(rec.cell);
                    for (int i = root.transform.childCount - 1; i >= 0; i--)
                    {
                        Transform child = root.transform.GetChild(i);
                        if (child.name == MeadowGroundCover.RootName) continue;
                        if (!validCells.Contains(ParseCell(child.name))) Object.DestroyImmediate(child.gameObject);
                    }
                    foreach (var rec in cache.cells) BuildCell(data, root, rec);
                    MeadowGroundCover.SyncSceneFromDisk(data, cache, root);
                    EditorSceneManager.MarkSceneDirty(scene);
                }
                else
                {
                    Rebuild(data, null, recordUndo: false, updateGroundCover: true);
                }
                return true;
            }
            finally
            {
                if (switched && previous.IsValid() && previous.isLoaded) SceneManager.SetActiveScene(previous);
            }
        }

        public static int TryAutoHealScene(Scene scene)
        {
            if (!scene.IsValid() || !scene.isLoaded || string.IsNullOrEmpty(scene.path)) return 0;
            if (EditorApplication.isPlayingOrWillChangePlaymode) return 0;
            int healed = 0;
            foreach (string guid in AssetDatabase.FindAssets("t:MeadowPaintData"))
            {
                string assetPath = AssetDatabase.GUIDToAssetPath(guid);
                if (!MatchesScenePathFast(assetPath, scene.path)) continue;
                var data = AssetDatabase.LoadAssetAtPath<MeadowPaintData>(assetPath);
                if (data == null || !IsProcedural(data) || !string.Equals(data.scenePath, scene.path, StringComparison.OrdinalIgnoreCase))
                    continue;
                if (data.formatVersion < MeadowPaintData.CurrentFormat) continue;
                try
                {
                    if (SyncSceneFromCache(data, scene, out string reason))
                    {
                        healed++;
                        Debug.LogWarning($"[GrassTool] 检测到场景「{scene.name}」与草地缓存不同步（{reason}），已自动补全全部 {(data.tufts != null ? data.tufts.Count : 0):N0} 簇草地区块。请按 Ctrl+S 或点击底部「保存」以保存修复后的场景。", data);
                    }
                }
                catch (Exception e)
                {
                    Debug.LogError($"[GrassTool] 自动修复场景草地缓存失败：{e.Message}。可在 GrassTool 底部点击「更新」手动重建。", data);
                }
            }
            if (healed > 0) SceneView.RepaintAll();
            return healed;
        }

        [MenuItem("Tools/GrassTool/检查并修复当前场景草地缓存", false, 30)]
        public static void RepairActiveSceneFromMenu()
        {
            Scene scene = SceneManager.GetActiveScene();
            if (!scene.IsValid() || !scene.isLoaded || string.IsNullOrEmpty(scene.path))
            {
                EditorUtility.DisplayDialog("检查草地缓存", "请先打开一个已保存的 .unity 场景。", "好的");
                return;
            }
            int healed = TryAutoHealScene(scene);
            if (healed > 0)
            {
                EditorUtility.DisplayDialog("修复完成",
                    $"已根据最新的 Paint.asset / Atlas Cache 自动修复了 {healed} 份草地的场景区块与网格引用。\n\n请按 Ctrl+S 保存当前场景。",
                    "好的");
            }
            else
            {
                EditorUtility.DisplayDialog("检查完成", "当前场景中的所有草地区块与网格引用均正常同步，无需修复。", "好的");
            }
        }

        public static void HealSceneBatch()
        {
            try
            {
                string[] args = Environment.GetCommandLineArgs();
                string targetScene = null;
                string captureOut = null;
                for (int i = 0; i < args.Length - 1; i++)
                {
                    if (args[i] == "-meadowHealScene") targetScene = args[i + 1];
                    else if (args[i] == "-meadowHealCapture") captureOut = args[i + 1];
                }
                if (string.IsNullOrEmpty(targetScene))
                    throw new InvalidOperationException("Missing -meadowHealScene argument.");
                Scene scene = EditorSceneManager.OpenScene(targetScene, OpenSceneMode.Single);
                int healed = TryAutoHealScene(scene);
                int missingAfter = 0;
                int totalChunks = 0;
                int totalCover = 0;
                foreach (GameObject go in scene.GetRootGameObjects())
                {
                    if (go.transform.Find(MeadowGroundCover.RootName) != null || go.name.Contains("Meadow"))
                    {
                        foreach (MeshFilter mf in go.GetComponentsInChildren<MeshFilter>(true))
                            if (mf.sharedMesh == null) missingAfter++;
                        for (int i = 0; i < go.transform.childCount; i++)
                        {
                            Transform c = go.transform.GetChild(i);
                            if (c.name == MeadowGroundCover.RootName) totalCover += c.childCount;
                            else if (ParseCell(c.name).x != int.MinValue) totalChunks++;
                        }
                    }
                }
                if (healed > 0)
                {
                    AssetDatabase.SaveAssets();
                    if (!EditorSceneManager.SaveScene(scene))
                        throw new IOException("Failed to save healed scene: " + targetScene);
                }
                if (!string.IsNullOrEmpty(captureOut))
                {
                    Camera cam = Object.FindObjectOfType<Camera>();
                    if (cam != null)
                    {
                        int w = 1280, h = 720;
                        var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32);
                        var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
                        var prevRt = cam.targetTexture;
                        cam.targetTexture = rt;
                        cam.Render();
                        RenderTexture.active = rt;
                        tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
                        tex.Apply();
                        cam.targetTexture = prevRt;
                        RenderTexture.active = null;
                        Directory.CreateDirectory(Path.GetDirectoryName(captureOut));
                        File.WriteAllBytes(captureOut, tex.EncodeToPNG());
                        Object.DestroyImmediate(rt);
                        Object.DestroyImmediate(tex);
                    }
                }
                Debug.Log($"MEADOW_HEAL_SCENE_PASS healed={healed} chunks={totalChunks} cover={totalCover} missingAfter={missingAfter}");
                EditorApplication.Exit(missingAfter == 0 ? 0 : 1);
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                EditorApplication.Exit(1);
            }
        }

        private static GameObject FindRootInScene(Scene scene, string rootName)
        {
            if (!scene.IsValid() || !scene.isLoaded || string.IsNullOrEmpty(rootName)) return null;
            foreach (GameObject go in scene.GetRootGameObjects())
                if (go.name == rootName) return go;
            return null;
        }

        private static bool IsCellMissingOrBroken(GameObject root, MeadowProceduralCache.CellRecord record)
        {
            if (root == null) return true;
            Transform cell = root.transform.Find(record.cell.x + "_" + record.cell.y);
            if (cell == null) return true;
            foreach (MeshFilter mf in cell.GetComponentsInChildren<MeshFilter>(true))
                if (mf.sharedMesh == null) return true;
            return false;
        }

        private static bool MatchesTemplate(Transform child, string expectedKey, Material expectedMaterial)
        {
            if (child == null) return false;
            var filter = child.GetComponent<MeshFilter>();
            var renderer = child.GetComponent<MeshRenderer>();
            return filter != null && filter.sharedMesh != null
                && string.Equals(filter.sharedMesh.name, expectedKey, StringComparison.Ordinal)
                && (expectedMaterial == null || (renderer != null && renderer.sharedMaterial == expectedMaterial));
        }

        private static Texture2D EnsureTexture(Texture2D texture, int width, int height, string path, bool preserve)
        {
            if (texture == null)
            {
                texture = new Texture2D(width, height, TextureFormat.RGBAFloat, false, true);
                texture.name = System.IO.Path.GetFileNameWithoutExtension(path);
                AssetDatabase.CreateAsset(texture, path);
            }
            else if (texture.width != width || texture.height != height)
            {
                Color[] old = preserve ? texture.GetPixels() : null;
                texture.Reinitialize(width, height, TextureFormat.RGBAFloat, false);
                if (old != null) WritePixels(texture, 0, old);
            }
            texture.filterMode = FilterMode.Point;
            texture.wrapMode = TextureWrapMode.Clamp;
            return texture;
        }

        private static void WritePixels(Texture2D texture, int start, Color[] pixels)
        {
            var buffer = texture.GetPixelData<Color>(0);
            int count = Mathf.Min(pixels.Length, Mathf.Max(0, buffer.Length - start));
            for (int i = 0; i < count; i++) buffer[start + i] = pixels[i];
        }

        public static int DrawCapacity(int count) => count <= 128 ? Mathf.NextPowerOfTwo(Mathf.Max(16, count))
            : ((count + 127) / 128) * 128;

        private static void BuildCell(MeadowPaintData data, GameObject root, MeadowProceduralCache.CellRecord record)
        {
            MeadowPaintSettings s = data.settings;
            string cellName = record.cell.x + "_" + record.cell.y;
            Transform existing = root.transform.Find(cellName);
            var cell = existing == null ? new GameObject(cellName) : existing.gameObject;
            if (existing == null) cell.transform.SetParent(root.transform, false);
            cell.transform.position = Origin(record, s.chunkSize);
            var lods = new LOD[3];
            float cellSpan = Mathf.Max(0f, record.maximum - record.minimum);
            // Cover the supported height multiplier (3) and painted scale (4), including horizontal bends.
            float margin = s.height.y * 12 * (s.plumes ? 1.6f : 1) + s.tuftRadius + Mathf.Max(s.width.y * 3, s.plumes ? 3 : 0);
            var cellBounds = new Bounds(new Vector3(0, cellSpan * 0.5f, 0),
                new Vector3(s.chunkSize + margin * 2, cellSpan + margin * 2, s.chunkSize + margin * 2));
            var templateBounds = new Bounds(new Vector3(0, s.chunkSize * 0.5f, 0),
                new Vector3(s.chunkSize + margin * 2, s.chunkSize + margin * 2, s.chunkSize + margin * 2));
            Transform shadow = cell.transform.Find("Shadows");
            MeshRenderer shadowRenderer = null;
            if (s.simplifyShadowGeometry && s.nearShadows)
            {
                var go = shadow == null ? new GameObject("Shadows") : shadow.gameObject;
                if (shadow == null) go.transform.SetParent(cell.transform, false);
                var filter = go.GetComponent<MeshFilter>();
                if (filter == null) filter = go.AddComponent<MeshFilter>();
                int shadowBlades = s.reduceDistantBlades
                    ? Mathf.Max(1, Mathf.CeilToInt(s.bladesPerTuft * 0.65f))
                    : s.bladesPerTuft;
                filter.sharedMesh = CellTemplate(data, record, s.shadowSegments, shadowBlades, templateBounds, cellBounds, 2);
                shadowRenderer = go.GetComponent<MeshRenderer>();
                if (shadowRenderer == null) shadowRenderer = go.AddComponent<MeshRenderer>();
                shadowRenderer.sharedMaterial = data.material;
                shadowRenderer.localBounds = cellBounds;
                shadowRenderer.shadowCastingMode = ShadowCastingMode.ShadowsOnly;
                shadowRenderer.receiveShadows = false;
                shadowRenderer.lightProbeUsage = LightProbeUsage.Off;
                shadowRenderer.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
            }
            else if (shadow != null) Object.DestroyImmediate(shadow.gameObject);
            for (int level = 0; level < 3; level++)
            {
                int segments = level == 0 ? Mathf.Max(2, s.segments) : level == 1 ? 2 : 1;
                int levelBlades = s.bladesPerTuft;
                if (s.reduceDistantBlades && level == 1)
                    levelBlades = Mathf.Max(1, Mathf.CeilToInt(s.bladesPerTuft * Mathf.Clamp(s.middleDensity, 0.25f, 1f)));
                else if (s.reduceDistantBlades && level == 2)
                    levelBlades = Mathf.Max(1, Mathf.CeilToInt(s.bladesPerTuft * Mathf.Clamp(s.farDensity, 0.15f, 1f)));
                Mesh mesh = CellTemplate(data, record, segments, levelBlades, templateBounds, cellBounds, level);
                string levelName = new[] { "Near", "Middle", "Far" }[level];
                Transform existingLevel = cell.transform.Find(levelName);
                var go = existingLevel == null ? new GameObject(levelName) : existingLevel.gameObject;
                if (existingLevel == null) go.transform.SetParent(cell.transform, false);
                var filter = go.GetComponent<MeshFilter>();
                if (filter == null) filter = go.AddComponent<MeshFilter>();
                filter.sharedMesh = mesh;
                var renderer = go.GetComponent<MeshRenderer>();
                if (renderer == null) renderer = go.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = data.material;
                renderer.localBounds = cellBounds;
                renderer.shadowCastingMode = s.nearShadows && !s.simplifyShadowGeometry
                    ? ShadowCastingMode.TwoSided : ShadowCastingMode.Off;
                renderer.lightProbeUsage = LightProbeUsage.BlendProbes;
                renderer.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
                float threshold = level == 0 ? s.nearThreshold : level == 1 ? s.middleThreshold : s.cullThreshold;
                Renderer[] renderers = shadowRenderer != null
                    ? new Renderer[] { renderer, shadowRenderer } : new Renderer[] { renderer };
                lods[level] = new LOD(threshold, renderers) { fadeTransitionWidth = 0.2f };
            }
            var group = cell.GetComponent<LODGroup>();
            if (group == null) group = cell.AddComponent<LODGroup>();
            group.SetLODs(lods);
            group.fadeMode = LODFadeMode.CrossFade;
            group.animateCrossFading = false;
            group.localReferencePoint = new Vector3(0, cellSpan * 0.5f, 0);
            group.size = Mathf.Max(s.chunkSize, cellSpan + s.height.y);
        }

        private static Mesh CellTemplate(MeadowPaintData data, MeadowProceduralCache.CellRecord record,
            int segments, int blades, Bounds defaultBounds, Bounds cellBounds, int lodLevel = 0)
        {
            MeadowPaintSettings s = data.settings;
            int capacity = DrawCapacity(record.count);
            bool compact = s.plumes && s.compactPlumes;
            int flowers = compact ? (record.plumeCount == 0 ? 0 : DrawCapacity(record.plumeCount)) : capacity;
            int style = s.plumes ? Mathf.Clamp(s.plumeStyle, 0, 5) : 0;
            string key = ExpectedTemplateKey(data, record, segments, blades, lodLevel);
            string path = data.outputFolder + "/" + key + ".asset";
            Mesh mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (mesh == null)
            {
                mesh = Template(capacity, blades, segments, s.plumes, flowers, compact, style, lodLevel);
                mesh.name = key;
                Bounds combined = defaultBounds;
                combined.Encapsulate(cellBounds.min);
                combined.Encapsulate(cellBounds.max);
                mesh.bounds = combined;
                AssetDatabase.CreateAsset(mesh, path);
            }
            else
            {
                // MeshRenderer.localBounds is NOT serialized in .unity scenes or VRChat builds;
                // ensure the shared Template mesh bounds always encapsulate the steepest cell using it so steep slope chunks never frustum-cull.
                Bounds existing = mesh.bounds;
                if (!existing.Contains(cellBounds.min) || !existing.Contains(cellBounds.max))
                {
                    existing.Encapsulate(cellBounds.min);
                    existing.Encapsulate(cellBounds.max);
                    mesh.bounds = existing;
                    EditorUtility.SetDirty(mesh);
                }
            }
            return mesh;
        }

        public static bool SelectPlume(int seed, float density)
        {
            float value = Hash((uint)seed) * 37.17f;
            return density >= 0.0001f && value - Mathf.Floor(value) <= density;
        }

        public static Mesh Template(int capacity, int blades, int segments, bool plumes = false,
            int plumeCapacity = -1, bool compactPlumes = false, int plumeStyle = 0, int lodLevel = 0)
        {
            var positions = new List<Vector3>();
            var uvs = new List<Vector2>();
            var triangles = new List<int>();
            for (int tuft = 0; tuft < capacity; tuft++)
                for (int blade = 0; blade < blades; blade++)
                {
                    int start = positions.Count;
                    for (int row = 0; row < segments; row++)
                    {
                        float t = row / (float)segments;
                        Add(0, t); Add(1, t);
                        if (row == 0) continue;
                        int a = start + (row - 1) * 2;
                        triangles.AddRange(new[] { a, a + 1, a + 2, a + 2, a + 1, a + 3 });
                    }
                    int tip = positions.Count;
                    Add(0.5f, 1);
                    triangles.AddRange(new[] { tip - 2, tip - 1, tip });
                    void Add(float side, float t)
                    {
                        // POSITION is a compact address, not a baked world-space vertex.
                        positions.Add(new Vector3(tuft, blade, 0));
                        uvs.Add(new Vector2(side, t));
                    }
                }
            if (plumes)
            {
                int flowers = plumeCapacity < 0 ? capacity : Mathf.Clamp(plumeCapacity, 0, capacity);
                int clampedStyle = Mathf.Clamp(plumeStyle, 0, 5);
                int ribbonCount = clampedStyle == 0 ? 2
                    : clampedStyle == 1 ? (lodLevel <= 0 ? 5 : lodLevel == 1 ? 3 : 2)
                    : clampedStyle == 2 ? (lodLevel <= 0 ? 4 : lodLevel == 1 ? 3 : 2)
                    : clampedStyle == 3 ? (lodLevel <= 0 ? 3 : lodLevel == 1 ? 2 : 1)
                    : clampedStyle == 4 ? (lodLevel <= 0 ? 2 : 1)
                    : (lodLevel <= 0 ? 3 : 2);
                int crownRows = clampedStyle == 0 ? Mathf.Max(3, segments * 2)
                    : clampedStyle == 1 ? (lodLevel <= 0 ? 4 : lodLevel == 1 ? 3 : 2)
                    : clampedStyle == 2 ? (lodLevel <= 0 ? 4 : lodLevel == 1 ? 3 : 2)
                    : clampedStyle == 3 ? (lodLevel <= 0 ? 2 : 1)
                    : clampedStyle == 4 ? (lodLevel <= 0 ? 2 : 1)
                    : (lodLevel <= 0 ? 4 : lodLevel == 1 ? 3 : 2);
                for (int tuft = 0; tuft < flowers; tuft++)
                {
                    int start = positions.Count;
                    int rows = Mathf.Max(2, segments);
                    for (int row = 0; row <= rows; row++)
                    {
                        positions.Add(new Vector3(tuft, 0, compactPlumes ? 4 : 2)); uvs.Add(new Vector2(0, row / (float)rows));
                        positions.Add(new Vector3(tuft, 0, compactPlumes ? 4 : 2)); uvs.Add(new Vector2(1, row / (float)rows));
                        if (row == 0) continue;
                        int a = start + (row - 1) * 2;
                        triangles.AddRange(new[] { a, a + 1, a + 2, a + 2, a + 1, a + 3 });
                    }
                }
                for (int tuft = 0; tuft < flowers; tuft++) for (int ribbon = 0; ribbon < ribbonCount; ribbon++)
                {
                    // Legacy style 0 writes raw ribbon (0/1); multi-frond/blossom styles encode ribbon + ribbonCount*16 for LOD-aware symmetry.
                    float encodedRibbon = clampedStyle == 0 ? ribbon : ribbon + ribbonCount * 16;
                    int start = positions.Count;
                    for (int row = 0; row <= crownRows; row++)
                    {
                        positions.Add(new Vector3(tuft, encodedRibbon, compactPlumes ? 3 : 1)); uvs.Add(new Vector2(0, row / (float)crownRows));
                        positions.Add(new Vector3(tuft, encodedRibbon, compactPlumes ? 3 : 1)); uvs.Add(new Vector2(1, row / (float)crownRows));
                        if (row == 0) continue;
                        int a = start + (row - 1) * 2;
                        triangles.AddRange(new[] { a, a + 1, a + 2, a + 2, a + 1, a + 3 });
                    }
                }
            }
            var mesh = new Mesh { indexFormat = positions.Count > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
            mesh.SetVertices(positions);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(triangles, 0, false);
            return mesh;
        }

        public static void EnsureWind(MeadowPaintData data, MeadowProceduralCache cache)
        {
            if (cache.windMaterial == null)
            {
                cache.windMaterial = new Material(Shader.Find("Hidden/Meadow/Vector Wind"));
                AssetDatabase.CreateAsset(cache.windMaterial, data.outputFolder + "/Wind Field.mat");
            }
            if (cache.wind == null)
            {
                cache.wind = new CustomRenderTexture(128, 128, RenderTextureFormat.ARGBHalf, RenderTextureReadWrite.Linear)
                {
                    name = "Meadow Vector Wind", material = cache.windMaterial,
                    initializationMode = CustomRenderTextureUpdateMode.OnLoad,
                    initializationSource = CustomRenderTextureInitializationSource.Material,
                    initializationMaterial = cache.windMaterial,
                    updateMode = CustomRenderTextureUpdateMode.OnDemand,
                    updatePeriod = 0, wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Bilinear,
                    doubleBuffered = false
                };
                AssetDatabase.CreateAsset(cache.wind, data.outputFolder + "/Vector Wind.renderTexture");
            }
            data.material.SetTexture("_VectorWind", cache.wind);
            cache.wind.updateMode = CustomRenderTextureUpdateMode.OnDemand;
            cache.wind.shaderPass = 1;
            cache.wind.SetUpdateZones(new[] { new CustomRenderTextureUpdateZone
            {
                updateZoneCenter = new Vector3(0.5f, 0.5f, 0.5f),
                updateZoneSize = Vector3.one, rotation = 0, passIndex = 1, needSwap = false
            } });
            EditorUtility.SetDirty(cache.wind);
            SyncWind(data.material);
            cache.wind.Initialize();
            cache.wind.Update(1);
        }

        private static readonly string[] WindSyncProps =
        {
            "_WindDirection", "_WindSpeed", "_WindStrength", "_GustStrength",
            "_GustSize", "_GustSharpness", "_WindTurbulence", "_WindMapSize"
        };

        public static void SyncWind(Material material)
        {
            if (material == null || !material.HasProperty("_VectorWind")) return;
            var wind = material.GetTexture("_VectorWind") as CustomRenderTexture;
            if (wind == null || wind.material == null) return;
            bool changed = false;
            for (int i = 0; i < WindSyncProps.Length; i++)
            {
                string name = WindSyncProps[i];
                if (!material.HasProperty(name) || !wind.material.HasProperty(name)) continue;
                float value = material.GetFloat(name);
                if (wind.material.GetFloat(name) == value) continue;
                wind.material.SetFloat(name, value);
                changed = true;
            }
            if (changed)
            {
                EditorUtility.SetDirty(wind.material);
                wind.Update(1);
            }
        }

        public static MeadowPaintBuilder.Statistics GetStatistics(MeadowPaintData data)
        {
            if (data == null) return new MeadowPaintBuilder.Statistics();
            int tuftCount = data.tufts != null ? data.tufts.Count : 0;
            int bladesPerTuft = data.settings != null ? data.settings.bladesPerTuft : 0;
            var stats = new MeadowPaintBuilder.Statistics { tufts = tuftCount,
                blades = tuftCount * bladesPerTuft };
            GameObject root = MeadowPaintBuilder.FindRoot(data);
            var unique = new HashSet<Mesh>();
            if (root != null)
            {
                stats.chunks = root.GetComponentsInChildren<LODGroup>(true).Length;
                foreach (MeshFilter filter in root.GetComponentsInChildren<MeshFilter>(true))
                {
                    Mesh mesh = filter.sharedMesh;
                    if (mesh == null) continue;
                    int triangles = (int)mesh.GetIndexCount(0) / 3;
                    if (filter.name == "Near") stats.nearTriangles += triangles;
                    if (filter.name == "Middle") stats.middleTriangles += triangles;
                    if (filter.name == "Far") stats.farTriangles += triangles;
                    if (filter.name == "Shadows") stats.shadowTriangles += triangles;
                    if (unique.Add(mesh)) stats.meshBytes += (long)mesh.vertexCount * (mesh.HasVertexAttribute(VertexAttribute.Color) ? 40 : 20)
                        + mesh.GetIndexCount(0) * (mesh.indexFormat == IndexFormat.UInt32 ? 4L : 2L);
                }
            }
            stats.uniqueMeshes = unique.Count;
            MeadowProceduralCache cache = Cache(data);
            if (cache != null)
            {
                if (cache.roots != null) stats.textureBytes += (long)cache.roots.width * cache.roots.height * 16;
                if (cache.lookup != null) stats.textureBytes += (long)cache.lookup.width * cache.lookup.height * 16;
                if (cache.wind != null) stats.textureBytes += (long)cache.wind.width * cache.wind.height * 8;
            }
            return stats;
        }

        public static Color Cluster(Vector3 p, float size, int seed)
        {
            int x = Mathf.FloorToInt(p.x / size), z = Mathf.FloorToInt(p.z / size);
            float best = float.MaxValue;
            uint selected = 0;
            for (int dz = -1; dz <= 1; dz++) for (int dx = -1; dx <= 1; dx++)
            {
                uint key = unchecked((uint)((x + dx) * 73856093 ^ (z + dz) * 19349663 ^ seed));
                Vector2 center = new Vector2(x + dx + 0.2f + Hash(key) * 0.6f,
                    z + dz + 0.2f + Hash(key + 17) * 0.6f) * size;
                float d = (center - new Vector2(p.x, p.z)).sqrMagnitude;
                if (d < best) { best = d; selected = key; }
            }
            return new Color(Hash(selected + 31) * Mathf.PI * 2, Hash(selected + 67), Hash(selected + 101), 1);
        }

        public static float Hash(uint value)
        {
            unchecked { value ^= value >> 16; value *= 0x7feb352d; value ^= value >> 15;
                value *= 0x846ca68b; value ^= value >> 16; }
            return (value & 0x00ffffff) / 16777216f;
        }

        private static Vector2 EncodeNormal(Vector3 n)
        {
            float sum = Mathf.Abs(n.x) + Mathf.Abs(n.y) + Mathf.Abs(n.z);
            if (sum < 1e-6f) return Vector2.zero;
            n /= sum;
            Vector2 p = new Vector2(n.x, n.z);
            if (n.y < 0) p = new Vector2((1 - Mathf.Abs(p.y)) * Mathf.Sign(p.x), (1 - Mathf.Abs(p.x)) * Mathf.Sign(p.y));
            return p;
        }
        private static Vector3 Origin(MeadowProceduralCache.CellRecord c, float size) =>
            new Vector3((c.cell.x + 0.5f) * size, c.minimum, (c.cell.y + 0.5f) * size);
        private static Vector2Int ParseCell(string name)
        {
            string[] p = name.Split('_');
            return p.Length == 2 && int.TryParse(p[0], out int x) && int.TryParse(p[1], out int z)
                ? new Vector2Int(x, z) : new Vector2Int(int.MinValue, int.MinValue);
        }
        private static bool Finite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);
    }
}
