using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace MeadowGrass.Editor
{
    [Serializable]
    public sealed class MeadowGrassSettings
    {
        public Vector3 center = Vector3.zero;
        public Vector2 size = new Vector2(12, 12);
        public float density = 35;
        public float chunkSize = 4;
        public Vector2 height = new Vector2(0.28f, 0.55f);
        public Vector2 width = new Vector2(0.025f, 0.05f);
        public int segments = 3;
        public int seed = 1337;
        public Collider surface;
        public float surfaceAlignment = 0.65f;
        public float maximumSlope = 55;
        public float rayHeight = 20;
        public Texture2D densityMask;
        public float farDensity = 0.3f;
        public float lodThreshold = 0.12f;
        public Material material;
    }

    public sealed class MeadowGrassBuildResult
    {
        public GameObject root;
        public int blades;
        public int chunks;
        public int nearTriangles;
        public int farTriangles;
    }

    public static class MeadowGrassBuilder
    {
        public struct Blade
        {
            public Vector3 root;
            public Vector3 up;
            public float angle;
            public float height;
            public float width;
            public float seed;
            public float lodSeed;
        }

        public static MeadowGrassBuildResult Build(MeadowGrassSettings settings, string assetFolder)
        {
            Validate(settings, assetFolder);
            Physics.SyncTransforms();
            int chunkX = Mathf.CeilToInt(settings.size.x / settings.chunkSize);
            int chunkZ = Mathf.CeilToInt(settings.size.y / settings.chunkSize);
            var buckets = new List<Blade>[chunkX * chunkZ];
            for (int i = 0; i < buckets.Length; i++) buckets[i] = new List<Blade>();

            // Jittered cells keep coverage even and do not touch Unity's global random state.
            var random = new System.Random(settings.seed);
            float spacing = 1 / Mathf.Sqrt(settings.density);
            int cellsX = Mathf.CeilToInt(settings.size.x / spacing);
            int cellsZ = Mathf.CeilToInt(settings.size.y / spacing);
            for (int z = 0; z < cellsZ; z++)
            for (int x = 0; x < cellsX; x++)
            {
                float px = (x + Next(random)) * spacing;
                float pz = (z + Next(random)) * spacing;
                if (px >= settings.size.x || pz >= settings.size.y) continue;
                float u = px / settings.size.x;
                float v = pz / settings.size.y;
                float maskRoll = Next(random);
                if (settings.densityMask != null && maskRoll > settings.densityMask.GetPixelBilinear(u, v).grayscale)
                    continue;

                Vector3 point = settings.center + new Vector3(px - settings.size.x * 0.5f, 0, pz - settings.size.y * 0.5f);
                Vector3 normal = Vector3.up;
                if (settings.surface != null)
                {
                    var ray = new Ray(point + Vector3.up * settings.rayHeight, Vector3.down);
                    if (!settings.surface.Raycast(ray, out RaycastHit hit, settings.rayHeight * 2)) continue;
                    if (Vector3.Angle(hit.normal, Vector3.up) > settings.maximumSlope) continue;
                    point = hit.point;
                    normal = hit.normal;
                }
                int cx = Mathf.Min(chunkX - 1, Mathf.FloorToInt(px / settings.chunkSize));
                int cz = Mathf.Min(chunkZ - 1, Mathf.FloorToInt(pz / settings.chunkSize));
                buckets[cx + cz * chunkX].Add(new Blade
                {
                    root = point,
                    up = Vector3.Slerp(Vector3.up, normal, settings.surfaceAlignment).normalized,
                    angle = Next(random) * 360,
                    height = Mathf.Lerp(settings.height.x, settings.height.y, Next(random)),
                    width = Mathf.Lerp(settings.width.x, settings.width.y, Next(random)),
                    seed = Next(random),
                    lodSeed = Next(random)
                });
            }

            int count = 0;
            foreach (List<Blade> bucket in buckets) count += bucket.Count;
            if (count == 0)
                throw new InvalidOperationException("没有生成草。请检查区域、密度遮罩，以及地面是否在投射高度范围内。");

            EnsureFolder(assetFolder);
            var result = new MeadowGrassBuildResult { root = new GameObject("Meadow Grass"), blades = count };
            result.root.transform.position = settings.center;
            Undo.RegisterCreatedObjectUndo(result.root, "生成草地");
            try
            {
                for (int index = 0; index < buckets.Length; index++)
                {
                    List<Blade> blades = buckets[index];
                    if (blades.Count == 0) continue;
                    int cx = index % chunkX;
                    int cz = index / chunkX;
                    float sx = Mathf.Min(settings.chunkSize, settings.size.x - cx * settings.chunkSize);
                    float sz = Mathf.Min(settings.chunkSize, settings.size.y - cz * settings.chunkSize);
                    Vector3 chunkOrigin = settings.center + new Vector3(
                        -settings.size.x * 0.5f + cx * settings.chunkSize + sx * 0.5f, 0,
                        -settings.size.y * 0.5f + cz * settings.chunkSize + sz * 0.5f);
                    var chunk = new GameObject("Chunk " + cx + "-" + cz);
                    chunk.transform.SetParent(result.root.transform, false);
                    chunk.transform.position = chunkOrigin;
                    Mesh near = CreateMesh(blades, chunkOrigin, settings.segments, 1, settings);
                    Mesh far = CreateMesh(blades, chunkOrigin, Mathf.Min(2, settings.segments), settings.farDensity, settings);
                    near.name = "Grass " + cx + "-" + cz + " Near";
                    far.name = "Grass " + cx + "-" + cz + " Far";
                    AssetDatabase.CreateAsset(near, assetFolder + "/" + cx + "-" + cz + "-Near.asset");
                    AssetDatabase.CreateAsset(far, assetFolder + "/" + cx + "-" + cz + "-Far.asset");
                    MeshRenderer nearRenderer = AddRenderer(chunk.transform, "Near", near, settings.material, true);
                    MeshRenderer farRenderer = AddRenderer(chunk.transform, "Far", far, settings.material, false);
                    var lod = chunk.AddComponent<LODGroup>();
                    lod.SetLODs(new[]
                    {
                        new LOD(settings.lodThreshold, new Renderer[] { nearRenderer }),
                        new LOD(0.005f, new Renderer[] { farRenderer })
                    });
                    lod.fadeMode = LODFadeMode.CrossFade;
                    lod.animateCrossFading = true;
                    lod.RecalculateBounds();
                    // Wind padding is for visibility, not the apparent size used to choose an LOD.
                    float minimumY = float.MaxValue;
                    float maximumY = float.MinValue;
                    foreach (Blade blade in blades)
                    {
                        minimumY = Mathf.Min(minimumY, blade.root.y);
                        maximumY = Mathf.Max(maximumY, blade.root.y);
                    }
                    lod.size = Mathf.Max(sx, sz, maximumY - minimumY + settings.height.y * 3);
                    result.chunks++;
                    result.nearTriangles += near.triangles.Length / 3;
                    result.farTriangles += far.triangles.Length / 3;
                }
                AssetDatabase.SaveAssets();
                return result;
            }
            catch
            {
                UnityEngine.Object.DestroyImmediate(result.root);
                throw;
            }
        }

        public static Mesh CreateMesh(List<Blade> blades, Vector3 origin, int segments, float keepRatio, MeadowGrassSettings settings,
            Vector4 densityParameters = default)
        {
            var vertices = new List<Vector3>();
            var normals = new List<Vector3>();
            var uv = new List<Vector2>();
            var roots = new List<Vector4>();
            var seeds = new List<Vector4>();
            var densityData = new List<Vector4>();
            var triangles = new List<int>();
            for (int bladeIndex = 0; bladeIndex < blades.Count; bladeIndex++)
            {
                Blade blade = blades[bladeIndex];
                if (keepRatio < 1 && blade.lodSeed > keepRatio && bladeIndex != 0) continue;
                Vector3 root = blade.root - origin;
                Vector3 reference = Mathf.Abs(blade.up.z) > 0.95f ? Vector3.right : Vector3.forward;
                Vector3 right = Quaternion.AngleAxis(blade.angle, blade.up) * Vector3.Cross(blade.up, reference).normalized;
                Vector3 normal = Vector3.Cross(right, blade.up).normalized;
                int start = vertices.Count;
                for (int row = 0; row < segments; row++)
                {
                    float t = row / (float)segments;
                    float halfWidth = blade.width * 0.5f * Mathf.Pow(1 - t, 0.8f);
                    AddVertex(root + blade.up * (blade.height * t) - right * halfWidth, new Vector2(0, t));
                    AddVertex(root + blade.up * (blade.height * t) + right * halfWidth, new Vector2(1, t));
                    if (row == 0) continue;
                    int a = start + (row - 1) * 2;
                    triangles.Add(a); triangles.Add(a + 1); triangles.Add(a + 2);
                    triangles.Add(a + 2); triangles.Add(a + 1); triangles.Add(a + 3);
                }
                int tip = vertices.Count;
                AddVertex(root + blade.up * blade.height, new Vector2(0.5f, 1));
                triangles.Add(tip - 2); triangles.Add(tip - 1); triangles.Add(tip);

                void AddVertex(Vector3 position, Vector2 texcoord)
                {
                    vertices.Add(position);
                    normals.Add(normal);
                    uv.Add(texcoord);
                    roots.Add(new Vector4(root.x, root.y, root.z, blade.height));
                    seeds.Add(new Vector4(blade.up.x, blade.up.y, blade.up.z, blade.seed));
                    if (densityParameters.w > 0) densityData.Add(densityParameters);
                }
            }
            var mesh = new Mesh
            {
                indexFormat = vertices.Count > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16
            };
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, uv);
            mesh.SetUVs(1, roots);
            mesh.SetUVs(2, seeds);
            if (densityParameters.w > 0) mesh.SetUVs(3, densityData);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateBounds();
            // Allow the full material height/width ranges and bending without runtime bounds scripts.
            Bounds bounds = mesh.bounds;
            bounds.Expand((settings.height.y * 3 + settings.width.y * 3) * 2);
            mesh.bounds = bounds;
            return mesh;
        }

        private static MeshRenderer AddRenderer(Transform parent, string name, Mesh mesh, Material material, bool shadows)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = shadows ? ShadowCastingMode.TwoSided : ShadowCastingMode.Off;
            renderer.receiveShadows = true;
            renderer.lightProbeUsage = LightProbeUsage.BlendProbes;
            renderer.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
            return renderer;
        }

        private static float Next(System.Random random) => (float)random.NextDouble();

        private static void Validate(MeadowGrassSettings s, string folder)
        {
            if (s == null) throw new ArgumentNullException(nameof(s));
            if (s.material == null || s.material.shader == null || s.material.shader.name != "Meadow/Grass (BIRP)")
                throw new ArgumentException("请选择 Meadow/Grass (BIRP) 材质。");
            if (s.material.GetFloat("_UseBakedData") < 0.5f)
                throw new ArgumentException("生成器材质需要勾选“使用生成器草地数据”。");
            if (s.size.x <= 0 || s.size.y <= 0 || s.density <= 0 || s.chunkSize <= 0
                || s.height.x <= 0 || s.height.y < s.height.x || s.width.x <= 0 || s.width.y < s.width.x
                || s.segments < 1 || s.segments > 6 || s.farDensity <= 0 || s.farDensity > 1
                || s.lodThreshold <= 0.005f || s.lodThreshold >= 1 || s.rayHeight <= 0)
                throw new ArgumentException("区域、密度和尺寸必须大于 0，最小值不能大于最大值。请检查生成设置。");
            double estimated = Math.Ceiling(s.size.x * Math.Sqrt(s.density)) * Math.Ceiling(s.size.y * Math.Sqrt(s.density));
            double chunks = Math.Ceiling(s.size.x / s.chunkSize) * Math.Ceiling(s.size.y / s.chunkSize);
            if (estimated > 250000 || chunks > 1024)
                throw new ArgumentException("单次最多生成 25 万株、1024 块。请缩小区域或分批生成。");
            if (s.densityMask != null && !s.densityMask.isReadable)
                throw new ArgumentException("密度遮罩需要在纹理导入设置中启用 Read/Write（读写）。");
            if (string.IsNullOrWhiteSpace(folder) || !folder.StartsWith("Assets/", StringComparison.Ordinal)
                || folder.Contains("..") || folder.Contains("\\"))
                throw new ArgumentException("保存位置必须是 Assets 下的新文件夹，路径使用 /。");
            if (AssetDatabase.IsValidFolder(folder))
                throw new ArgumentException("保存文件夹已存在，请选择新的位置，以免覆盖原有草地。");
        }

        public static void EnsureFolder(string path)
        {
            string[] parts = path.Split('/');
            string parent = parts[0];
            for (int i = 1; i < parts.Length; i++)
            {
                string child = parent + "/" + parts[i];
                if (!AssetDatabase.IsValidFolder(child)) AssetDatabase.CreateFolder(parent, parts[i]);
                parent = child;
            }
        }
    }
}
