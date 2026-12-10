using UnityEngine;

namespace MeadowGrass.Editor
{
    public static class MeadowWindPresets
    {
        public static void Apply(Material material, int preset)
        {
            if (material == null) return;
            SetFloat(material, "_AutoGustEnabled", 1);
            SetFloat(material, "_AutoGustStrength", preset == 0 ? 0.4f : preset == 2 ? 1.2f : 0.8f);
            SetFloat(material, "_AutoGustScale", preset == 0 ? 24 : preset == 2 ? 56 : 36);
            SetFloat(material, "_AutoGustSpeed", preset == 0 ? 3 : preset == 2 ? 10 : 6);
            SetFloat(material, "_AutoGustDensity", preset == 0 ? 0.3f : preset == 2 ? 0.6f : 0.45f);
            SetFloat(material, "_AutoGustInterval", preset == 0 ? 14 : preset == 2 ? 6 : 9);
            SetFloat(material, "_AutoGustVariation", preset == 0 ? 0.15f : preset == 2 ? 0.4f : 0.3f);
            SetFloat(material, "_WindStrength", preset == 2 ? 0.28f : 0.14f);
            SetFloat(material, "_GustStrength", 0.1f);
            SetFloat(material, "_WindSpeed", 1);
            SetFloat(material, "_FlutterStrength", 0.018f);
        }

        private static void SetFloat(Material material, string property, float value)
        {
            if (material.HasProperty(property)) material.SetFloat(property, value);
        }
    }
}
