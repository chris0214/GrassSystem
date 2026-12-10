using System;
using System.Collections.Generic;
using UnityEngine;

namespace MeadowGrass.Editor
{
    internal sealed class MeadowOccupancyGrid
    {
        public readonly float spacing;
        private readonly float spacingSqr;
        private readonly Dictionary<Vector2Int, List<Vector3>> buckets = new Dictionary<Vector2Int, List<Vector3>>();

        public MeadowOccupancyGrid(float spacing)
        {
            this.spacing = Mathf.Max(0.001f, spacing);
            spacingSqr = this.spacing * this.spacing;
        }

        public void Add(Vector3 position)
        {
            Vector2Int key = MeadowPaintBuilder.Cell(position, spacing);
            if (!buckets.TryGetValue(key, out List<Vector3> points))
                buckets.Add(key, points = new List<Vector3>());
            points.Add(position);
        }

        public bool IsCrowded(Vector3 position)
        {
            Vector2Int key = MeadowPaintBuilder.Cell(position, spacing);
            for (int z = -1; z <= 1; z++)
            for (int x = -1; x <= 1; x++)
                if (buckets.TryGetValue(key + new Vector2Int(x, z), out List<Vector3> points))
                    foreach (Vector3 point in points)
                        if ((point - position).sqrMagnitude < spacingSqr) return true;
            return false;
        }
    }

    public static class MeadowAreaFill
    {
        public sealed class Result
        {
            public int added, occupied, missed, steep, masked;
            public bool cancelled;
            public readonly HashSet<Vector2Int> dirty = new HashSet<Vector2Int>();
        }

        public static long Estimate(Rect region, float density)
        {
            if (region.width <= 0 || region.height <= 0 || density <= 0
                || float.IsNaN(density) || float.IsInfinity(density)
                || float.IsNaN(region.x) || float.IsInfinity(region.x)
                || float.IsNaN(region.y) || float.IsInfinity(region.y)
                || float.IsNaN(region.width) || float.IsInfinity(region.width)
                || float.IsNaN(region.height) || float.IsInfinity(region.height)) return 0;
            double spacing = 1 / Math.Sqrt(density);
            double count = Math.Ceiling(region.width / spacing) * Math.Ceiling(region.height / spacing);
            return count >= long.MaxValue ? long.MaxValue : (long)count;
        }

        public static Result Fill(MeadowPaintData data, Collider surface, Rect region, float density,
            Texture2D mask = null, Func<float, bool> cancel = null, Func<Vector3, bool> coverage = null,
            Func<Vector3, float> densityWeight = null)
        {
            MeadowPaintBuilder.Validate(data);
            if (surface == null || !surface.enabled || !surface.gameObject.activeInHierarchy)
                throw new InvalidOperationException("需要启用的生长地面碰撞体。");
            long estimated = Estimate(region, density);
            if (estimated < 1) throw new InvalidOperationException("填充范围和密度必须大于零。");
            if (estimated > int.MaxValue - (long)data.tufts.Count)
                throw new InvalidOperationException("本次数据超过单份 List 的可寻址数量，请分成多个草地数据区域。");
            if (coverage == null && data.settings.maximumTufts > 0 && estimated > data.settings.maximumTufts - data.tufts.Count)
                throw new InvalidOperationException($"本次最多需要 {estimated:N0} 簇，剩余预算只有 {data.settings.maximumTufts - data.tufts.Count:N0} 簇。请降低填充密度、缩小范围或提高预算。");
            if (mask != null && !mask.isReadable)
                throw new InvalidOperationException("密度遮罩需要在纹理导入设置中启用 Read/Write。");
            Physics.SyncTransforms();
            float step = 1 / Mathf.Sqrt(density);
            var occupied = new MeadowOccupancyGrid(step * 0.65f);
            foreach (MeadowTuft tuft in data.tufts) occupied.Add(tuft.position);
            var result = new Result();
            var random = new System.Random(data.settings.seed);
            int startCount = data.tufts.Count;
            int columns = Mathf.CeilToInt(region.width / step);
            int rows = Mathf.CeilToInt(region.height / step);
            try
            {
                for (int z = 0; z < rows; z++)
                {
                    if (cancel != null && cancel(z / (float)rows))
                    {
                        data.tufts.RemoveRange(startCount, data.tufts.Count - startCount);
                        result.cancelled = true;
                        result.added = 0;
                        result.dirty.Clear();
                        return result;
                    }
                    for (int x = 0; x < columns; x++)
                    {
                        float px = region.xMin + (x + (float)random.NextDouble()) * step;
                        float pz = region.yMin + (z + (float)random.NextDouble()) * step;
                        float roll = (float)random.NextDouble();
                        int seed = random.Next();
                        float yaw = (float)random.NextDouble() * 360;
                        float scale = Mathf.Lerp(0.8f, 1.15f, (float)random.NextDouble());
                        if (px >= region.xMax || pz >= region.yMax) continue;
                        if (coverage != null && !coverage(new Vector3(px, 0, pz))) { result.masked++; continue; }
                        if (mask != null && roll >= mask.GetPixelBilinear(
                            (px - region.xMin) / region.width, (pz - region.yMin) / region.height).grayscale)
                        { result.masked++; continue; }
                        var ray = new Ray(new Vector3(px, surface.bounds.max.y + 10, pz), Vector3.down);
                        if (!surface.Raycast(ray, out RaycastHit hit, surface.bounds.size.y + 30))
                        { result.missed++; continue; }
                        if (densityWeight != null && random.NextDouble() >= Mathf.Clamp01(densityWeight(hit.point)))
                        { result.masked++; continue; }
                        if (Vector3.Angle(hit.normal, Vector3.up) > data.settings.maximumSlope)
                        { result.steep++; continue; }
                        if (occupied.IsCrowded(hit.point)) { result.occupied++; continue; }
                        if (data.settings.maximumTufts > 0 && data.tufts.Count >= data.settings.maximumTufts)
                            throw new InvalidOperationException("补密超过草簇数量上限。本次新增已撤回，可提高上限后重试。");
                        data.tufts.Add(new MeadowTuft { position = hit.point, normal = hit.normal,
                            seed = seed, yaw = yaw, scale = scale });
                        occupied.Add(hit.point);
                        result.dirty.Add(MeadowPaintBuilder.Cell(hit.point, data.settings.chunkSize));
                        result.added++;
                    }
                }
                return result;
            }
            catch
            {
                data.tufts.RemoveRange(startCount, data.tufts.Count - startCount);
                throw;
            }
        }

        public static Result Densify(MeadowPaintData data, Collider surface, float density, Func<float, bool> cancel = null)
        {
            MeadowPaintBuilder.Validate(data);
            if (data.tufts.Count == 0) return new Result();
            const float support = 0.45f;
            var original = new Dictionary<Vector2Int, List<Vector2>>();
            Vector2 minimum = new Vector2(float.MaxValue, float.MaxValue);
            Vector2 maximum = new Vector2(float.MinValue, float.MinValue);
            foreach (MeadowTuft tuft in data.tufts)
            {
                Vector2 point = new Vector2(tuft.position.x, tuft.position.z);
                minimum = Vector2.Min(minimum, point);
                maximum = Vector2.Max(maximum, point);
                Vector2Int cell = MeadowPaintBuilder.Cell(tuft.position, support);
                if (!original.TryGetValue(cell, out var points)) original.Add(cell, points = new List<Vector2>());
                points.Add(point);
            }
            // The original footprint is frozen so repeated additions cannot flood into empty terrain.
            return Fill(data, surface, Rect.MinMaxRect(minimum.x - support, minimum.y - support,
                maximum.x + support, maximum.y + support), density, null, cancel, Covered);

            bool Covered(Vector3 candidate)
            {
                Vector2Int cell = MeadowPaintBuilder.Cell(candidate, support);
                Vector2 point = new Vector2(candidate.x, candidate.z);
                for (int z = -1; z <= 1; z++)
                for (int x = -1; x <= 1; x++)
                    if (original.TryGetValue(cell + new Vector2Int(x, z), out var points))
                        foreach (Vector2 existing in points)
                            if ((existing - point).sqrMagnitude <= support * support) return true;
                return false;
            }
        }
    }
}
