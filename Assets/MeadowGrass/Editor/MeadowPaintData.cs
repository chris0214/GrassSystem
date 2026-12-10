using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace MeadowGrass.Editor
{
    [Serializable]
    public struct MeadowTuft
    {
        public Vector3 position;
        public Vector3 normal;
        public float yaw;
        public float scale;
        public int seed;
    }

    [Serializable]
    public sealed class MeadowPaintSettings
    {
        public float tuftsPerSquareMeter = 18;
        public int bladesPerTuft = 7;
        public float tuftRadius = 0.13f;
        public Vector2 height = new Vector2(0.4f, 0.85f);
        public Vector2 width = new Vector2(0.045f, 0.09f);
        public float alignment = 0.35f;
        public float maximumSlope = 48;
        public float chunkSize = 10;
        public int segments = 3;
        public float middleDensity = 0.55f;
        public float farDensity = 0.25f;
        public float coverageCompensation = 0.75f;
        public float nearThreshold = 0.24f;
        public float middleThreshold = 0.09f;
        public float cullThreshold = 0.012f;
        public bool nearShadows = true;
        public bool middleShadows;
        public bool continuousDensity = true;
        // Zero disables the artist-facing quantity limit; physical memory is still finite.
        public int maximumTufts;
        public int seed = 7193;
        public float clumpSize = 2.8f;
        public bool plumes;
        public bool compactPlumes;
        // 0 = Classic single plume, 1 = Silky weeping pampas plume, 2 = Recurved red spider lily umbel,
        // 3 = Multi-blossom wildflower bouquet, 4 = Gossamer cotton-grass / puffball sphere,
        // 5 = Legacy procedural grain ear / marsh cattail.
        public int plumeStyle;
        public bool simplifyShadowGeometry = true;
        public int shadowSegments = 1;
        public bool reduceDistantBlades;
    }

    public sealed class MeadowPaintData : ScriptableObject
    {
        public const int CurrentFormat = 3;
        public int formatVersion = CurrentFormat;
        public string surfaceId;
        public string scenePath;
        public string outputFolder;
        public string rootName;
        public Material material;
        public MeadowPaintSettings settings = new MeadowPaintSettings();
        public MeadowScatterSettings scatter = new MeadowScatterSettings();
        public List<MeadowTuft> tufts = new List<MeadowTuft>();

        public Collider ResolveSurface()
        {
            if (GlobalObjectId.TryParse(surfaceId, out GlobalObjectId id))
                return GlobalObjectId.GlobalObjectIdentifierToObjectSlow(id) as Collider;
            return null;
        }

        public void SetSurface(Collider surface)
        {
            surfaceId = surface == null ? "" : GlobalObjectId.GetGlobalObjectIdSlow(surface).ToString();
            scenePath = surface == null ? "" : surface.gameObject.scene.path;
        }
    }
}
