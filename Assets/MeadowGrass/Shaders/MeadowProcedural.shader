Shader "Meadow/Procedural Grass (BIRP)"
{
    Properties
    {
        _PlumeColor ("Plume Color", Color) = (0.78, 0.74, 0.58, 1)
        _PlumeDensity ("Plume Tuft Fraction", Range(0, 1)) = 0.25
        _PlumeWidth ("Plume Width", Range(0.02, 0.25)) = 0.065
        _PlumeLength ("Plume Length Fraction", Range(0.1, 0.55)) = 0.38
        _PlumeHeight ("Plume Stem Height", Range(0.8, 1.6)) = 1.35
        _PlumeFeather ("Plume Feathering", Range(0, 1)) = 0.9
        _PlumeVariation ("Plume Shape Variation", Range(0, 1)) = 0
        _PlumeArch ("Plume Arch And Fullness", Range(0, 1)) = 0
        _CrownTex ("Botanical Crown Atlas", 2D) = "white" {}
        _CrownCluster ("Natural Flower Colony Clustering", Range(0, 1)) = 0
        [ToggleUI] _AutoGustEnabled ("Automatic Random Gusts", Float) = 0
        _AutoGustStrength ("Automatic Gust Strength", Range(0, 1.5)) = 0.75
        _AutoGustScale ("Automatic Gust Scale", Range(4, 160)) = 32
        _AutoGustSpeed ("Automatic Gust Travel Speed", Range(0, 20)) = 6
        _AutoGustDensity ("Automatic Gust Frequency", Range(0, 1)) = 0.45
        _AutoGustInterval ("Automatic Strength Change Period", Range(1, 40)) = 9
        _AutoGustVariation ("Automatic Direction Variation", Range(0, 1)) = 0.3
        _AutoGustSeed ("Automatic Gust Seed", Float) = 7193
        _LocalGustA ("Local Gust A Position Radius", Vector) = (0, 0, 0, 0)
        _LocalGustB ("Local Gust B Position Radius", Vector) = (0, 0, 0, 0)
        _LocalFlowA ("Local Flow A Direction Strength Swirl", Vector) = (1, 0, 0.5, 0)
        _LocalFlowB ("Local Flow B Direction Strength Swirl", Vector) = (0, 1, 0, 0.6)
        _LocalPulseSpeed ("Local Gust Pulse Speed", Range(0, 5)) = 1
        _LocalPulseAmount ("Local Gust Pulse Amount", Range(0, 1)) = 0.4
        _InteractionStrength ("Actor Bending", Range(0, 2)) = 0.8
        _InteractionHeight ("Actor Vertical Reach", Range(0.1, 3)) = 1.2
        [Enum(PBR,0,NPR,1)] _LightingStyle ("Lighting Style", Float) = 0
        _Roughness ("Roughness", Range(0.15, 1)) = 0.58
        _ReflectionStrength ("Reflection Probes", Range(0, 2)) = 1
        _DistanceRoughness ("Distant Roughness Floor", Range(0, 1)) = 0
        _DistanceSpecularFade ("Distant Highlight Reduction", Range(0, 1)) = 0
        _LightingDistanceStart ("Highlight Transition Start", Float) = 20
        _LightingDistanceEnd ("Highlight Transition End", Float) = 100
        _SpecularAntialiasing ("Highlight Filtering", Range(0, 1)) = 0
        _ThinLeafTransmission ("Thin Leaf Transmission", Range(0, 1)) = 0
        _LeafThickness ("Leaf Optical Thickness", Range(0, 2)) = 0.35
        _TransmissionTint ("Transmission Tint", Color) = (1, 1, 1, 1)
        _TransmissionDistortion ("Transmission Direction Spread", Range(0, 0.95)) = 0.25
        _TransmissionShadow ("Transmission Shadow Weight", Range(0, 1)) = 0.5
        _NPRShadowColor ("NPR Shadow Tint", Color) = (0.25, 0.40, 0.32, 1)
        _NPRBands ("NPR Light Bands", Range(2, 5)) = 3
        _NPRSoftness ("NPR Band Softness", Range(0.01, 1)) = 0.35
        _NPRThreshold ("NPR Light Threshold", Range(0, 1)) = 0.5
        _StylizedRimStrength ("Stylized Rim Light", Range(0, 2)) = 0
        _StylizedRimPower ("Stylized Rim Focus", Range(0.5, 8)) = 3
        _StylizedRimColor ("Stylized Rim Color", Color) = (1, 1, 0.85, 1)
        _StylizedWindHighlight ("Wind Highlight Band", Range(0, 2)) = 0
        _StylizedWindHighlightColor ("Wind Highlight Color", Color) = (0.95, 1, 0.72, 1)
        _RoughnessGradient ("Root-to-Tip Gloss Gradient", Range(0, 1)) = 0
        _CanopyVariation ("Canopy Height Layering", Range(0, 1)) = 0
        _MacroColorMix ("Organic Meadow Color Blending", Range(0, 1)) = 0
        _WindSheen ("Realistic Wind Wave Sheen", Range(0, 1.5)) = 0
        _WindSheenColor ("Wind Wave Sheen Color", Color) = (0.98, 0.94, 0.72, 1)
        _LeafVeinStrength ("Leaf Micro-Veins", Range(0, 1)) = 0
        _BladeSilkSheen ("Anisotropic Blade Silk Sheen", Range(0, 2)) = 0
        _BladeSilkColor ("Blade Silk Sheen Color", Color) = (1, 0.94, 0.76, 1)
        _ShadowTintStrength ("Canopy Shadow Tint Strength", Range(0, 1)) = 0
        _ShadowTintColor ("Canopy Shadow Tint Color", Color) = (0.14, 0.22, 0.30, 1)
        _CloudShadowStrength ("Drifting Cloud Shadows", Range(0, 1)) = 0
        _CloudShadowScale ("Cloud Shadow Scale (m)", Range(12, 160)) = 42
        _CloudShadowSpeed ("Cloud Shadow Speed", Range(0, 10)) = 1.6
        _CrownEmission ("Blossom / Plume Glow", Range(0, 3)) = 0
        _StylizedColorMix ("Three-Hue Painterly / Tundra Patches", Range(0, 1)) = 0
        _StylizedWarmColor ("Painterly Warm Patch Color", Color) = (0.64, 0.80, 0.22, 1)
        _StylizedCoolColor ("Painterly Cool Patch Color", Color) = (0.14, 0.56, 0.44, 1)
        _NormalWaveStrength ("Tip Normal Wheat-Wave", Range(0, 1.5)) = 0
        _WindSparkle ("Per-Tuft Wind Highlight Sparkle", Range(0, 1)) = 0
        _GroundColorBlend ("Terrain Ground Root Blend", Range(0, 1)) = 0
        _GroundColorHeight ("Terrain Blend Height Falloff", Range(0.15, 2.0)) = 0.75
        _GroundColorMap ("Baked Terrain Color Map", 2D) = "white" {}
        _GroundColorBounds ("Terrain World Bounds", Vector) = (0, 0, 100, 100)
        _LawnStripeStrength ("Manicured Lawn Mower Stripes", Range(0, 1)) = 0
        _LawnStripeWidth ("Lawn Mower Stripe Width (m)", Range(0.5, 12)) = 2.8
        [Enum(Natural,0,PainterlyClump,1,RadialTuft,2,VelvetMound,3,ShearedLawn,4,MossCushion,5)] _BladeStyle ("Blade & Clump Morphology", Float) = 0
        _CrownColorVariation ("Multi-Color Wildflower Mix", Range(0, 1)) = 0
        _SideCurve ("Side Curvature", Range(0, 0.6)) = 0.12
        _BladeTwist ("Blade Twist", Range(0, 1.5)) = 0.3
        _BladeTaper ("Blade Taper", Range(0.3, 2)) = 0.85
        [ToggleUI] _GroundCover ("Distant Ground Cover", Float) = 1
        _CoverStart ("Cover Start", Float) = 35
        _CoverEnd ("Cover Full Distance", Float) = 130
        _CoverStrength ("Cover Strength", Range(0, 1)) = 0.85
        _RootColor ("Root Color", Color) = (0.09, 0.18, 0.035, 1)
        _TipColor ("Tip Color", Color) = (0.34, 0.48, 0.11, 1)
        _DryColor ("Dry Color", Color) = (0.67, 0.63, 0.36, 1)
        _DryAmount ("Dry Patches", Range(0, 1)) = 0.06
        _ColorVariation ("Color Variation", Range(0, 0.5)) = 0.12
        _PatchSize ("Color Patch Size", Float) = 8
        _ColorMap ("Ground Color Map", 2D) = "white" {}
        _ColorMapSize ("Color Map Size", Float) = 32
        _GradientPower ("Root To Tip", Range(0.25, 4)) = 0.8
        _HeightScale ("Height", Range(0.1, 3)) = 1
        _WidthScale ("Width", Range(0.1, 3)) = 1
        _Bend ("Natural Curve", Range(0, 1)) = 0.35
        _TipDroop ("Tip Droop", Range(0, 1)) = 0.3
        _ClumpCoherence ("Clump Coherence", Range(0, 1)) = 0.55
        _InterleavedDirections ("Interleaved Leaf Directions", Range(0, 1)) = 0
        _BladeRoundness ("Rounded Normals", Range(0, 1)) = 0.35
        _ViewFacing ("Side View Coverage", Range(0, 0.75)) = 0.3
        [HideInInspector] _UseBakedData ("Generated Data", Float) = 1
        [HideInInspector] _MeshHeight ("Mesh Height", Float) = 1
        _WindStrength ("Steady Wind", Range(0, 1.5)) = 0.2
        _WindDirection ("Wind Direction", Range(0, 360)) = 65
        _WindSpeed ("Wind Speed", Range(0, 5)) = 1
        _GustStrength ("Gust Strength", Range(0, 1.5)) = 0.5
        _GustSize ("Gust Size", Range(2, 64)) = 18
        _FlutterStrength ("Tip Flutter", Range(0, 0.5)) = 0.035
        _BladeStiffness ("Stiffness", Range(0.25, 4)) = 1
        _GustSharpness ("Gust Sharpness", Range(0.5, 6)) = 2
        _WindTurbulence ("Wind Turbulence", Range(0, 1)) = 0.22
        [HideInInspector] _WindMap ("Legacy Wind", 2D) = "gray" {}
        _WindMapSize ("Wind Field Period", Range(16, 256)) = 128
        [HideInInspector] _VectorWind ("Vector Wind", 2D) = "black" {}
        _NormalBlend ("Normal Detail", Range(0, 1)) = 0.65
        _LightWrap ("Soft Lighting", Range(0, 1)) = 0.4
        _AmbientStrength ("Ambient", Range(0, 2)) = 1
        _RootOcclusion ("Root Brightness", Range(0, 1)) = 0.35
        _Translucency ("Backlight", Range(0, 2)) = 0.65
        _TranslucencyPower ("Backlight Focus", Range(1, 12)) = 3
        _Specular ("Highlight", Range(0, 1)) = 0.16
        _SpecularPower ("Highlight Focus", Range(4, 128)) = 18
        _ShadowStrength ("Shadow Strength", Range(0, 1)) = 1
        [ToggleUI] _AdditionalLights ("Additional Lights", Float) = 0
        [Toggle(_ALPHATEST_ON)] _AlphaClip ("Cutout", Float) = 0
        _MainTex ("Blade Texture", 2D) = "white" {}
        _Cutoff ("Cutoff", Range(0, 1)) = 0.5
        [ToggleUI] _DistanceFade ("Distance Thinning", Float) = 1
        _FadeStart ("Fade Start", Float) = 110
        _FadeEnd ("Fade End", Float) = 200
        _DensityStart ("Density Start", Float) = 35
        _DensityEnd ("Density End", Float) = 150
        _ShadowFadeStart ("Shadow Fade Start", Float) = 30
        _ShadowFadeEnd ("Shadow Fade End", Float) = 70
        [ToggleUI] _CullInMirror ("Cull In VRChat Mirrors", Float) = 1
        [HideInInspector] _MeadowAlphaToMask ("Alpha To Mask", Float) = 1
        [HideInInspector] _MeadowPlumesActive ("Plumes Active", Float) = 1
        [HideInInspector] _MeadowPlumeStyle ("Crown Geometry Style", Float) = 0
        [HideInInspector] _NestedLodThinning ("Nested LOD Blade Thinning", Float) = 0
        [HideInInspector] _Preset ("Preset", Float) = 0
        [HideInInspector] _GrassData ("Grass Records", 2D) = "black" {}
        [HideInInspector] _CellLookup ("Cell Lookup", 2D) = "black" {}
        [HideInInspector] _GridSpec ("Grid", Vector) = (0, 0, 1, 1)
        [HideInInspector] _CellSize ("Cell Size", Float) = 8
        [HideInInspector] _BladeSize ("Blade Size", Vector) = (0.7, 1.1, 0.04, 0.07)
        [HideInInspector] _Population ("Population", Vector) = (7, 0.13, 0.8, 0.5)
        [HideInInspector] _Coverage ("Coverage", Float) = 0.7
        [HideInInspector] _SlopeAlignment ("Slope Alignment", Float) = 0.35
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" "DisableBatching"="True" }
        Cull Off ZWrite On
        Pass
        {
            Name "FORWARD_BASE"
            Tags { "LightMode"="ForwardBase" }
            AlphaToMask [_MeadowAlphaToMask]
            CGPROGRAM
            #pragma target 4.0
            #pragma vertex MeadowVertex
            #pragma fragment MeadowFragment
            #pragma multi_compile_fwdbase nolightmap nodirlightmap nodynlightmap
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            #pragma multi_compile _ LOD_FADE_CROSSFADE
            #pragma shader_feature_local _ALPHATEST_ON
            #pragma shader_feature_local _MEADOW_NPR
            #pragma shader_feature_local _MEADOW_ALPHATOMASK
            #define MEADOW_STYLE_LIGHTING 1
            #include "MeadowProceduralCommon.cginc"
            #include "MeadowGrassLighting.cginc"
            ENDCG
        }
        Pass
        {
            Name "FORWARD_ADD"
            Tags { "LightMode"="ForwardAdd" }
            Blend One One ZWrite Off
            AlphaToMask [_MeadowAlphaToMask]
            CGPROGRAM
            #pragma target 4.0
            #pragma vertex MeadowVertex
            #pragma fragment MeadowFragment
            #pragma multi_compile_fwdadd_fullshadows
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            #pragma multi_compile _ LOD_FADE_CROSSFADE
            #pragma shader_feature_local _ALPHATEST_ON
            #define MEADOW_FORWARD_ADD 1
            #pragma shader_feature_local _MEADOW_NPR
            #pragma shader_feature_local _MEADOW_ALPHATOMASK
            #define MEADOW_STYLE_LIGHTING 1
            #include "MeadowProceduralCommon.cginc"
            #include "MeadowGrassLighting.cginc"
            ENDCG
        }
        Pass
        {
            Name "SHADOW_CASTER"
            Tags { "LightMode"="ShadowCaster" }
            ColorMask 0
            CGPROGRAM
            #pragma target 4.0
            #pragma vertex ShadowVertex
            #pragma fragment ShadowFragment
            #pragma multi_compile_shadowcaster
            #pragma multi_compile_instancing
            #pragma multi_compile _ LOD_FADE_CROSSFADE
            #pragma shader_feature_local _ALPHATEST_ON
            #pragma shader_feature_local _MEADOW_ALPHATOMASK
            #define MEADOW_SHADOW_PASS 1
            #include "MeadowProceduralCommon.cginc"
            struct ShadowVaryings
            {
                V2F_SHADOW_CASTER;
                float4 uv : TEXCOORD1;
                nointerpolation float3 visibilitySeed : TEXCOORD2;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };
            ShadowVaryings ShadowVertex(MeadowAttributes v)
            {
                ShadowVaryings o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_OUTPUT(ShadowVaryings, o);
                UNITY_TRANSFER_INSTANCE_ID(v, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                MeadowDeformation blade = MeadowDeform(v);
                v.vertex = mul(unity_WorldToObject, float4(blade.positionWS, 1));
                v.normal = mul(blade.normalWS, (float3x3)unity_ObjectToWorld);
                TRANSFER_SHADOW_CASTER_NORMALOFFSET(o);
                o.uv = float4(TRANSFORM_TEX(v.uv, _MainTex), v.uv.xy);
                o.visibilitySeed = float3(blade.visibility * blade.shadowVisibility, blade.seed, blade.plume);
                return o;
            }
            float4 ShadowFragment(ShadowVaryings i) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                #if defined(_ALPHATEST_ON) || defined(_MEADOW_ALPHATOMASK)
                    MeadowClip(i.uv.xy, i.visibilitySeed.x);
                    MeadowLodClip(i.visibilitySeed.y);
                #endif
                #if defined(_MEADOW_ALPHATOMASK)
                    MeadowPlumeClip(i.uv.zw, i.visibilitySeed.z, i.visibilitySeed.y);
                #endif
                SHADOW_CASTER_FRAGMENT(i)
            }
            ENDCG
        }
    }
    FallBack Off
    CustomEditor "MeadowGrass.Editor.MeadowGrassShaderGUI"
}
