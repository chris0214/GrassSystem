using System;
using System.Collections.Generic;
using UnityEngine;
using Object = UnityEngine.Object;

namespace MeadowGrass.Editor
{
    [Serializable]
    public sealed class MeadowScatterSettings
    {
        public Vector2 center;
        public Vector2 size = new Vector2(32, 32);
        public float density = 24;
        public float coverage = 1;
        public float patchSize = 8;
        public float edgeFade = 2;
        public Vector2 elevation = new Vector2(-1000, 10000);
        public bool replaceRegion;
        public Texture2D mask;
        public TerrainLayer terrainLayer;
        public Rect Region => new Rect(center - size * 0.5f, size);
    }

    public static class MeadowScatter
    {
        public static long MaximumCandidates => (long)MeadowProceduralBuilder.AtlasWidth * Mathf.Min(8192, SystemInfo.maxTextureSize) / 3;

        public static MeadowAreaFill.Result Apply(MeadowPaintData data, Collider surface, Func<float, bool> cancel = null)
        {
            if (data == null) throw new InvalidOperationException("请先选择草地数据。");
            var s = data.scatter;
            if (s == null || !Finite(s.coverage) || s.coverage < 0 || s.coverage > 1
                || !Finite(s.patchSize) || s.patchSize < 0.25f || !Finite(s.edgeFade) || s.edgeFade < 0
                || !Finite(s.elevation.x) || !Finite(s.elevation.y) || s.elevation.y < s.elevation.x)
                throw new InvalidOperationException("检查疏密、斑块大小、边缘过渡和海拔范围。");
            long estimate = MeadowAreaFill.Estimate(s.Region, s.density);
            if (estimate < 1) throw new InvalidOperationException("散布范围和密度必须大于零。");
            if (MeadowProceduralBuilder.IsProcedural(data) && estimate > MaximumCandidates)
                throw new InvalidOperationException("当前范围超过单份草地纹理可容纳的候选数量，请缩小范围或分成多个草地区域。");
            Func<Vector3, float> layerWeight = LayerWeight(surface, s.terrainLayer);
            var work = Object.Instantiate(data);
            var removed = new HashSet<Vector2Int>();
            try
            {
                if (s.replaceRegion)
                    work.tufts.RemoveAll(t =>
                    {
                        bool inside = s.Region.Contains(new Vector2(t.position.x, t.position.z));
                        if (inside) removed.Add(MeadowPaintBuilder.Cell(t.position, data.settings.chunkSize));
                        return inside;
                    });
                var result = MeadowAreaFill.Fill(work, surface, s.Region, s.density, s.mask, cancel, null,
                    p => Weight(p, s, data.settings.seed) * layerWeight(p));
                if (result.cancelled) return result;
                if (MeadowProceduralBuilder.IsProcedural(data)) ValidateCapacity(work);
                data.tufts.Clear();
                data.tufts.AddRange(work.tufts);
                result.dirty.UnionWith(removed);
                return result;
            }
            finally { Object.DestroyImmediate(work); }
        }

        public static float Weight(Vector3 p, MeadowScatterSettings s, int seed)
        {
            if (p.y < s.elevation.x || p.y > s.elevation.y) return 0;
            Rect r = s.Region;
            float edge = Mathf.Min(p.x - r.xMin, r.xMax - p.x, p.z - r.yMin, r.yMax - p.z);
            float fade = s.edgeFade > 0 ? Mathf.SmoothStep(0, 1, Mathf.Clamp01(edge / s.edgeFade)) : 1;
            if (s.coverage >= 0.999f) return fade;
            if (s.coverage <= 0) return 0;
            float offset = (seed & 65535) * 0.173f;
            float noise = Mathf.PerlinNoise(p.x / s.patchSize + offset, p.z / s.patchSize - offset);
            return fade * Mathf.SmoothStep(0, 1, Mathf.InverseLerp(1 - s.coverage - 0.1f, 1 - s.coverage + 0.1f, noise));
        }

        static Func<Vector3, float> LayerWeight(Collider collider, TerrainLayer layer)
        {
            if (layer == null) return p => 1;
            var terrain = collider == null ? null : collider.GetComponent<Terrain>();
            if (terrain == null) throw new InvalidOperationException("地表图层筛选只适用于 Terrain 地形。");
            var td = terrain.terrainData;
            int index = Array.IndexOf(td.terrainLayers, layer);
            if (index < 0) throw new InvalidOperationException("选中的地表图层不属于当前地形。");
            float[,,] weights = td.GetAlphamaps(0, 0, td.alphamapWidth, td.alphamapHeight);
            Vector3 origin = terrain.transform.position;
            return p =>
            {
                float x = Mathf.Clamp01((p.x - origin.x) / td.size.x) * (td.alphamapWidth - 1);
                float z = Mathf.Clamp01((p.z - origin.z) / td.size.z) * (td.alphamapHeight - 1);
                int x0 = Mathf.FloorToInt(x), z0 = Mathf.FloorToInt(z);
                int x1 = Mathf.Min(x0 + 1, td.alphamapWidth - 1), z1 = Mathf.Min(z0 + 1, td.alphamapHeight - 1);
                return Mathf.Lerp(Mathf.Lerp(weights[z0, x0, index], weights[z0, x1, index], x - x0),
                    Mathf.Lerp(weights[z1, x0, index], weights[z1, x1, index], x - x0), z - z0);
            };
        }

        static void ValidateCapacity(MeadowPaintData data)
        {
            var counts = new Dictionary<Vector2Int, int>();
            foreach (var tuft in data.tufts)
            {
                var key = MeadowPaintBuilder.Cell(tuft.position, data.settings.chunkSize);
                counts.TryGetValue(key, out int count); counts[key] = count + 1;
            }
            long slots = 0;
            int minX = int.MaxValue, minZ = int.MaxValue, maxX = int.MinValue, maxZ = int.MinValue;
            foreach (var key in counts.Keys)
            {
                minX = Mathf.Min(minX, key.x); minZ = Mathf.Min(minZ, key.y);
                maxX = Mathf.Max(maxX, key.x); maxZ = Mathf.Max(maxZ, key.y);
            }
            long width = counts.Count == 0 ? 1 : (long)maxX - minX + 1;
            long height = counts.Count == 0 ? 1 : (long)maxZ - minZ + 1;
            int limit = Mathf.Min(8192, SystemInfo.maxTextureSize);
            if (width > limit || height > limit || width * height > 4194304)
                throw new InvalidOperationException("种植范围过于分散，请分成多份草地数据。原有草地已保留。");
            foreach (int count in counts.Values)
            {
                if (count > 8192) throw new InvalidOperationException("单个区块超过 8192 簇；请降低密度或减小高级设置中的区块边长。");
                slots += Mathf.NextPowerOfTwo(Mathf.Max(16, count));
            }
            if (slots > MaximumCandidates) throw new InvalidOperationException("散布结果超出单份纹理容量，原有草地已保留。请缩小范围或分区生成。");
        }
        static bool Finite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);
    }
}
