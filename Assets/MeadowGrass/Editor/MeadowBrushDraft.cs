using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace MeadowGrass.Editor
{
    public sealed class MeadowBrushDraft : ScriptableObject
    {
        [Serializable]
        public struct Point
        {
            public Vector3 position, normal;
            public int mode;
        }

        [Serializable]
        public sealed class Stroke
        {
            public float radius, strength, hardness, targetHeight, density, maximumSlope;
            public int maximumTufts, seed;
            public bool uniformDensity;
            public List<Point> points = new List<Point>();
        }

        public MeadowPaintData owner;
        public string surfaceId;
        public int revision, generation;
        public List<Stroke> strokes = new List<Stroke>();

        public static MeadowBrushDraft Load(MeadowPaintData source, bool create)
        {
            if (source == null) return null;
            string sourcePath = AssetDatabase.GetAssetPath(source);
            if (string.IsNullOrEmpty(sourcePath)) return null;
            string path = Path.ChangeExtension(sourcePath, null) + " Brush Draft.asset";
            var draft = AssetDatabase.LoadAssetAtPath<MeadowBrushDraft>(path);
            if (draft != null && draft.owner == source) return draft;
            string[] found = AssetDatabase.FindAssets("t:MeadowBrushDraft");
            Array.Sort(found, StringComparer.Ordinal);
            foreach (string guid in found)
            {
                draft = AssetDatabase.LoadAssetAtPath<MeadowBrushDraft>(AssetDatabase.GUIDToAssetPath(guid));
                if (draft != null && draft.owner == source) return draft;
            }
            if (!create) return null;
            draft = CreateInstance<MeadowBrushDraft>();
            draft.owner = source;
            draft.surfaceId = source.surfaceId;
            draft.name = source.name + " Brush Draft";
            AssetDatabase.CreateAsset(draft, AssetDatabase.GenerateUniqueAssetPath(path));
            return draft;
        }

        public void Save()
        {
            EditorUtility.SetDirty(this);
            AssetDatabase.SaveAssetIfDirty(this);
        }
    }

    // Transient meshes only; the saved draft always retains every recorded point.
    public sealed class MeadowDraftPreview : IDisposable
    {
        private const int MaximumPatches = 4096, ConformingSides = 16, OffscreenSides = 8;
        private readonly List<Vector3> vertices = new List<Vector3>();
        private readonly List<Color32> colors = new List<Color32>();
        private readonly List<int> triangles = new List<int>();
        private Mesh mesh;
        private Material material;
        private MeadowBrushDraft source;
        private Collider previewSurface;
        private int revision = -1, pointCount = -1, strokeCount = -1;
        private bool invalid = true;

        public void Invalidate() { invalid = true; }

        public void Draw(MeadowBrushDraft draft, Collider surface)
        {
            if (previewSurface != surface) { previewSurface = surface; invalid = true; }
            Draw(draft);
        }

        public void Draw(MeadowBrushDraft draft)
        {
            if (Event.current == null || Event.current.type != EventType.Repaint || draft == null) return;
            DrawImmediate(draft);
        }

        internal void DrawImmediate(MeadowBrushDraft draft)
        {
            if (draft == null) return;
            int count = 0;
            foreach (var stroke in draft.strokes) count += stroke.points.Count;
            if (invalid || source != draft || revision != draft.revision || pointCount != count
                || strokeCount != draft.strokes.Count)
            {
                Rebuild(draft, count);
                source = draft; revision = draft.revision; pointCount = count;
                strokeCount = draft.strokes.Count; invalid = false;
            }
            if (triangles.Count == 0) return;
            if (material == null)
            {
                Shader stencilShader = Shader.Find("Hidden/Meadow/DraftPreview");
                if (stencilShader != null)
                {
                    material = new Material(stencilShader) { hideFlags = HideFlags.HideAndDontSave };
                }
                else
                {
                    Shader fallback = Shader.Find("Hidden/Internal-Colored");
                    if (fallback == null) return;
                    material = new Material(fallback) { hideFlags = HideFlags.HideAndDontSave };
                    material.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
                    material.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
                    material.SetInt("_Cull", (int)CullMode.Off);
                    material.SetInt("_ZWrite", 0);
                    material.SetInt("_ZTest", (int)CompareFunction.LessEqual);
                }
            }
            if (material.passCount >= 2)
            {
                if (material.SetPass(0)) Graphics.DrawMeshNow(mesh, Matrix4x4.identity);
                if (material.SetPass(1)) Graphics.DrawMeshNow(mesh, Matrix4x4.identity);
            }
            else if (material.SetPass(0))
            {
                Graphics.DrawMeshNow(mesh, Matrix4x4.identity);
            }
        }

        private void Rebuild(MeadowBrushDraft draft, int total)
        {
            vertices.Clear(); colors.Clear(); triangles.Clear();
            if (mesh == null)
            {
                mesh = new Mesh { name = "Meadow draft preview", hideFlags = HideFlags.HideAndDontSave };
                mesh.MarkDynamic();
            }
            mesh.Clear();
            if (total == 0) return;
            bool conform = previewSurface != null && previewSurface.enabled && previewSurface.gameObject.activeInHierarchy;
            int sides = conform ? ConformingSides : OffscreenSides;
            int maxPatches = conform ? 2400 : MaximumPatches;
            int stride = Mathf.Max(1, Mathf.CeilToInt(total / (maxPatches * 0.5f)));
            int budgetPerSample = Mathf.Max(1, maxPatches / Mathf.CeilToInt(total / (float)stride));
            int global = 0;
            // Draw newest strokes first so with the 2-pass stencil shader, newer erase/height strokes cleanly take precedence without alpha stacking.
            for (int s = draft.strokes.Count - 1; s >= 0; s--)
            {
                var stroke = draft.strokes[s];
                int count = stroke.points.Count;
                if (count == 0) continue;
                var tail = stroke.points[count - 1];
                if (triangles.Count / (sides * 3) < maxPatches)
                    Patch(tail.position, tail.normal, stroke.radius, tail.mode, sides, conform);
                int first = (stride - global % stride) % stride;
                if (first < count)
                {
                    int lastIndex = first + ((count - 1 - first) / stride) * stride;
                    for (int i = lastIndex; i >= first && triangles.Count / (sides * 3) < maxPatches - 1; i -= stride)
                    {
                        var point = stroke.points[i];
                        var previous = stroke.points[Mathf.Max(0, i - stride)];
                        float distance = Vector3.Distance(previous.position, point.position);
                        if (i > first && distance < Mathf.Max(0.02f, stroke.radius * 0.1f)) continue;
                        int steps = Mathf.Clamp(Mathf.CeilToInt(distance / Mathf.Max(0.1f, stroke.radius * 0.65f)),
                            1, budgetPerSample);
                        for (int step = steps; step >= 1 && triangles.Count / (sides * 3) < maxPatches - 1; step--)
                        {
                            float t = step / (float)steps;
                            Patch(Vector3.Lerp(previous.position, point.position, t),
                                Vector3.Lerp(previous.normal, point.normal, t), stroke.radius, point.mode, sides, conform);
                        }
                    }
                }
                global += count;
            }
            mesh.SetVertices(vertices); mesh.SetColors(colors); mesh.SetTriangles(triangles, 0, true);
        }

        private void Patch(Vector3 position, Vector3 normal, float radius, int mode, int sides, bool conform)
        {
            normal = normal.sqrMagnitude > 0.01f ? normal.normalized : Vector3.up;
            Vector3 right = Vector3.Cross(normal, Mathf.Abs(normal.y) < 0.95f ? Vector3.up : Vector3.forward).normalized;
            Vector3 forward = Vector3.Cross(normal, right);
            float lift = conform ? 0.07f : 0.045f;
            Vector3 center = position + normal * lift;
            // Flat uniform 0/1 alpha (0 = untouched, 1 = painted at one consistent visual opacity).
            Color32 color = mode == 1 ? new Color32(245, 72, 52, 128)
                : mode == 2 ? new Color32(245, 190, 45, 128) : new Color32(48, 220, 105, 128);
            int start = vertices.Count;
            vertices.Add(center); colors.Add(color);
            float rayHeight = Mathf.Max(radius * 1.1f, 1.5f);
            float maxRayDistance = Mathf.Max(radius * 2.4f, 4f);
            float maxDeltaY = Mathf.Max(radius * 1.4f, 2.5f);
            for (int i = 0; i < sides; i++)
            {
                float angle = i * Mathf.PI * 2 / sides;
                Vector3 sample = position + (right * Mathf.Cos(angle) + forward * Mathf.Sin(angle)) * radius;
                Vector3 rim = sample + normal * lift;
                if (conform)
                {
                    var ray = new Ray(sample + normal * (rayHeight * 0.5f) + Vector3.up * (rayHeight * 0.5f), Vector3.down);
                    if (previewSurface.Raycast(ray, out RaycastHit hit, maxRayDistance)
                        && Mathf.Abs(hit.point.y - position.y) <= maxDeltaY)
                        rim = hit.point + hit.normal * lift;
                }
                vertices.Add(rim);
                colors.Add(color);
                triangles.Add(start); triangles.Add(start + 1 + i); triangles.Add(start + 1 + (i + 1) % sides);
            }
        }

        public void Dispose()
        {
            if (mesh != null) Object.DestroyImmediate(mesh);
            if (material != null) Object.DestroyImmediate(material);
            mesh = null; material = null; source = null; previewSurface = null; invalid = true;
            vertices.Clear(); colors.Clear(); triangles.Clear();
        }
    }
}
