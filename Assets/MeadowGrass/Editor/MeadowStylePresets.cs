using UnityEditor;
using UnityEngine;

namespace MeadowGrass.Editor
{
    public enum MeadowStylePreset
    {
        StylizedGenshin = 0,
        RealisticTsushima = 1
    }

    /// <summary>
    /// 12 Curated Botanical & Landscape Biome Presets.
    /// Grouped into 3 categories: Realistic (4), Painterly Stylized (4), Fantasy & Landforms (4).
    /// </summary>
    public enum MeadowBiomePreset
    {
        // Tab 1: Natural Realistic (4)
        SilverPampas = 0,
        CrimsonSpiderLily = 1,
        WindSweptSedge = 2,
        AutumnMarshReed = 3,

        // Tab 2: Painterly Stylized (4)
        PastoralWildflower = 4,
        SunlitHillside = 5,
        BreezyCelMeadow = 6,
        VelvetCloudSlope = 7,

        // Tab 3: Fantasy & Signature Landforms (4)
        GoldenHighland = 8,
        TwilightBluebloom = 9,
        ManicuredLawn = 10,
        ArcticTundra = 11
    }

    public static class MeadowStylePresets
    {
        public static void Apply(Material grassMaterial, MeadowStylePreset preset, MeadowPaintData paintData = null)
        {
            Apply(grassMaterial, preset, paintData, null);
        }

        public static void Apply(Material grassMaterial, MeadowStylePreset preset, Material coverMaterial, MeadowPaintData paintData)
        {
            Apply(grassMaterial, preset, paintData, coverMaterial);
        }

        public static void Apply(Material grassMaterial, MeadowStylePreset preset, MeadowPaintData paintData, Material coverMaterial)
        {
            if (grassMaterial == null) return;
            if (preset == MeadowStylePreset.StylizedGenshin) ApplyStylizedInternal(grassMaterial);
            else ApplyRealisticInternal(grassMaterial);

            FinalizeApply(grassMaterial, paintData, coverMaterial);
        }

        public static void ApplyStylized(Material grassMaterial, MeadowPaintData paintData = null)
        {
            Apply(grassMaterial, MeadowStylePreset.StylizedGenshin, paintData, null);
        }

        public static void ApplyStylized(Material grassMaterial, MeadowPaintData paintData, Material coverMaterial)
        {
            Apply(grassMaterial, MeadowStylePreset.StylizedGenshin, paintData, coverMaterial);
        }

        public static void ApplyRealistic(Material grassMaterial, MeadowPaintData paintData = null)
        {
            Apply(grassMaterial, MeadowStylePreset.RealisticTsushima, paintData, null);
        }

        public static void ApplyRealistic(Material grassMaterial, MeadowPaintData paintData, Material coverMaterial)
        {
            Apply(grassMaterial, MeadowStylePreset.RealisticTsushima, paintData, coverMaterial);
        }

        /// <summary>
        /// Applies one of the 12 curated botanical biome presets (dual-layer fine-blade morphology + high-res botanical crowns + calibrated lighting).
        /// Call Rebuild after this when paintData is provided so template geometry updates cleanly.
        /// </summary>
        public static void ApplyBiome(MeadowPaintData paintData, MeadowBiomePreset biome, Material coverMaterial = null)
        {
            if (paintData == null || paintData.material == null) return;
            Material m = paintData.material;
            MeadowPaintSettings s = paintData.settings;
            s.reduceDistantBlades = true;
            s.compactPlumes = true;
            s.simplifyShadowGeometry = true;
            s.shadowSegments = 1;
            s.alignment = 0.38f;
            s.clumpSize = 2.6f;

            // Reset shape & scale overrides so switching between any two biomes in any order stays deterministic.
            SetFloat(m, "_HeightScale", 1f);
            SetFloat(m, "_WidthScale", 1f);
            SetFloat(m, "_SideCurve", 0.12f);
            SetFloat(m, "_BladeTwist", 0.30f);
            SetFloat(m, "_ClumpCoherence", 0.55f);

            switch (biome)
            {
                // =====================================================================
                // TAB 1: NATURAL REALISTIC (4)
                // =====================================================================
                case MeadowBiomePreset.SilverPampas:
                    // Lush fine-blade emerald sea + clustered drifts of silky weeping white pampas plumes.
                    ApplyRealisticInternal(m);
                    s.nearShadows = true;
                    s.plumes = true;
                    s.plumeStyle = 1;
                    s.bladesPerTuft = 14;
                    s.tuftRadius = 0.22f;
                    s.segments = 5;
                    s.height = new Vector2(0.56f, 1.02f);
                    s.width = new Vector2(0.011f, 0.020f);
                    SetColor(m, "_RootColor", new Color(0.020f, 0.072f, 0.028f, 1f));
                    SetColor(m, "_TipColor", new Color(0.18f, 0.38f, 0.088f, 1f));
                    SetColor(m, "_DryColor", new Color(0.48f, 0.44f, 0.22f, 1f));
                    SetFloat(m, "_DryAmount", 0.08f);
                    SetFloat(m, "_Bend", 0.48f);
                    SetFloat(m, "_TipDroop", 0.36f);
                    SetFloat(m, "_SideCurve", 0.18f);
                    SetFloat(m, "_InterleavedDirections", 0.82f);
                    SetColor(m, "_PlumeColor", new Color(0.97f, 0.96f, 0.92f, 1f));
                    SetFloat(m, "_PlumeDensity", 0.28f);
                    SetFloat(m, "_CrownCluster", 0.56f);
                    SetFloat(m, "_PlumeWidth", 0.105f);
                    SetFloat(m, "_PlumeLength", 0.36f);
                    SetFloat(m, "_PlumeHeight", 1.18f);
                    SetFloat(m, "_PlumeFeather", 0.88f);
                    SetFloat(m, "_PlumeVariation", 0.82f);
                    SetFloat(m, "_PlumeArch", 0.86f);
                    SetFloat(m, "_CrownEmission", 0f);
                    SetFloat(m, "_LeafVeinStrength", 0.50f);
                    SetFloat(m, "_BladeSilkSheen", 0.42f);
                    SetColor(m, "_BladeSilkColor", new Color(0.98f, 0.97f, 0.90f, 1f));
                    SetFloat(m, "_ShadowTintStrength", 0.34f);
                    SetColor(m, "_ShadowTintColor", new Color(0.12f, 0.20f, 0.25f, 1f));
                    BindCC0ReedBladeTexture(m);
                    break;

                case MeadowBiomePreset.CrimsonSpiderLily:
                    // Deep misty forest-emerald fine grass + clustered 3D recurved crimson spider lilies.
                    ApplyRealisticInternal(m);
                    s.nearShadows = true;
                    s.plumes = true;
                    s.plumeStyle = 2;
                    s.bladesPerTuft = 14;
                    s.tuftRadius = 0.22f;
                    s.segments = 5;
                    s.height = new Vector2(0.34f, 0.66f);
                    s.width = new Vector2(0.011f, 0.019f);
                    SetColor(m, "_RootColor", new Color(0.016f, 0.072f, 0.036f, 1f));
                    SetColor(m, "_TipColor", new Color(0.11f, 0.32f, 0.115f, 1f));
                    SetColor(m, "_DryColor", new Color(0.18f, 0.34f, 0.16f, 1f));
                    SetFloat(m, "_DryAmount", 0.04f);
                    SetFloat(m, "_InterleavedDirections", 0.80f);
                    SetColor(m, "_PlumeColor", new Color(0.96f, 0.075f, 0.068f, 1f));
                    SetFloat(m, "_PlumeDensity", 0.34f);
                    SetFloat(m, "_CrownCluster", 0.52f);
                    SetFloat(m, "_PlumeWidth", 0.092f);
                    SetFloat(m, "_PlumeLength", 0.35f);
                    SetFloat(m, "_PlumeHeight", 1.24f);
                    SetFloat(m, "_PlumeFeather", 0.82f);
                    SetFloat(m, "_PlumeVariation", 0.68f);
                    SetFloat(m, "_PlumeArch", 0.84f);
                    SetFloat(m, "_CrownEmission", 0.26f);
                    SetColor(m, "_TransmissionTint", new Color(0.55f, 0.92f, 0.45f, 1f));
                    SetFloat(m, "_LeafVeinStrength", 0.45f);
                    SetFloat(m, "_BladeSilkSheen", 0.38f);
                    SetColor(m, "_BladeSilkColor", new Color(0.76f, 0.94f, 0.84f, 1f));
                    SetFloat(m, "_ShadowTintStrength", 0.42f);
                    SetColor(m, "_ShadowTintColor", new Color(0.08f, 0.16f, 0.22f, 1f));
                    BindCC0ReedBladeTexture(m);
                    break;

                case MeadowBiomePreset.WindSweptSedge:
                    // Pure-blade 0-discard Early-Z: slender flowing autumn sedge, deep cool root bed, warm champagne silk sheen.
                    ApplyRealisticInternal(m);
                    s.nearShadows = true;
                    s.plumes = false;
                    s.plumeStyle = 0;
                    s.bladesPerTuft = 15;
                    s.tuftRadius = 0.23f;
                    s.segments = 5;
                    s.height = new Vector2(0.76f, 1.38f);
                    s.width = new Vector2(0.009f, 0.017f);
                    SetColor(m, "_RootColor", new Color(0.014f, 0.026f, 0.026f, 1f));
                    SetColor(m, "_TipColor", new Color(0.16f, 0.19f, 0.115f, 1f));
                    SetColor(m, "_DryColor", new Color(0.38f, 0.31f, 0.16f, 1f));
                    SetFloat(m, "_DryAmount", 0.14f);
                    SetFloat(m, "_GradientPower", 1.85f);
                    SetFloat(m, "_Bend", 0.72f);
                    SetFloat(m, "_TipDroop", 0.54f);
                    SetFloat(m, "_SideCurve", 0.22f);
                    SetFloat(m, "_InterleavedDirections", 0.88f);
                    SetFloat(m, "_BladeRoundness", 0.85f);
                    SetFloat(m, "_BladeTaper", 0.88f);
                    SetFloat(m, "_RootOcclusion", 0.10f);
                    SetFloat(m, "_Roughness", 0.34f);
                    SetFloat(m, "_RoughnessGradient", 0.96f);
                    SetFloat(m, "_LeafVeinStrength", 0.62f);
                    SetFloat(m, "_BladeSilkSheen", 1.55f);
                    SetColor(m, "_BladeSilkColor", new Color(1.0f, 0.90f, 0.64f, 1f));
                    SetFloat(m, "_ShadowTintStrength", 0.65f);
                    SetColor(m, "_ShadowTintColor", new Color(0.08f, 0.13f, 0.22f, 1f));
                    SetFloat(m, "_WindSheen", 0.58f);
                    SetColor(m, "_WindSheenColor", new Color(1.0f, 0.88f, 0.58f, 1f));
                    SetFloat(m, "_Translucency", 0.62f);
                    SetColor(m, "_TransmissionTint", new Color(0.95f, 0.82f, 0.45f, 1f));
                    SetFloat(m, "_PlumeDensity", 0f);
                    SetFloat(m, "_CrownEmission", 0f);
                    SetFloat(m, "_WindStrength", 0.34f);
                    SetFloat(m, "_GustStrength", 0.76f);
                    SetFloat(m, "_CloudShadowStrength", 0.24f);
                    SetFloat(m, "_CloudShadowScale", 24f);
                    SetFloat(m, "_CloudShadowSpeed", 1.8f);
                    BindCC0ReedBladeTexture(m);
                    break;

                case MeadowBiomePreset.AutumnMarshReed:
                    // Chest-high windswept autumn reeds + organic drifts of sunlit silver-ivory reed plumes.
                    ApplyRealisticInternal(m);
                    s.nearShadows = true;
                    s.plumes = true;
                    s.plumeStyle = 1;
                    s.bladesPerTuft = 14;
                    s.tuftRadius = 0.23f;
                    s.segments = 5;
                    s.height = new Vector2(0.92f, 1.54f);
                    s.width = new Vector2(0.012f, 0.021f);
                    SetColor(m, "_RootColor", new Color(0.026f, 0.044f, 0.030f, 1f));
                    SetColor(m, "_TipColor", new Color(0.28f, 0.29f, 0.175f, 1f));
                    SetColor(m, "_DryColor", new Color(0.54f, 0.46f, 0.30f, 1f));
                    SetFloat(m, "_DryAmount", 0.36f);
                    SetFloat(m, "_RootOcclusion", 0.14f);
                    SetFloat(m, "_Roughness", 0.56f);
                    SetFloat(m, "_BladeStiffness", 1.20f);
                    SetFloat(m, "_Bend", 0.52f);
                    SetFloat(m, "_TipDroop", 0.44f);
                    SetFloat(m, "_InterleavedDirections", 0.82f);
                    SetColor(m, "_PlumeColor", new Color(0.90f, 0.88f, 0.82f, 1f));
                    SetFloat(m, "_PlumeDensity", 0.30f);
                    SetFloat(m, "_CrownCluster", 0.48f);
                    SetFloat(m, "_PlumeWidth", 0.102f);
                    SetFloat(m, "_PlumeLength", 0.36f);
                    SetFloat(m, "_PlumeHeight", 1.18f);
                    SetFloat(m, "_PlumeFeather", 0.88f);
                    SetFloat(m, "_PlumeArch", 0.86f);
                    SetFloat(m, "_CrownEmission", 0f);
                    SetFloat(m, "_LeafVeinStrength", 0.55f);
                    SetFloat(m, "_BladeSilkSheen", 0.72f);
                    SetColor(m, "_BladeSilkColor", new Color(0.94f, 0.92f, 0.82f, 1f));
                    SetFloat(m, "_ShadowTintStrength", 0.50f);
                    SetColor(m, "_ShadowTintColor", new Color(0.10f, 0.14f, 0.20f, 1f));
                    BindCC0ReedBladeTexture(m);
                    break;

                // =====================================================================
                // TAB 2: PAINTERLY STYLIZED (4)
                // =====================================================================
                case MeadowBiomePreset.PastoralWildflower:
                    // Shadow-free upward gouache normals + 3-hue emerald/chartreuse/teal washes + patch-grouped multi-blossom wildflowers.
                    ApplyStylizedInternal(m);
                    s.nearShadows = false;
                    s.plumes = true;
                    s.plumeStyle = 3;
                    s.bladesPerTuft = 14;
                    s.tuftRadius = 0.23f;
                    s.segments = 4;
                    s.height = new Vector2(0.28f, 0.54f);
                    s.width = new Vector2(0.018f, 0.032f);
                    SetColor(m, "_RootColor", new Color(0.045f, 0.19f, 0.095f, 1f));
                    SetColor(m, "_TipColor", new Color(0.28f, 0.60f, 0.185f, 1f));
                    SetColor(m, "_DryColor", new Color(0.52f, 0.68f, 0.19f, 1f));
                    SetFloat(m, "_DryAmount", 0.04f);
                    SetFloat(m, "_PatchSize", 6.5f);
                    SetFloat(m, "_MacroColorMix", 0.75f);
                    SetFloat(m, "_StylizedColorMix", 0.92f);
                    SetColor(m, "_StylizedWarmColor", new Color(0.56f, 0.76f, 0.17f, 1f));
                    SetColor(m, "_StylizedCoolColor", new Color(0.06f, 0.36f, 0.34f, 1f));
                    SetFloat(m, "_NormalBlend", 0.08f);
                    SetFloat(m, "_ShadowStrength", 0.15f);
                    SetFloat(m, "_RootOcclusion", 0.48f);
                    SetFloat(m, "_LightWrap", 0.65f);
                    SetFloat(m, "_NPRBands", 2f);
                    SetFloat(m, "_NPRSoftness", 0.58f);
                    SetFloat(m, "_NPRThreshold", 0.42f);
                    SetColor(m, "_NPRShadowColor", new Color(0.20f, 0.46f, 0.42f, 1f));
                    SetFloat(m, "_NormalWaveStrength", 0.52f);
                    SetFloat(m, "_StylizedWindHighlight", 0.28f);
                    SetColor(m, "_StylizedWindHighlightColor", new Color(0.84f, 0.95f, 0.48f, 1f));
                    SetFloat(m, "_WindSparkle", 0.74f);
                    SetFloat(m, "_StylizedRimStrength", 0.20f);
                    SetColor(m, "_StylizedRimColor", new Color(0.96f, 0.94f, 0.66f, 1f));
                    SetFloat(m, "_Translucency", 0.28f);
                    SetColor(m, "_PlumeColor", new Color(0.98f, 0.58f, 0.72f, 1f));
                    SetFloat(m, "_PlumeDensity", 0.38f);
                    SetFloat(m, "_CrownCluster", 0.52f);
                    SetFloat(m, "_PlumeWidth", 0.060f);
                    SetFloat(m, "_PlumeLength", 0.24f);
                    SetFloat(m, "_PlumeHeight", 1.14f);
                    SetFloat(m, "_PlumeFeather", 0.75f);
                    SetFloat(m, "_PlumeVariation", 0.78f);
                    SetFloat(m, "_PlumeArch", 0.25f);
                    SetFloat(m, "_BladeStyle", 1f);
                    SetFloat(m, "_CrownColorVariation", 0.92f);
                    SetFloat(m, "_CrownEmission", 0.04f);
                    SetFloat(m, "_CanopyVariation", 0.32f);
                    break;

                case MeadowBiomePreset.SunlitHillside:
                    // Pure-blade 0-discard Early-Z: shadow-free velvet emerald slope with rolling normal wheat-waves & crisp wind sparkle.
                    ApplyStylizedInternal(m);
                    s.nearShadows = false;
                    s.plumes = false;
                    s.plumeStyle = 0;
                    s.bladesPerTuft = 14;
                    s.tuftRadius = 0.23f;
                    s.segments = 4;
                    s.height = new Vector2(0.30f, 0.58f);
                    s.width = new Vector2(0.018f, 0.032f);
                    SetColor(m, "_RootColor", new Color(0.048f, 0.20f, 0.092f, 1f));
                    SetColor(m, "_TipColor", new Color(0.30f, 0.62f, 0.175f, 1f));
                    SetColor(m, "_DryColor", new Color(0.56f, 0.70f, 0.19f, 1f));
                    SetFloat(m, "_DryAmount", 0.05f);
                    SetFloat(m, "_PatchSize", 7.0f);
                    SetFloat(m, "_MacroColorMix", 0.78f);
                    SetFloat(m, "_StylizedColorMix", 0.88f);
                    SetColor(m, "_StylizedWarmColor", new Color(0.58f, 0.78f, 0.18f, 1f));
                    SetColor(m, "_StylizedCoolColor", new Color(0.07f, 0.38f, 0.34f, 1f));
                    SetFloat(m, "_NormalBlend", 0.12f);
                    SetFloat(m, "_ShadowStrength", 0.16f);
                    SetFloat(m, "_RootOcclusion", 0.48f);
                    SetFloat(m, "_LightWrap", 0.62f);
                    SetFloat(m, "_NPRBands", 3f);
                    SetFloat(m, "_NPRSoftness", 0.50f);
                    SetColor(m, "_NPRShadowColor", new Color(0.18f, 0.44f, 0.38f, 1f));
                    SetFloat(m, "_NormalWaveStrength", 0.92f);
                    SetFloat(m, "_StylizedWindHighlight", 0.40f);
                    SetColor(m, "_StylizedWindHighlightColor", new Color(0.88f, 0.96f, 0.50f, 1f));
                    SetFloat(m, "_WindSparkle", 0.86f);
                    SetFloat(m, "_StylizedRimStrength", 0.22f);
                    SetColor(m, "_StylizedRimColor", new Color(0.96f, 0.94f, 0.62f, 1f));
                    SetFloat(m, "_Translucency", 0.32f);
                    SetFloat(m, "_PlumeDensity", 0f);
                    SetFloat(m, "_CrownEmission", 0f);
                    SetFloat(m, "_BladeStyle", 1f);
                    SetFloat(m, "_CanopyVariation", 0.28f);
                    SetFloat(m, "_CloudShadowStrength", 0.24f);
                    SetFloat(m, "_CloudShadowScale", 22f);
                    SetFloat(m, "_CloudShadowSpeed", 1.5f);
                    break;

                case MeadowBiomePreset.BreezyCelMeadow:
                    // Pure-blade 0-discard Early-Z: clean cel-gradient stylized meadow with crisp radial clumps.
                    ApplyStylizedInternal(m);
                    s.nearShadows = false;
                    s.plumes = false;
                    s.plumeStyle = 0;
                    s.bladesPerTuft = 13;
                    s.tuftRadius = 0.22f;
                    s.segments = 4;
                    s.height = new Vector2(0.32f, 0.64f);
                    s.width = new Vector2(0.020f, 0.034f);
                    SetFloat(m, "_PlumeDensity", 0f);
                    SetFloat(m, "_CrownEmission", 0f);
                    SetFloat(m, "_BladeStyle", 2f);
                    SetFloat(m, "_NormalBlend", 0.14f);
                    SetFloat(m, "_ShadowStrength", 0.22f);
                    SetFloat(m, "_RootOcclusion", 0.48f);
                    SetFloat(m, "_LeafVeinStrength", 0.14f);
                    SetFloat(m, "_CanopyVariation", 0.36f);
                    SetFloat(m, "_MacroColorMix", 0.78f);
                    SetFloat(m, "_NormalWaveStrength", 0.46f);
                    SetFloat(m, "_WindSparkle", 0.70f);
                    SetColor(m, "_RootColor", new Color(0.055f, 0.23f, 0.115f, 1f));
                    SetColor(m, "_TipColor", new Color(0.42f, 0.72f, 0.20f, 1f));
                    SetFloat(m, "_CloudShadowStrength", 0.16f);
                    SetFloat(m, "_CloudShadowScale", 24f);
                    SetFloat(m, "_CloudShadowSpeed", 1.5f);
                    break;

                case MeadowBiomePreset.VelvetCloudSlope:
                    // Pure-blade 0-discard Early-Z: shadow-free upward velvet carpet + warm sunlit horizon glow.
                    ApplyStylizedInternal(m);
                    s.nearShadows = false;
                    s.plumes = false;
                    s.plumeStyle = 0;
                    s.bladesPerTuft = 14;
                    s.tuftRadius = 0.23f;
                    s.segments = 4;
                    s.height = new Vector2(0.24f, 0.48f);
                    s.width = new Vector2(0.020f, 0.034f);
                    SetColor(m, "_RootColor", new Color(0.082f, 0.26f, 0.185f, 1f));
                    SetColor(m, "_TipColor", new Color(0.40f, 0.64f, 0.22f, 1f));
                    SetColor(m, "_DryColor", new Color(0.68f, 0.72f, 0.28f, 1f));
                    SetFloat(m, "_DryAmount", 0.08f);
                    SetFloat(m, "_PatchSize", 7.5f);
                    SetFloat(m, "_StylizedColorMix", 0.72f);
                    SetColor(m, "_StylizedWarmColor", new Color(0.68f, 0.76f, 0.24f, 1f));
                    SetColor(m, "_StylizedCoolColor", new Color(0.12f, 0.44f, 0.36f, 1f));
                    SetFloat(m, "_GradientPower", 0.85f);
                    SetFloat(m, "_NormalBlend", 0.06f);
                    SetFloat(m, "_LightWrap", 0.66f);
                    SetFloat(m, "_RootOcclusion", 0.52f);
                    SetFloat(m, "_AmbientStrength", 0.92f);
                    SetFloat(m, "_ShadowStrength", 0.12f);
                    SetFloat(m, "_NPRBands", 2f);
                    SetFloat(m, "_NPRSoftness", 0.56f);
                    SetFloat(m, "_NPRThreshold", 0.42f);
                    SetColor(m, "_NPRShadowColor", new Color(0.22f, 0.48f, 0.42f, 1f));
                    SetFloat(m, "_Translucency", 0.32f);
                    SetFloat(m, "_StylizedRimStrength", 0.34f);
                    SetFloat(m, "_StylizedRimPower", 2.2f);
                    SetColor(m, "_StylizedRimColor", new Color(1.0f, 0.94f, 0.64f, 1f));
                    SetFloat(m, "_StylizedWindHighlight", 0.42f);
                    SetColor(m, "_StylizedWindHighlightColor", new Color(0.96f, 0.94f, 0.56f, 1f));
                    SetFloat(m, "_NormalWaveStrength", 0.52f);
                    SetFloat(m, "_WindSparkle", 0.60f);
                    SetFloat(m, "_PlumeDensity", 0f);
                    SetFloat(m, "_CrownEmission", 0f);
                    SetFloat(m, "_BladeStyle", 3f);
                    SetFloat(m, "_CanopyVariation", 0.26f);
                    SetFloat(m, "_MacroColorMix", 0.85f);
                    SetFloat(m, "_GustSize", 26f);
                    SetFloat(m, "_WindStrength", 0.18f);
                    SetFloat(m, "_CloudShadowStrength", 0.22f);
                    SetFloat(m, "_CloudShadowScale", 24f);
                    SetFloat(m, "_CloudShadowSpeed", 1.4f);
                    break;

                // =====================================================================
                // TAB 3: FANTASY & SIGNATURE LANDFORMS (4)
                // =====================================================================
                case MeadowBiomePreset.GoldenHighland:
                    // Pure-blade 0-discard Early-Z: slender autumn-amber golden silk waves.
                    ApplyRealisticInternal(m);
                    s.nearShadows = true;
                    s.plumes = false;
                    s.plumeStyle = 0;
                    s.bladesPerTuft = 14;
                    s.tuftRadius = 0.22f;
                    s.segments = 5;
                    s.height = new Vector2(0.56f, 1.08f);
                    s.width = new Vector2(0.011f, 0.020f);
                    SetColor(m, "_RootColor", new Color(0.105f, 0.072f, 0.020f, 1f));
                    SetColor(m, "_TipColor", new Color(0.58f, 0.43f, 0.125f, 1f));
                    SetColor(m, "_DryColor", new Color(0.74f, 0.56f, 0.18f, 1f));
                    SetFloat(m, "_DryAmount", 0.30f);
                    SetFloat(m, "_GradientPower", 1.16f);
                    SetFloat(m, "_InterleavedDirections", 0.82f);
                    SetFloat(m, "_Bend", 0.52f);
                    SetFloat(m, "_TipDroop", 0.40f);
                    SetFloat(m, "_PlumeDensity", 0f);
                    SetFloat(m, "_CrownEmission", 0f);
                    SetFloat(m, "_LeafVeinStrength", 0.56f);
                    SetFloat(m, "_BladeSilkSheen", 0.96f);
                    SetColor(m, "_BladeSilkColor", new Color(1.0f, 0.90f, 0.52f, 1f));
                    SetFloat(m, "_WindSheen", 0.68f);
                    SetColor(m, "_WindSheenColor", new Color(1.0f, 0.88f, 0.48f, 1f));
                    SetColor(m, "_TransmissionTint", new Color(1.0f, 0.84f, 0.34f, 1f));
                    SetFloat(m, "_ShadowTintStrength", 0.38f);
                    SetColor(m, "_ShadowTintColor", new Color(0.22f, 0.15f, 0.09f, 1f));
                    SetFloat(m, "_CloudShadowStrength", 0.24f);
                    SetFloat(m, "_CloudShadowScale", 24f);
                    SetFloat(m, "_CloudShadowSpeed", 1.7f);
                    BindCC0ReedBladeTexture(m);
                    break;

                case MeadowBiomePreset.TwilightBluebloom:
                    // Deep twilight teal grass + bioluminescent cerulean-indigo flower clusters.
                    ApplyRealisticInternal(m);
                    s.nearShadows = true;
                    s.plumes = true;
                    s.plumeStyle = 3;
                    s.bladesPerTuft = 14;
                    s.tuftRadius = 0.22f;
                    s.segments = 5;
                    s.height = new Vector2(0.38f, 0.76f);
                    s.width = new Vector2(0.011f, 0.020f);
                    SetColor(m, "_RootColor", new Color(0.016f, 0.058f, 0.092f, 1f));
                    SetColor(m, "_TipColor", new Color(0.10f, 0.25f, 0.32f, 1f));
                    SetColor(m, "_DryColor", new Color(0.16f, 0.30f, 0.48f, 1f));
                    SetFloat(m, "_DryAmount", 0.18f);
                    SetFloat(m, "_InterleavedDirections", 0.80f);
                    SetColor(m, "_PlumeColor", new Color(0.26f, 0.58f, 1.0f, 1f));
                    SetFloat(m, "_PlumeDensity", 0.36f);
                    SetFloat(m, "_CrownCluster", 0.62f);
                    SetFloat(m, "_PlumeWidth", 0.062f);
                    SetFloat(m, "_PlumeLength", 0.26f);
                    SetFloat(m, "_PlumeHeight", 1.16f);
                    SetFloat(m, "_PlumeFeather", 0.78f);
                    SetFloat(m, "_PlumeVariation", 0.72f);
                    SetFloat(m, "_PlumeArch", 0.24f);
                    SetFloat(m, "_CrownEmission", 0.74f);
                    SetColor(m, "_TransmissionTint", new Color(0.42f, 0.76f, 1.0f, 1f));
                    SetFloat(m, "_LeafVeinStrength", 0.45f);
                    SetFloat(m, "_BladeSilkSheen", 0.58f);
                    SetColor(m, "_BladeSilkColor", new Color(0.52f, 0.82f, 1.0f, 1f));
                    SetFloat(m, "_ShadowTintStrength", 0.50f);
                    SetColor(m, "_ShadowTintColor", new Color(0.08f, 0.13f, 0.28f, 1f));
                    SetColor(m, "_WindSheenColor", new Color(0.48f, 0.78f, 1.0f, 1f));
                    BindCC0ReedBladeTexture(m);
                    break;

                case MeadowBiomePreset.ManicuredLawn:
                    // Pure-blade 0-discard Early-Z: dense sheared estate turf with alternating mower roller stripes.
                    ApplyRealisticInternal(m);
                    s.nearShadows = false;
                    s.plumes = false;
                    s.plumeStyle = 0;
                    s.bladesPerTuft = 16;
                    s.tuftRadius = 0.25f;
                    s.segments = 3;
                    s.height = new Vector2(0.09f, 0.14f);
                    s.width = new Vector2(0.018f, 0.028f);
                    s.alignment = 0.68f;
                    s.clumpSize = 1.8f;
                    SetColor(m, "_RootColor", new Color(0.052f, 0.20f, 0.044f, 1f));
                    SetColor(m, "_TipColor", new Color(0.26f, 0.56f, 0.125f, 1f));
                    SetColor(m, "_DryColor", new Color(0.40f, 0.48f, 0.16f, 1f));
                    SetFloat(m, "_DryAmount", 0.02f);
                    SetFloat(m, "_ColorVariation", 0.04f);
                    SetFloat(m, "_PatchSize", 12f);
                    SetFloat(m, "_MacroColorMix", 0.50f);
                    SetFloat(m, "_GradientPower", 0.68f);
                    SetFloat(m, "_CanopyVariation", 0.08f);
                    SetFloat(m, "_BladeTaper", 0.32f);
                    SetFloat(m, "_Bend", 0.26f);
                    SetFloat(m, "_TipDroop", 0.08f);
                    SetFloat(m, "_BladeStiffness", 2.4f);
                    SetFloat(m, "_ClumpCoherence", 0.78f);
                    SetFloat(m, "_InterleavedDirections", 0.45f);
                    SetFloat(m, "_NormalBlend", 0.18f);
                    SetFloat(m, "_ShadowStrength", 0.22f);
                    SetFloat(m, "_Roughness", 0.66f);
                    SetFloat(m, "_RoughnessGradient", 0.45f);
                    SetFloat(m, "_ReflectionStrength", 0.24f);
                    SetFloat(m, "_LeafVeinStrength", 0.30f);
                    SetFloat(m, "_BladeSilkSheen", 0.22f);
                    SetColor(m, "_BladeSilkColor", new Color(0.84f, 0.98f, 0.64f, 1f));
                    SetFloat(m, "_Translucency", 0.36f);
                    SetFloat(m, "_RootOcclusion", 0.46f);
                    SetFloat(m, "_WindSheen", 0.14f);
                    SetFloat(m, "_WindStrength", 0.06f);
                    SetFloat(m, "_GustStrength", 0.16f);
                    SetFloat(m, "_FlutterStrength", 0.010f);
                    SetFloat(m, "_LawnStripeStrength", 0.78f);
                    SetFloat(m, "_LawnStripeWidth", 2.2f);
                    SetFloat(m, "_ShadowTintStrength", 0.12f);
                    SetFloat(m, "_BladeStyle", 4f);
                    SetFloat(m, "_PlumeDensity", 0f);
                    SetFloat(m, "_CrownEmission", 0f);
                    break;

                case MeadowBiomePreset.ArcticTundra:
                    // Highland mossy tundra: cushion moss pillows + russet heather + silver-sage lichen + cotton-grass puffs.
                    ApplyRealisticInternal(m);
                    s.nearShadows = false;
                    s.plumes = true;
                    s.plumeStyle = 4;
                    s.bladesPerTuft = 16;
                    s.tuftRadius = 0.26f;
                    s.segments = 4;
                    s.height = new Vector2(0.09f, 0.18f);
                    s.width = new Vector2(0.022f, 0.035f);
                    s.alignment = 0.78f;
                    s.clumpSize = 1.4f;
                    SetColor(m, "_RootColor", new Color(0.095f, 0.185f, 0.048f, 1f));
                    SetColor(m, "_TipColor", new Color(0.44f, 0.56f, 0.145f, 1f));
                    SetColor(m, "_DryColor", new Color(0.58f, 0.32f, 0.12f, 1f));
                    SetFloat(m, "_DryAmount", 0.16f);
                    SetFloat(m, "_ColorVariation", 0.18f);
                    SetFloat(m, "_PatchSize", 7.5f);
                    SetFloat(m, "_MacroColorMix", 0.85f);
                    SetFloat(m, "_StylizedColorMix", 0.62f);
                    SetColor(m, "_StylizedWarmColor", new Color(0.58f, 0.32f, 0.12f, 1f));
                    SetColor(m, "_StylizedCoolColor", new Color(0.46f, 0.58f, 0.46f, 1f));
                    SetFloat(m, "_GradientPower", 0.72f);
                    SetFloat(m, "_CanopyVariation", 0.35f);
                    SetFloat(m, "_NormalBlend", 0.12f);
                    SetFloat(m, "_ShadowStrength", 0.16f);
                    SetFloat(m, "_RootOcclusion", 0.54f);
                    SetFloat(m, "_LightWrap", 0.62f);
                    SetFloat(m, "_Roughness", 0.84f);
                    SetFloat(m, "_RoughnessGradient", 0.26f);
                    SetFloat(m, "_ReflectionStrength", 0.18f);
                    SetFloat(m, "_Translucency", 0.40f);
                    SetColor(m, "_TransmissionTint", new Color(0.86f, 0.92f, 0.42f, 1f));
                    SetFloat(m, "_LeafVeinStrength", 0.18f);
                    SetFloat(m, "_BladeSilkSheen", 0.12f);
                    SetColor(m, "_BladeSilkColor", new Color(0.88f, 0.92f, 0.76f, 1f));
                    SetFloat(m, "_ShadowTintStrength", 0.12f);
                    SetColor(m, "_ShadowTintColor", new Color(0.16f, 0.24f, 0.24f, 1f));
                    SetFloat(m, "_WindSheen", 0.16f);
                    SetFloat(m, "_WindStrength", 0.14f);
                    SetFloat(m, "_GustStrength", 0.34f);
                    SetColor(m, "_PlumeColor", new Color(0.98f, 0.97f, 0.93f, 1f));
                    SetFloat(m, "_PlumeDensity", 0.20f);
                    SetFloat(m, "_CrownCluster", 0.48f);
                    SetFloat(m, "_PlumeWidth", 0.054f);
                    SetFloat(m, "_PlumeLength", 0.22f);
                    SetFloat(m, "_PlumeHeight", 1.85f);
                    SetFloat(m, "_PlumeFeather", 0.88f);
                    SetFloat(m, "_PlumeVariation", 0.75f);
                    SetFloat(m, "_BladeStyle", 5f);
                    SetFloat(m, "_CrownEmission", 0.08f);
                    break;
            }

            EditorUtility.SetDirty(paintData);
            FinalizeApply(m, paintData, coverMaterial);
        }

        private static void FinalizeApply(Material grassMaterial, MeadowPaintData paintData, Material coverMaterial)
        {
            if (paintData != null && paintData.settings != null)
            {
                if (grassMaterial.HasProperty("_MeadowPlumesActive"))
                    grassMaterial.SetFloat("_MeadowPlumesActive", paintData.settings.plumes ? 1f : 0f);
                if (grassMaterial.HasProperty("_MeadowPlumeStyle"))
                    grassMaterial.SetFloat("_MeadowPlumeStyle", Mathf.Clamp(paintData.settings.plumeStyle, 0, 5));
                if (grassMaterial.HasProperty("_NestedLodThinning"))
                    grassMaterial.SetFloat("_NestedLodThinning", paintData.settings.reduceDistantBlades ? 1f : 0f);
            }

            grassMaterial.enableInstancing = true;
            MeadowGrassShaderGUI.ValidateMaterialSettings(grassMaterial);

            Material resolvedCover = coverMaterial;
            if (resolvedCover == null && paintData != null)
            {
                MeadowProceduralCache cache = MeadowProceduralBuilder.Cache(paintData);
                if (cache != null) resolvedCover = cache.coverMaterial;
            }
            MeadowGroundCover.Sync(grassMaterial, resolvedCover);
            EditorUtility.SetDirty(grassMaterial);
        }

        private static void ApplyStylizedInternal(Material m)
        {
            // Clean painterly cel-gradient shading: unified smooth upward normals, soft shadow tint, highlight shoulder.
            SetFloat(m, "_LightingStyle", 1f);
            SetFloat(m, "_NPRBands", 3f);
            SetFloat(m, "_NPRSoftness", 0.42f);
            SetFloat(m, "_NPRThreshold", 0.45f);
            SetColor(m, "_NPRShadowColor", new Color(0.18f, 0.44f, 0.38f, 1f));

            SetFloat(m, "_StylizedRimStrength", 0.34f);
            SetFloat(m, "_StylizedRimPower", 2.4f);
            SetColor(m, "_StylizedRimColor", new Color(0.96f, 0.96f, 0.68f, 1f));
            SetFloat(m, "_StylizedWindHighlight", 0.36f);
            SetColor(m, "_StylizedWindHighlightColor", new Color(0.86f, 0.96f, 0.52f, 1f));
            SetFloat(m, "_RoughnessGradient", 0.25f);
            SetFloat(m, "_CanopyVariation", 0.32f);
            SetFloat(m, "_MacroColorMix", 0.72f);
            SetFloat(m, "_WindSheen", 0f);
            SetColor(m, "_WindSheenColor", new Color(0.98f, 0.94f, 0.72f, 1f));
            SetFloat(m, "_LeafVeinStrength", 0.14f);
            SetFloat(m, "_BladeSilkSheen", 0f);
            SetColor(m, "_BladeSilkColor", new Color(1f, 0.94f, 0.76f, 1f));
            SetFloat(m, "_ShadowTintStrength", 0f);
            SetColor(m, "_ShadowTintColor", new Color(0.14f, 0.22f, 0.30f, 1f));
            SetFloat(m, "_CloudShadowStrength", 0f);
            SetFloat(m, "_CloudShadowScale", 42f);
            SetFloat(m, "_CloudShadowSpeed", 1.6f);
            SetFloat(m, "_CrownEmission", 0f);
            SetFloat(m, "_CrownCluster", 0f);
            SetFloat(m, "_StylizedColorMix", 0f);
            SetColor(m, "_StylizedWarmColor", new Color(0.50f, 0.70f, 0.19f, 1f));
            SetColor(m, "_StylizedCoolColor", new Color(0.11f, 0.44f, 0.36f, 1f));
            SetFloat(m, "_NormalWaveStrength", 0.42f);
            SetFloat(m, "_WindSparkle", 0.65f);
            SetFloat(m, "_LawnStripeStrength", 0f);
            SetFloat(m, "_LawnStripeWidth", 2.8f);
            SetFloat(m, "_BladeStyle", 2f);
            SetFloat(m, "_CrownColorVariation", 0f);
            SetFloat(m, "_NormalBlend", 0.16f);

            SetFloat(m, "_ThinLeafTransmission", 0f);
            SetFloat(m, "_LeafThickness", 0.35f);
            SetColor(m, "_TransmissionTint", Color.white);
            SetFloat(m, "_TransmissionDistortion", 0.25f);
            SetFloat(m, "_TransmissionShadow", 0.5f);
            SetFloat(m, "_Roughness", 0.58f);
            SetFloat(m, "_ReflectionStrength", 1.0f);
            SetFloat(m, "_Translucency", 0.34f);
            SetFloat(m, "_TranslucencyPower", 3.0f);
            SetFloat(m, "_Specular", 0.08f);
            SetFloat(m, "_SpecularPower", 18f);
            SetFloat(m, "_LightWrap", 0.56f);
            SetFloat(m, "_AmbientStrength", 0.95f);
            SetFloat(m, "_RootOcclusion", 0.48f);
            SetFloat(m, "_ShadowStrength", 0.28f);
            SetFloat(m, "_DistanceRoughness", 0.64f);
            SetFloat(m, "_DistanceSpecularFade", 0.55f);
            SetFloat(m, "_LightingDistanceStart", 12f);
            SetFloat(m, "_LightingDistanceEnd", 70f);
            SetFloat(m, "_SpecularAntialiasing", 0.55f);
            if (m.HasProperty("_MainTex")) m.SetTexture("_MainTex", null);

            SetColor(m, "_RootColor", new Color(0.08f, 0.28f, 0.125f, 1f));
            SetColor(m, "_TipColor", new Color(0.45f, 0.76f, 0.22f, 1f));
            SetColor(m, "_DryColor", new Color(0.72f, 0.72f, 0.30f, 1f));
            SetFloat(m, "_DryAmount", 0.04f);
            SetFloat(m, "_ColorVariation", 0.12f);
            SetFloat(m, "_PatchSize", 10f);
            SetFloat(m, "_GradientPower", 0.80f);
            SetColor(m, "_PlumeColor", new Color(0.96f, 0.94f, 0.86f, 1f));
            SetFloat(m, "_PlumeDensity", 0.22f);
            SetFloat(m, "_PlumeWidth", 0.085f);
            SetFloat(m, "_PlumeLength", 0.32f);
            SetFloat(m, "_PlumeHeight", 1.18f);
            SetFloat(m, "_PlumeFeather", 0.85f);
            SetFloat(m, "_PlumeVariation", 0.65f);
            SetFloat(m, "_PlumeArch", 0.65f);

            SetFloat(m, "_Bend", 0.34f);
            SetFloat(m, "_TipDroop", 0.25f);
            SetFloat(m, "_BladeRoundness", 0.45f);
            SetFloat(m, "_BladeTaper", 0.80f);
            SetFloat(m, "_InterleavedDirections", 0.55f);

            SetFloat(m, "_WindDirection", 65f);
            SetFloat(m, "_WindSpeed", 1.0f);
            SetFloat(m, "_WindStrength", 0.22f);
            SetFloat(m, "_GustStrength", 0.55f);
            SetFloat(m, "_GustSize", 18f);
            SetFloat(m, "_GustSharpness", 2.2f);
            SetFloat(m, "_WindTurbulence", 0.22f);
            SetFloat(m, "_FlutterStrength", 0.025f);
            SetFloat(m, "_BladeStiffness", 1.0f);

            SetFloat(m, "_AutoGustEnabled", 1f);
            SetFloat(m, "_AutoGustStrength", 0.75f);
            SetFloat(m, "_AutoGustScale", 34f);
            SetFloat(m, "_AutoGustSpeed", 6.5f);
            SetFloat(m, "_AutoGustDensity", 0.48f);
            SetFloat(m, "_AutoGustInterval", 9f);
            SetFloat(m, "_AutoGustVariation", 0.28f);

            SetFloat(m, "_GroundCover", 1f);
            SetFloat(m, "_CoverStart", 35f);
            SetFloat(m, "_CoverEnd", 130f);
            SetFloat(m, "_CoverStrength", 0.90f);
        }

        private static void ApplyRealisticInternal(Material m)
        {
            // Realistic PBR meadow shading: wind waves, leaf micro-veins, silk sheen, thin-leaf translucency.
            SetFloat(m, "_LightingStyle", 0f);
            SetFloat(m, "_NPRBands", 3f);
            SetFloat(m, "_NPRSoftness", 0.35f);
            SetFloat(m, "_NPRThreshold", 0.5f);
            SetColor(m, "_NPRShadowColor", new Color(0.25f, 0.40f, 0.32f, 1f));
            SetFloat(m, "_StylizedRimStrength", 0f);
            SetFloat(m, "_StylizedRimPower", 3f);
            SetColor(m, "_StylizedRimColor", new Color(1f, 1f, 0.85f, 1f));
            SetFloat(m, "_StylizedWindHighlight", 0f);
            SetColor(m, "_StylizedWindHighlightColor", new Color(0.95f, 1f, 0.72f, 1f));

            SetFloat(m, "_Roughness", 0.50f);
            SetFloat(m, "_ReflectionStrength", 0.50f);
            SetFloat(m, "_DistanceRoughness", 0.94f);
            SetFloat(m, "_DistanceSpecularFade", 0.90f);
            SetFloat(m, "_LightingDistanceStart", 10f);
            SetFloat(m, "_LightingDistanceEnd", 58f);
            SetFloat(m, "_SpecularAntialiasing", 0.80f);
            if (m.HasProperty("_MainTex")) m.SetTexture("_MainTex", null);
            SetFloat(m, "_RoughnessGradient", 0.84f);
            SetFloat(m, "_CanopyVariation", 0.72f);
            SetFloat(m, "_MacroColorMix", 0.90f);
            SetFloat(m, "_WindSheen", 0.46f);
            SetColor(m, "_WindSheenColor", new Color(0.96f, 0.88f, 0.54f, 1f));
            SetFloat(m, "_LeafVeinStrength", 0.52f);
            SetFloat(m, "_BladeSilkSheen", 0.42f);
            SetColor(m, "_BladeSilkColor", new Color(1.0f, 0.94f, 0.72f, 1f));
            SetFloat(m, "_ShadowTintStrength", 0.28f);
            SetColor(m, "_ShadowTintColor", new Color(0.12f, 0.20f, 0.28f, 1f));
            SetFloat(m, "_CloudShadowStrength", 0f);
            SetFloat(m, "_CloudShadowScale", 42f);
            SetFloat(m, "_CloudShadowSpeed", 1.6f);
            SetFloat(m, "_CrownEmission", 0f);
            SetFloat(m, "_CrownCluster", 0f);
            SetFloat(m, "_StylizedColorMix", 0f);
            SetColor(m, "_StylizedWarmColor", new Color(0.50f, 0.70f, 0.19f, 1f));
            SetColor(m, "_StylizedCoolColor", new Color(0.11f, 0.44f, 0.36f, 1f));
            SetFloat(m, "_NormalWaveStrength", 0f);
            SetFloat(m, "_WindSparkle", 0f);
            SetFloat(m, "_LawnStripeStrength", 0f);
            SetFloat(m, "_LawnStripeWidth", 2.8f);
            SetFloat(m, "_BladeStyle", 0f);
            SetFloat(m, "_CrownColorVariation", 0f);
            SetFloat(m, "_NormalBlend", 0.65f);

            SetFloat(m, "_ThinLeafTransmission", 0.86f);
            SetFloat(m, "_LeafThickness", 0.24f);
            SetColor(m, "_TransmissionTint", new Color(1.0f, 0.90f, 0.42f, 1f));
            SetFloat(m, "_TransmissionDistortion", 0.32f);
            SetFloat(m, "_TransmissionShadow", 0.78f);
            SetFloat(m, "_Translucency", 0.95f);
            SetFloat(m, "_TranslucencyPower", 2.8f);
            SetFloat(m, "_Specular", 0.15f);
            SetFloat(m, "_SpecularPower", 20f);
            SetFloat(m, "_LightWrap", 0.36f);
            SetFloat(m, "_AmbientStrength", 0.96f);
            SetFloat(m, "_RootOcclusion", 0.22f);
            SetFloat(m, "_ShadowStrength", 0.88f);

            SetColor(m, "_RootColor", new Color(0.045f, 0.125f, 0.040f, 1f));
            SetColor(m, "_TipColor", new Color(0.34f, 0.48f, 0.125f, 1f));
            SetColor(m, "_DryColor", new Color(0.64f, 0.53f, 0.24f, 1f));
            SetFloat(m, "_DryAmount", 0.18f);
            SetFloat(m, "_ColorVariation", 0.24f);
            SetFloat(m, "_PatchSize", 22f);
            SetFloat(m, "_GradientPower", 1.08f);

            SetColor(m, "_PlumeColor", new Color(0.72f, 0.64f, 0.42f, 1f));
            SetFloat(m, "_PlumeDensity", 0.14f);
            SetFloat(m, "_PlumeWidth", 0.074f);
            SetFloat(m, "_PlumeLength", 0.36f);
            SetFloat(m, "_PlumeHeight", 1.32f);
            SetFloat(m, "_PlumeFeather", 0.90f);
            SetFloat(m, "_PlumeVariation", 0.82f);
            SetFloat(m, "_PlumeArch", 0.68f);

            SetFloat(m, "_Bend", 0.46f);
            SetFloat(m, "_TipDroop", 0.35f);
            SetFloat(m, "_BladeRoundness", 0.68f);
            SetFloat(m, "_BladeTaper", 0.84f);
            SetFloat(m, "_InterleavedDirections", 0.78f);

            SetFloat(m, "_WindDirection", 65f);
            SetFloat(m, "_WindSpeed", 1.15f);
            SetFloat(m, "_WindStrength", 0.26f);
            SetFloat(m, "_GustStrength", 0.65f);
            SetFloat(m, "_GustSize", 22f);
            SetFloat(m, "_GustSharpness", 2.4f);
            SetFloat(m, "_WindTurbulence", 0.30f);
            SetFloat(m, "_FlutterStrength", 0.035f);
            SetFloat(m, "_BladeStiffness", 0.95f);

            SetFloat(m, "_AutoGustEnabled", 1f);
            SetFloat(m, "_AutoGustStrength", 1.00f);
            SetFloat(m, "_AutoGustScale", 42f);
            SetFloat(m, "_AutoGustSpeed", 8.5f);
            SetFloat(m, "_AutoGustDensity", 0.55f);
            SetFloat(m, "_AutoGustInterval", 7f);
            SetFloat(m, "_AutoGustVariation", 0.35f);

            SetFloat(m, "_GroundCover", 1f);
            SetFloat(m, "_CoverStart", 35f);
            SetFloat(m, "_CoverEnd", 130f);
            SetFloat(m, "_CoverStrength", 0.94f);
        }

        private static void BindCC0ReedBladeTexture(Material material)
        {
            if (material == null || !material.HasProperty("_MainTex")) return;
            Texture2D tex = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/MeadowGrass/Textures/Reed Blade CC0.png");
            if (tex == null)
            {
                string p = AssetDatabase.GUIDToAssetPath("e93c74a15f2d4b899e1a0f7c6b3d5208");
                if (!string.IsNullOrEmpty(p)) tex = AssetDatabase.LoadAssetAtPath<Texture2D>(p);
            }
            if (tex != null) material.SetTexture("_MainTex", tex);
        }

        private static void SetFloat(Material material, string property, float value)
        {
            if (material.HasProperty(property)) material.SetFloat(property, value);
        }

        private static void SetColor(Material material, string property, Color value)
        {
            if (material.HasProperty(property)) material.SetColor(property, value);
        }
    }
}
