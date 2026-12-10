using UnityEngine;

namespace MeadowGrass.Editor
{
    public static class MeadowShapePresets
    {
        // Shape changes never replace root positions, seeds, colors or the selected lighting style.
        public static void Apply(MeadowPaintData data, int preset)
        {
            if (data == null || data.settings == null) return;
            var s = data.settings;
            s.plumes = preset == 3;
            s.bladesPerTuft = 14;
            s.tuftRadius = 0.22f;
            s.height = preset == 1 ? new Vector2(0.75f, 1.35f) : preset == 2 ? new Vector2(0.30f, 0.58f) : new Vector2(0.45f, 0.85f);
            s.width = preset == 2 ? new Vector2(0.020f, 0.034f) : new Vector2(0.011f, 0.020f);
            s.segments = preset == 1 ? 5 : 4;
            Material m = data.material;
            if (m == null) return;
            SetFloat(m, "_HeightScale", 1); SetFloat(m, "_WidthScale", 1);
            SetFloat(m, "_Bend", preset == 1 ? 0.62f : preset == 2 ? 0.35f : 0.48f);
            SetFloat(m, "_TipDroop", preset == 1 ? 0.50f : preset == 2 ? 0.28f : 0.36f);
            SetFloat(m, "_SideCurve", preset == 2 ? 0.16f : 0.18f);
            SetFloat(m, "_BladeTwist", preset == 2 ? 0.35f : 0.28f);
            SetFloat(m, "_BladeTaper", preset == 2 ? 0.65f : 0.85f);
            SetFloat(m, "_ClumpCoherence", 0.55f);
            SetFloat(m, "_InterleavedDirections", 0.78f);
            SetFloat(m, "_BladeRoundness", 0.55f);
            SetFloat(m, "_PlumeVariation", 0); SetFloat(m, "_PlumeArch", 0);
            SetFloat(m, "_MeadowPlumesActive", s.plumes ? 1f : 0f);
            if (preset == 3)
            {
                s.plumeStyle = 1;
                s.compactPlumes = true;
                s.height = new Vector2(0.60f, 1.08f); s.width = new Vector2(0.011f, 0.020f); s.segments = 5;
                SetFloat(m, "_MeadowPlumeStyle", 1f);
                SetFloat(m, "_Bend", 0.48f); SetFloat(m, "_TipDroop", 0.36f);
                SetFloat(m, "_PlumeDensity", 0.26f); SetFloat(m, "_CrownCluster", 0.68f);
                SetFloat(m, "_PlumeWidth", 0.095f);
                SetFloat(m, "_PlumeLength", 0.34f); SetFloat(m, "_PlumeHeight", 1.18f); SetFloat(m, "_PlumeFeather", 0.88f);
                SetFloat(m, "_PlumeVariation", 0.80f); SetFloat(m, "_PlumeArch", 0.80f);
            }
            MeadowGrassShaderGUI.ValidateMaterialSettings(m);
        }

        public static void ApplySilverMeadow(MeadowPaintData data)
        {
            if (data == null || data.settings == null || data.material == null) return;
            Apply(data, 3);
            var s = data.settings;
            s.height = new Vector2(0.76f, 1.32f);
            s.width = new Vector2(0.011f, 0.020f);
            s.bladesPerTuft = 14;
            s.tuftRadius = 0.22f;
            Material m = data.material;
            SetFloat(m, "_Bend", 0.52f); SetFloat(m, "_TipDroop", 0.42f);
            SetFloat(m, "_SideCurve", 0.20f); SetFloat(m, "_BladeTwist", 0.35f);
            SetFloat(m, "_BladeTaper", 0.88f); SetFloat(m, "_ClumpCoherence", 0.60f);
            SetFloat(m, "_InterleavedDirections", 0.82f);
            SetFloat(m, "_BladeRoundness", 0.68f);
            SetFloat(m, "_PlumeDensity", 0.28f); SetFloat(m, "_CrownCluster", 0.65f);
            SetFloat(m, "_PlumeWidth", 0.096f);
            SetFloat(m, "_PlumeLength", 0.35f); SetFloat(m, "_PlumeHeight", 1.20f);
            SetFloat(m, "_PlumeFeather", 0.88f);
            SetFloat(m, "_PlumeVariation", 0.82f); SetFloat(m, "_PlumeArch", 0.80f);
            SetColor(m, "_RootColor", new Color(0.035f, 0.085f, 0.045f));
            SetColor(m, "_TipColor", new Color(0.24f, 0.36f, 0.16f));
            SetColor(m, "_DryColor", new Color(0.50f, 0.46f, 0.28f));
            SetColor(m, "_PlumeColor", new Color(0.95f, 0.94f, 0.89f));
            SetFloat(m, "_DryAmount", 0.12f); SetFloat(m, "_ColorVariation", 0.15f);
            SetFloat(m, "_PatchSize", 14); SetFloat(m, "_GradientPower", 1.12f);
            SetFloat(m, "_Roughness", 0.54f); SetFloat(m, "_ReflectionStrength", 0.50f);
            SetFloat(m, "_Translucency", 0.82f); SetFloat(m, "_TranslucencyPower", 2.6f);
            SetFloat(m, "_Specular", 0.14f); SetFloat(m, "_SpecularPower", 18);
            SetFloat(m, "_RootOcclusion", 0.24f);
            MeadowGrassShaderGUI.ValidateMaterialSettings(m);
        }

        private static void SetFloat(Material material, string property, float value)
        {
            if (material.HasProperty(property)) material.SetFloat(property, value);
        }

        private static void SetColor(Material material, string property, Color value)
        {
            if (material.HasProperty(property)) material.SetColor(property, value);
        }

        public static void ApplyReferenceLighting(Material material)
        {
            if (material == null || !material.HasProperty("_ThinLeafTransmission")) return;
            material.SetFloat("_InterleavedDirections", 0.78f);
            material.SetFloat("_DistanceRoughness", 0.88f);
            material.SetFloat("_DistanceSpecularFade", 0.65f);
            material.SetFloat("_LightingDistanceStart", 18);
            material.SetFloat("_LightingDistanceEnd", 110);
            material.SetFloat("_SpecularAntialiasing", 0.35f);
            material.SetFloat("_ThinLeafTransmission", 0.82f);
            material.SetFloat("_LeafThickness", 0.24f);
            material.SetFloat("_TransmissionDistortion", 0.22f);
            material.SetFloat("_TransmissionShadow", 0.82f);
            material.SetColor("_TransmissionTint", new Color(1, 0.94f, 0.68f));
        }
    }
}
