Shader "Meadow/Grass (BIRP)"
{
    Properties
    {
        _RootColor ("Root Color", Color) = (0.10, 0.22, 0.06, 1)
        _TipColor ("Tip Color", Color) = (0.48, 0.66, 0.18, 1)
        _DryColor ("Dry Color", Color) = (0.72, 0.64, 0.32, 1)
        _DryAmount ("Dry Patches", Range(0, 1)) = 0.08
        _ColorVariation ("Color Variation", Range(0, 0.5)) = 0.16
        _PatchSize ("Color Patch Size (m)", Range(0.25, 30)) = 5
        _ColorMap ("Ground Color Map", 2D) = "white" {}
        _ColorMapSize ("Ground Color Map Size (m)", Float) = 20
        _GradientPower ("Root To Tip Gradient", Range(0.25, 4)) = 0.85

        _HeightScale ("Height Multiplier", Range(0.1, 3)) = 1
        _WidthScale ("Width Multiplier", Range(0.1, 3)) = 1
        _Bend ("Blade Curvature", Range(0, 1)) = 0.18
        [ToggleUI] _UseBakedData ("Generated Grass Mesh", Float) = 1
        _MeshHeight ("Imported Mesh Height", Float) = 1

        _WindStrength ("Steady Wind", Range(0, 1.5)) = 0.22
        _WindDirection ("Wind Direction", Range(0, 360)) = 65
        _WindSpeed ("Wind Speed", Range(0, 5)) = 1
        _GustStrength ("Grass Wave Strength", Range(0, 1.5)) = 0.3
        _GustSize ("Grass Wave Size (m)", Range(0.5, 30)) = 8
        _FlutterStrength ("Tip Flutter", Range(0, 0.5)) = 0.06
        _BladeStiffness ("Blade Stiffness", Range(0.25, 4)) = 1
        _GustSharpness ("Gust Sharpness", Range(0.5, 6)) = 2
        _WindTurbulence ("Crosswind Turbulence", Range(0, 1)) = 0.18
        _WindMap ("Wind Noise", 2D) = "gray" {}
        _WindMapSize ("Wind Noise Size (m)", Range(0.5, 30)) = 6

        _NormalBlend ("Blade Normal Detail", Range(0, 1)) = 0.22
        _LightWrap ("Soft Lighting", Range(0, 1)) = 0.35
        _AmbientStrength ("Ambient Light", Range(0, 2)) = 1
        _RootOcclusion ("Root Brightness", Range(0, 1)) = 0.55
        _Translucency ("Backlight", Range(0, 2)) = 0.6
        _TranslucencyPower ("Backlight Focus", Range(1, 12)) = 4
        _Specular ("Tip Highlight", Range(0, 1)) = 0.12
        _SpecularPower ("Highlight Focus", Range(4, 128)) = 24
        _ShadowStrength ("Receive Shadows", Range(0, 1)) = 1
        [ToggleUI] _AdditionalLights ("Additional Pixel Lights", Float) = 0

        [Toggle(_ALPHATEST_ON)] _AlphaClip ("Texture Cutout", Float) = 0
        _MainTex ("Blade Texture", 2D) = "white" {}
        _Cutoff ("Cutout Threshold", Range(0, 1)) = 0.5
        [ToggleUI] _DistanceFade ("Distance Thinning", Float) = 1
        _FadeStart ("Fade Start (m)", Float) = 30
        _FadeEnd ("Fade End (m)", Float) = 55
        _DensityStart ("Density LOD Start (m)", Float) = 30
        _DensityEnd ("Density LOD End (m)", Float) = 160
        _ShadowFadeStart ("Grass Shadow Fade Start (m)", Float) = 45
        _ShadowFadeEnd ("Grass Shadow Fade End (m)", Float) = 90
        [HideInInspector] _Preset ("Preset", Float) = 0
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" "DisableBatching" = "True" }
        Cull Off
        ZWrite On

        Pass
        {
            Name "FORWARD_BASE"
            Tags { "LightMode" = "ForwardBase" }

            CGPROGRAM
            #pragma target 3.5
            #pragma vertex MeadowVertex
            #pragma fragment MeadowFragment
            #pragma multi_compile_fwdbase nolightmap nodirlightmap nodynlightmap
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            #pragma multi_compile _ LOD_FADE_CROSSFADE
            #pragma shader_feature_local _ALPHATEST_ON
            #include "MeadowGrassLighting.cginc"
            ENDCG
        }

        Pass
        {
            Name "FORWARD_ADD"
            Tags { "LightMode" = "ForwardAdd" }
            Blend One One
            ZWrite Off

            CGPROGRAM
            #pragma target 3.5
            #pragma vertex MeadowVertex
            #pragma fragment MeadowFragment
            #pragma multi_compile_fwdadd_fullshadows
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            #pragma multi_compile _ LOD_FADE_CROSSFADE
            #pragma shader_feature_local _ALPHATEST_ON
            #define MEADOW_FORWARD_ADD 1
            #include "MeadowGrassLighting.cginc"
            ENDCG
        }

        Pass
        {
            Name "SHADOW_CASTER"
            Tags { "LightMode" = "ShadowCaster" }
            ColorMask 0

            CGPROGRAM
            #pragma target 3.5
            #pragma vertex MeadowShadowVertex
            #pragma fragment MeadowShadowFragment
            #pragma multi_compile_shadowcaster
            #pragma multi_compile_instancing
            #pragma multi_compile _ LOD_FADE_CROSSFADE
            #pragma shader_feature_local _ALPHATEST_ON
            #include "MeadowGrassCommon.cginc"

            struct MeadowShadowVaryings
            {
                V2F_SHADOW_CASTER;
                float2 uv : TEXCOORD1;
                float2 visibilitySeed : TEXCOORD2;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            MeadowShadowVaryings MeadowShadowVertex(MeadowAttributes v)
            {
                MeadowShadowVaryings o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_OUTPUT(MeadowShadowVaryings, o);
                UNITY_TRANSFER_INSTANCE_ID(v, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);

                MeadowDeformation blade = MeadowDeform(v);
                float3 rootWS = mul(unity_ObjectToWorld, float4(v.rootHeight.xyz * step(0.5, _UseBakedData), 1)).xyz;
                blade.positionWS = lerp(rootWS, blade.positionWS, blade.shadowVisibility);
                v.vertex = mul(unity_WorldToObject, float4(blade.positionWS, 1));
                v.normal = mul(blade.normalWS, (float3x3)unity_ObjectToWorld);
                TRANSFER_SHADOW_CASTER_NORMALOFFSET(o);
                o.uv = TRANSFORM_TEX(v.uv, _MainTex);
                o.visibilitySeed = float2(blade.visibility * blade.shadowVisibility, blade.seed);
                return o;
            }

            float4 MeadowShadowFragment(MeadowShadowVaryings i) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                MeadowClip(i.uv, i.visibilitySeed.x);
                MeadowLodClip(i.visibilitySeed.y);
                SHADOW_CASTER_FRAGMENT(i)
            }
            ENDCG
        }
    }
    FallBack Off
    CustomEditor "MeadowGrass.Editor.MeadowGrassShaderGUI"
}
