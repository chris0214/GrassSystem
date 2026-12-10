Shader "Meadow/Distant Ground Cover (BIRP)"
{
    Properties
    {
        _RootColor ("Root", Color) = (0.1, 0.22, 0.06, 1)
        _TipColor ("Tip", Color) = (0.48, 0.66, 0.18, 1)
        _DryColor ("Dry", Color) = (0.72, 0.64, 0.32, 1)
        _DryAmount ("Dry Amount", Float) = 0.08
        _ColorVariation ("Variation", Float) = 0.12
        _PatchSize ("Patch", Float) = 8
        _ColorMap ("Map", 2D) = "white" {}
        _ColorMapSize ("Map Size", Float) = 32
        _GradientPower ("Root To Tip", Range(0.25, 4)) = 1
        _GroundCover ("Enabled", Float) = 1
        _CoverStart ("Start", Float) = 35
        _CoverEnd ("End", Float) = 130
        _CoverStrength ("Strength", Float) = 0.85
        _LightingStyle ("Style", Float) = 0
        _Roughness ("Roughness", Float) = 0.58
        _ReflectionStrength ("Reflections", Float) = 1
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
        _NPRShadowColor ("Shadow Tint", Color) = (0.25, 0.4, 0.32, 1)
        _NPRBands ("Bands", Float) = 3
        _NPRSoftness ("Softness", Float) = 0.35
        _NPRThreshold ("Threshold", Float) = 0.5
        _StylizedRimStrength ("Stylized Rim Light", Range(0, 2)) = 0
        _StylizedRimPower ("Stylized Rim Focus", Range(0.5, 8)) = 3
        _StylizedRimColor ("Stylized Rim Color", Color) = (1, 1, 0.85, 1)
        _StylizedWindHighlight ("Wind Highlight Band", Range(0, 2)) = 0
        _StylizedWindHighlightColor ("Wind Highlight Color", Color) = (0.95, 1, 0.72, 1)
        _RoughnessGradient ("Root-to-Tip Gloss Gradient", Range(0, 1)) = 0
        _MacroColorMix ("Organic Meadow Color Blending", Range(0, 1)) = 0
        _WindSheen ("Realistic Wind Wave Sheen", Range(0, 1.5)) = 0
        _WindSheenColor ("Wind Wave Sheen Color", Color) = (0.98, 0.94, 0.72, 1)
        _BladeSilkSheen ("Anisotropic Blade Silk Sheen", Range(0, 2)) = 0
        _BladeSilkColor ("Blade Silk Sheen Color", Color) = (1, 0.94, 0.76, 1)
        _ShadowTintStrength ("Canopy Shadow Tint Strength", Range(0, 1)) = 0
        _ShadowTintColor ("Canopy Shadow Tint Color", Color) = (0.14, 0.22, 0.30, 1)
        _CloudShadowStrength ("Drifting Cloud Shadows", Range(0, 1)) = 0
        _CloudShadowScale ("Cloud Shadow Scale (m)", Range(12, 160)) = 42
        _CloudShadowSpeed ("Cloud Shadow Speed", Range(0, 10)) = 1.6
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
        _LightWrap ("Wrap", Float) = 0.4
        _AmbientStrength ("Ambient", Float) = 1
        _RootOcclusion ("Occlusion", Float) = 0.35
        _ShadowStrength ("Shadows", Float) = 1
        _Translucency ("Transmission", Float) = 0
        _TranslucencyPower ("Transmission Power", Float) = 3
        _Specular ("Highlight", Float) = 0.05
        _SpecularPower ("Highlight Focus", Float) = 18
        _VectorWind ("Wind", 2D) = "black" {}
        _WindMapSize ("Wind Size", Float) = 128
        _WindSpeed ("Wind Speed", Float) = 1
        _WindDirection ("Wind Direction", Float) = 65
        _GustStrength ("Gust Strength", Range(0, 1.5)) = 0.5
        _LocalGustA ("Local Gust A", Vector) = (0, 0, 0, 0)
        _LocalGustB ("Local Gust B", Vector) = (0, 0, 0, 0)
        _LocalFlowA ("Local Flow A", Vector) = (1, 0, 0.5, 0)
        _LocalFlowB ("Local Flow B", Vector) = (0, 1, 0, 0.6)
        _LocalPulseSpeed ("Pulse Speed", Float) = 1
        _LocalPulseAmount ("Pulse Amount", Float) = 0.4
        _AutoGustEnabled ("Automatic Gusts", Float) = 0
        _AutoGustStrength ("Automatic Strength", Float) = 0.75
        _AutoGustScale ("Automatic Scale", Float) = 32
        _AutoGustSpeed ("Automatic Speed", Float) = 6
        _AutoGustDensity ("Automatic Frequency", Float) = 0.45
        _AutoGustInterval ("Automatic Variation Period", Float) = 9
        _AutoGustVariation ("Automatic Direction Variation", Float) = 0.3
        _AutoGustSeed ("Automatic Seed", Float) = 7193
        [ToggleUI] _CullInMirror ("Cull Grass In Mirror", Float) = 1
    }
    SubShader
    {
        Tags { "Queue"="AlphaTest+10" "RenderType"="Transparent" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off Cull Back
        Offset -1, -1
        Pass
        {
            Tags { "LightMode"="ForwardBase" }
            CGPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fwdbase nolightmap nodirlightmap nodynlightmap
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            #pragma shader_feature_local _MEADOW_NPR
            #include "MeadowGrassCommon.cginc"
            #include "MeadowEnvironment.cginc"
            #include "Lighting.cginc"
            #include "AutoLight.cginc"
            #include "MeadowStyleLighting.cginc"
            sampler2D _VectorWind, _GroundColorMap;
            float4 _GroundColorBounds, _StylizedWarmColor, _StylizedCoolColor;
            float _CoverStart, _CoverEnd, _CoverStrength, _GroundCover, _CullInMirror, _MacroColorMix;
            float _StylizedColorMix, _NormalWaveStrength, _GroundColorBlend, _GroundColorHeight;
            float _LawnStripeStrength, _LawnStripeWidth;
            struct appdata
            {
                float4 vertex : POSITION;
                float3 normal : NORMAL;
                float4 color : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct v2f
            {
                float4 pos : SV_POSITION;
                float3 worldPos : TEXCOORD0;
                half3 normal : TEXCOORD1;
                half coverage : TEXCOORD2;
                UNITY_SHADOW_COORDS(3)
                UNITY_FOG_COORDS(4)
                half2 automaticWind : TEXCOORD5;
                UNITY_VERTEX_OUTPUT_STEREO
            };
            v2f vert(appdata v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_OUTPUT(v2f, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.pos = UnityObjectToClipPos(v.vertex);
                o.worldPos = mul(unity_ObjectToWorld, v.vertex).xyz;
                o.normal = UnityObjectToWorldNormal(v.normal);
                o.coverage = v.color.a;
                // The cover has roughly metre-spaced vertices; broad gusts can be interpolated.
                float time = lerp(_Time.y, _MeadowTimeOverride, saturate(_MeadowUseTimeOverride)) * _WindSpeed;
                o.automaticWind = MeadowAutomaticWind(o.worldPos, time);
                UNITY_TRANSFER_SHADOW(o, float2(0, 0));
                UNITY_TRANSFER_FOG(o, o.pos);
                return o;
            }
            half4 frag(v2f i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float inMirror = step(0.5, max(_VRChatMirrorMode, _VRChatFaceMirrorMode))
                    * step(0.5, max(_CullInMirror, _UdonMeadowMirrorCull));
                float distanceFade = smoothstep(_CoverStart, max(_CoverStart + 0.1, _CoverEnd),
                    distance(i.worldPos, MeadowCameraPosition()) / MeadowQuality().y);
                half alpha = i.coverage * _GroundCover * _CoverStrength * lerp(distanceFade, 1, inMirror);
                clip(alpha - 0.001);
                half patch = MeadowNoise(i.worldPos.xz / max(0.25, _PatchSize));
                if (_MacroColorMix > 0.001)
                {
                    half broad = MeadowNoise(i.worldPos.xz / max(1.0, _PatchSize * 2.6) + float2(11.3, 7.1));
                    half fine = MeadowNoise(i.worldPos.xz / max(0.25, _PatchSize * 0.55) + float2(29.7, 3.9));
                    patch = lerp(patch, broad * 0.56h + patch * 0.28h + fine * 0.16h, saturate(_MacroColorMix));
                }
                half dry = smoothstep(1 - _DryAmount - 0.12, 1 - _DryAmount, patch) * step(0.001, _DryAmount);
                half3 baseTint = lerp(_RootColor.rgb, _TipColor.rgb, pow(0.6h, _GradientPower));
                UNITY_BRANCH
                if (_StylizedColorMix > 0.001)
                {
                    half warmPatch = smoothstep(0.32h, 0.62h, MeadowNoise(i.worldPos.xz / max(1.0, _PatchSize * 0.65) + float2(5.7, 13.2)));
                    half coolPatch = smoothstep(0.34h, 0.64h, MeadowNoise(i.worldPos.xz / max(1.0, _PatchSize * 0.85) + float2(23.4, 4.1)));
                    half ht = 0.66h;
                    half3 warmTint = lerp(_RootColor.rgb * 0.48h + _StylizedWarmColor.rgb * 0.52h, _StylizedWarmColor.rgb, ht);
                    half3 coolTint = lerp(_RootColor.rgb * 0.48h + _StylizedCoolColor.rgb * 0.52h, _StylizedCoolColor.rgb, ht);
                    half mixW = saturate(_StylizedColorMix);
                    baseTint = lerp(baseTint, warmTint, warmPatch * mixW * 0.82h);
                    baseTint = lerp(baseTint, coolTint, coolPatch * (1.0h - warmPatch * 0.55h) * mixW * 0.78h);
                }
                half3 tint = lerp(baseTint, _DryColor.rgb, dry);
                tint *= tex2D(_ColorMap, i.worldPos.xz / max(0.01, _ColorMapSize)).rgb * (1 + (patch * 2 - 1) * _ColorVariation);
                if (_LawnStripeStrength > 0.001)
                {
                    half lane = sin(i.worldPos.x * (3.14159265 / max(0.5, _LawnStripeWidth)));
                    half stripeDir = smoothstep(-0.22h, 0.22h, lane) * 2.0h - 1.0h;
                    tint *= 1.0h + stripeDir * saturate(_LawnStripeStrength) * 0.14h;
                }
                UNITY_BRANCH
                if (_GroundColorBlend > 0.001)
                {
                    float2 gUV = saturate((i.worldPos.xz - _GroundColorBounds.xy) / max(float2(0.01, 0.01), _GroundColorBounds.zw));
                    half3 groundCol = tex2D(_GroundColorMap, gUV).rgb;
                    half rootMask = (1.0h - pow(0.6h, max(0.15h, _GroundColorHeight))) * saturate(_GroundColorBlend);
                    tint = lerp(tint, groundCol * 0.98h, rootMask);
                }
                float angle = radians(_WindDirection);
                float time = lerp(_Time.y, _MeadowTimeOverride, saturate(_MeadowUseTimeOverride)) * _WindSpeed;
                float4 windSample = tex2D(_VectorWind, i.worldPos.xz / max(1, _WindMapSize)
                    - float2(sin(angle), cos(angle)) * time * 0.035);
                float2 localWind = i.automaticWind + MeadowRegionalWind(i.worldPos, time);
                float2 wind = windSample.rg + localWind;
                half windWave = saturate(windSample.b * saturate(_GustStrength * 1.5) + length(localWind));
                half3 nRaw = i.normal + float3(wind.x, 0, wind.y) * (0.18 + _NormalWaveStrength * 0.35);
                half3 n = dot(nRaw, nRaw) > 1e-6h ? normalize(nRaw) : half3(0, 1, 0);
                half3 upNorm = dot(i.normal, i.normal) > 1e-6h ? normalize(i.normal) : half3(0, 1, 0);
                half3 l = normalize(UnityWorldSpaceLightDir(i.worldPos) + 0.0001);
                half3 viewRaw = UnityWorldSpaceViewDir(i.worldPos);
                half3 viewDir = dot(viewRaw, viewRaw) > 1e-8 ? normalize(viewRaw) : half3(0, 0, 1);
                UNITY_LIGHT_ATTENUATION(attenuation, i, i.worldPos);
                #if !defined(POINT) && !defined(SPOT) && !defined(POINT_COOKIE) && !defined(DIRECTIONAL_COOKIE)
                    attenuation = lerp(1, attenuation, _ShadowStrength);
                    attenuation *= MeadowCloudShadow(i.worldPos);
                #endif
                half3 color = MeadowStyleLight(tint, n, upNorm, i.worldPos,
                    viewDir, l, attenuation, 0.6, half3(0, 0, 0));
                half sunCatch = saturate(dot(n, l) * 0.55h + 0.55h);
                color += MeadowStylizedWindHighlight(tint, windWave, 0.6h, attenuation, _LightColor0.rgb, 0.5h, sunCatch);
                UNITY_APPLY_FOG(i.fogCoord, color);
                return half4(color, alpha);
            }
            ENDCG
        }
    }
    FallBack Off
}
