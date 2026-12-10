using System.Collections.Generic;
using System.Runtime.CompilerServices;
using UnityEngine;

namespace MeadowGrass.Editor
{
    // Authoritative data stays in the asset; this disposable index only accelerates editing.
    public sealed class MeadowPlantIndex
    {
        private static readonly ConditionalWeakTable<MeadowPaintData, MeadowPlantIndex> Cache =
            new ConditionalWeakTable<MeadowPaintData, MeadowPlantIndex>();
        private readonly MeadowPaintData data;
        private readonly float size;
        private int count;
        public readonly Dictionary<Vector2Int, HashSet<int>> cells = new Dictionary<Vector2Int, HashSet<int>>();

        private MeadowPlantIndex(MeadowPaintData source)
        {
            data = source; size = source.settings.chunkSize; count = source.tufts.Count;
            for (int i = 0; i < count; i++) Insert(i);
        }

        public static void Invalidate(MeadowPaintData source) { if (source != null) Cache.Remove(source); }
        public static MeadowPlantIndex Get(MeadowPaintData source)
        {
            if (Cache.TryGetValue(source, out var index) && index.count == source.tufts.Count
                && index.size == source.settings.chunkSize) return index;
            Cache.Remove(source);
            index = new MeadowPlantIndex(source); Cache.Add(source, index); return index;
        }

        private Vector2Int Cell(int i) => MeadowPaintBuilder.Cell(data.tufts[i].position, size);
        private void Insert(int i)
        {
            Vector2Int key = Cell(i);
            if (!cells.TryGetValue(key, out var indices)) cells.Add(key, indices = new HashSet<int>());
            indices.Add(i);
        }
        private void Remove(int i)
        {
            Vector2Int key = Cell(i);
            var indices = cells[key]; indices.Remove(i);
            if (indices.Count == 0) cells.Remove(key);
        }
        public void Add(MeadowTuft tuft)
        {
            data.tufts.Add(tuft); Insert(count); count++;
        }
        public void Set(int i, MeadowTuft tuft)
        {
            Remove(i); data.tufts[i] = tuft; Insert(i);
        }
        public void RemoveAt(int i, HashSet<Vector2Int> dirty)
        {
            int last = count - 1;
            dirty.Add(Cell(i)); Remove(i);
            if (i != last)
            {
                // The moved tuple changes atlas ordering in its own cell too.
                dirty.Add(Cell(last)); Remove(last);
                data.tufts[i] = data.tufts[last]; Insert(i);
            }
            data.tufts.RemoveAt(last); count--;
        }
        public List<int> Query(Rect bounds)
        {
            var result = new List<int>();
            int x0 = Mathf.FloorToInt(bounds.xMin / size), x1 = Mathf.FloorToInt(bounds.xMax / size);
            int z0 = Mathf.FloorToInt(bounds.yMin / size), z1 = Mathf.FloorToInt(bounds.yMax / size);
            for (int z = z0; z <= z1; z++) for (int x = x0; x <= x1; x++)
                if (cells.TryGetValue(new Vector2Int(x, z), out var indices))
                    foreach (int i in indices)
                    {
                        Vector3 p = data.tufts[i].position;
                        if (p.x >= bounds.xMin && p.x <= bounds.xMax && p.z >= bounds.yMin && p.z <= bounds.yMax) result.Add(i);
                    }
            return result;
        }
        public List<MeadowTuft> ReadCell(Vector2Int cell)
        {
            var result = new List<MeadowTuft>();
            if (!cells.TryGetValue(cell, out var indices)) return result;
            var ordered = new List<int>(indices); ordered.Sort();
            foreach (int i in ordered) result.Add(data.tufts[i]);
            return result;
        }
    }
}
