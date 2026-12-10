using UnityEngine;
#if VRC_SDK_VRCSDK3
using VRC.SDKBase;
#endif

namespace MeadowGrass
{
    /// <summary>
    /// Place unlimited local gust / vortex wind zones anywhere in a scene.
    /// Automatically collected by MeadowEnvironmentController (Top-8 nearest active zones stream to the GPU).
    /// Implements VRC.SDKBase.IEditorOnly under VRChat SDK so it adds zero Udon VMs and zero upload warnings,
    /// while its GameObject Transform continues driving live moving/rotating wind at runtime.
    /// </summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("Meadow Grass/Meadow Gust Zone")]
    public sealed class MeadowGustZone : MonoBehaviour
#if VRC_SDK_VRCSDK3
        , IEditorOnly
#endif
    {
        [Tooltip("Wind influence radius in meters.")]
        [Range(0.5f, 120f)] public float radius = 14f;
        [Tooltip("Directional wind force inside this zone.")]
        [Range(0f, 3f)] public float strength = 1.15f;
        [Tooltip("Vortex swirl force (positive = counter-clockwise, negative = clockwise).")]
        [Range(-3f, 3f)] public float swirl = 0.2f;
        [Tooltip("Gust wave pulse speed.")]
        [Range(0f, 6f)] public float pulseSpeed = 1.4f;
        [Tooltip("Gust wave pulse modulation depth (0 = steady, 1 = full pulsing).")]
        [Range(0f, 1f)] public float pulseAmount = 0.45f;
        [Tooltip("When enabled, rotate this GameObject (blue +Z arrow) to aim the wind direction.")]
        public bool useTransformForward = true;
        [Tooltip("Manual wind direction in world degrees (0 = +Z, 90 = +X) when Use Transform Forward is off.")]
        [Range(0f, 360f)] public float directionDegrees = 65f;

        public Vector2 ResolvedDirectionXZ()
        {
            if (useTransformForward)
            {
                Vector3 fwd = transform.forward;
                Vector2 xz = new Vector2(fwd.x, fwd.z);
                if (xz.sqrMagnitude > 1e-6f) return xz.normalized;
            }
            float rad = directionDegrees * Mathf.Deg2Rad;
            return new Vector2(Mathf.Sin(rad), Mathf.Cos(rad));
        }

        private void OnDrawGizmos()
        {
            DrawWindGizmo(false);
        }

        private void OnDrawGizmosSelected()
        {
            DrawWindGizmo(true);
        }

        private void DrawWindGizmo(bool selected)
        {
            float r = Mathf.Max(0.5f, radius);
            Vector3 c = transform.position;
            Gizmos.color = selected ? new Color(0.25f, 0.90f, 1.0f, 0.95f) : new Color(0.25f, 0.82f, 0.95f, 0.40f);
            const int segments = 36;
            Vector3 prev = c + new Vector3(r, 0f, 0f);
            for (int i = 1; i <= segments; i++)
            {
                float a = (i / (float)segments) * Mathf.PI * 2f;
                Vector3 next = c + new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r);
                Gizmos.DrawLine(prev, next);
                prev = next;
            }

            Vector2 dir = ResolvedDirectionXZ();
            Vector3 fwd = new Vector3(dir.x, 0f, dir.y);
            Vector3 right = new Vector3(fwd.z, 0f, -fwd.x);
            float arrowLen = Mathf.Min(r * 0.72f, Mathf.Max(2f, strength * 3.5f));
            Vector3 tip = c + fwd * arrowLen;
            Gizmos.color = selected ? new Color(1.0f, 0.88f, 0.30f, 0.95f) : new Color(1.0f, 0.88f, 0.30f, 0.50f);
            Gizmos.DrawLine(c, tip);
            Gizmos.DrawLine(tip, tip - fwd * (arrowLen * 0.25f) + right * (arrowLen * 0.16f));
            Gizmos.DrawLine(tip, tip - fwd * (arrowLen * 0.25f) - right * (arrowLen * 0.16f));

            if (Mathf.Abs(swirl) > 0.05f)
            {
                Gizmos.color = selected ? new Color(0.45f, 1.0f, 0.72f, 0.9f) : new Color(0.45f, 1.0f, 0.72f, 0.35f);
                float sr = r * 0.45f;
                float sign = swirl >= 0f ? 1f : -1f;
                Vector3 sp = c + new Vector3(sr, 0.08f, 0f);
                for (int i = 1; i <= 14; i++)
                {
                    float a = sign * (i / 14f) * Mathf.PI * 1.35f;
                    Vector3 sn = c + new Vector3(Mathf.Cos(a) * sr, 0.08f, Mathf.Sin(a) * sr);
                    Gizmos.DrawLine(sp, sn);
                    sp = sn;
                }
            }
        }
    }
}
