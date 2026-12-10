using System;
using System.Collections.Generic;
using UnityEngine;

namespace MeadowGrass.Editor
{
    // Editor-only allocation metadata. Runtime renderers reference only textures and meshes.
    public sealed class MeadowProceduralCache : ScriptableObject
    {
        [Serializable]
        public sealed class CellRecord
        {
            public Vector2Int cell;
            public int offset, capacity, count;
            public int plumeCount;
            public float minimum, maximum;
        }

        public Texture2D roots, lookup;
        public CustomRenderTexture wind;
        public Material windMaterial;
        public Material coverMaterial;
        public int allocated;
        public int rendererVersion;
        public float bakedPlumeDensity = -1;
        public string settingsJson;
        public List<CellRecord> cells = new List<CellRecord>();
    }
}
