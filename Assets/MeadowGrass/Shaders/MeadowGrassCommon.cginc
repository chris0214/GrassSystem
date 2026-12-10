#ifndef MEADOW_GRASS_COMMON_INCLUDED
#define MEADOW_GRASS_COMMON_INCLUDED

#include "UnityCG.cginc"

sampler2D _MainTex, _ColorMap, _WindMap;
float4 _MainTex_ST, _MainTex_TexelSize;
#ifndef MEADOW_SPEC_AA_DECLARED
#define MEADOW_SPEC_AA_DECLARED
half _SpecularAntialiasing;
#endif
half4 _RootColor, _TipColor, _DryColor;
float _DryAmount, _ColorVariation, _PatchSize, _ColorMapSize, _GradientPower;
float _HeightScale, _WidthScale, _Bend, _UseBakedData, _MeshHeight;
float _WindStrength, _WindDirection, _WindSpeed, _GustStrength, _GustSize;
float _FlutterStrength, _WindMapSize;
float _BladeStiffness, _GustSharpness, _WindTurbulence, _SpecularPower;
float _NormalBlend, _LightWrap, _AmbientStrength, _RootOcclusion;
float _Translucency, _TranslucencyPower, _Specular, _ShadowStrength;
float _AdditionalLights, _Cutoff, _DistanceFade, _FadeStart, _FadeEnd;
float _DensityStart, _DensityEnd, _ShadowFadeStart, _ShadowFadeEnd;
float _MeadowPaintPreview;

struct MeadowAttributes
{
    float4 vertex : POSITION;
    float3 normal : NORMAL;
    float2 uv : TEXCOORD0;
    // Generated meshes carry a local root/height and an up vector/stable seed.
    float4 rootHeight : TEXCOORD1;
    float4 upSeed : TEXCOORD2;
    float4 densityData : TEXCOORD3;
    UNITY_VERTEX_INPUT_INSTANCE_ID
};

struct MeadowDeformation
{
    float3 positionWS;
    float3 normalWS;
    float3 upWS;
    half3 tint;
    float heightMask;
    float visibility;
    float seed;
    float shadowVisibility;
    float plume;
    float windWave;
};

float MeadowHash(float2 p)
{
    return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453);
}

float MeadowNoise(float2 p)
{
    float2 cell = floor(p);
    float2 f = frac(p);
    float2 blend = f * f * (3 - 2 * f);
    return lerp(lerp(MeadowHash(cell), MeadowHash(cell + float2(1, 0)), blend.x),
                lerp(MeadowHash(cell + float2(0, 1)), MeadowHash(cell + 1), blend.x), blend.y);
}

float3 MeadowSafeNormalize(float3 v, float3 fallback)
{
    float lenSq = dot(v, v);
    return lenSq > 1e-8 ? v * rsqrt(lenSq) : fallback;
}

float3 MeadowCameraPosition()
{
    // A shared eye center keeps distance thinning identical in both eyes.
    #if defined(USING_STEREO_MATRICES)
        return (unity_StereoWorldSpaceCameraPos[0] + unity_StereoWorldSpaceCameraPos[1]) * 0.5;
    #else
        return _WorldSpaceCameraPos;
    #endif
}

MeadowDeformation MeadowDeform(MeadowAttributes v)
{
    MeadowDeformation o;
    o.plume = 0;
    o.windWave = 0;
    float generated = step(0.5, _UseBakedData);
    float3 rootOS = v.rootHeight.xyz * generated;
    float3 upOS = normalize(lerp(float3(0, 1, 0), v.upSeed.xyz, generated));
    float3 rootWS = mul(unity_ObjectToWorld, float4(rootOS, 1)).xyz;
    float3 upWS = normalize(mul((float3x3)unity_ObjectToWorld, upOS));
    float3 delta = v.vertex.xyz - rootOS;
    float vertical = dot(delta, upOS);
    float cameraDistance = distance(rootWS, MeadowCameraPosition());
    float continuous = generated * step(0.5, v.densityData.w);
    float densityT = saturate((cameraDistance - _DensityStart) / max(0.1, _DensityEnd - _DensityStart));
    float density = lerp(1, v.densityData.x, smoothstep(0, 0.5, densityT));
    density = lerp(density, v.densityData.y, smoothstep(0.5, 1, densityT));
    density = lerp(1, density, continuous * (1 - saturate(_MeadowPaintPreview)));
    float widthCompensation = lerp(1, min(2.4, rsqrt(max(0.01, density))), saturate(v.densityData.z) * continuous);
    float3 scaled = rootOS + upOS * vertical * _HeightScale
                    + (delta - upOS * vertical) * _WidthScale * widthCompensation;
    float3 restWS = mul(unity_ObjectToWorld, float4(scaled, 1)).xyz - rootWS;
    float seed = lerp(MeadowHash(rootWS.xz), v.upSeed.w, generated);
    o.seed = seed;
    float heightMask = lerp(saturate(vertical / max(_MeshHeight, 0.001)), saturate(v.uv.y), generated);
    float flex = pow(heightMask, max(0.25, _BladeStiffness) + 1);
    float angle = radians(_WindDirection);
    float3 direction = float3(sin(angle), 0, cos(angle));
    float time = _Time.y * _WindSpeed;
    float2 windUV = rootWS.xz / max(_WindMapSize, 0.01) - direction.xz * time * 0.08;
    float noise = tex2Dlod(_WindMap, float4(windUV, 0, 0)).r;
    noise = lerp(MeadowNoise(windUV * 2.7 + 4.1), noise, 0.5);
    float phase = dot(rootWS.xz, direction.xz) * (6.2831853 / max(_GustSize, 0.01)) - time * 1.8;
    float wave = 0.5 + 0.5 * sin(phase + noise * 2);
    float flutter = sin(time * 7 + seed * 6.2831853 + rootWS.x * 0.7) * _FlutterStrength;
    float strength = _WindStrength * (0.65 + noise * 0.7)
                     + _GustStrength * pow(max(0, wave), _GustSharpness) + flutter;
    float3 normalWS = UnityObjectToWorldNormal(v.normal);
    float3 curveDirection = normalize(normalWS - upWS * dot(normalWS, upWS) + 0.0001);
    float3 crosswind = float3(direction.z, 0, -direction.x)
                      * (noise * 2 - 1) * _WindTurbulence * strength;
    float3 bendDirection = direction * strength + crosswind + curveDirection * _Bend;
    // Keep the blade's vertical length; the root stays fixed even in strong wind.
    float3 bentUpRaw = upWS + bendDirection * flex;
    float3 bentUp = dot(bentUpRaw, bentUpRaw) > 1e-8 ? normalize(bentUpRaw) : upWS;
    float along = dot(restWS, upWS);
    float3 side = restWS - upWS * along;
    o.positionWS = rootWS + side + bentUp * along;
    float3 deformedNormalRaw = normalWS - bentUp * dot(normalWS, bentUp);
    o.normalWS = dot(deformedNormalRaw, deformedNormalRaw) > 1e-8 ? normalize(deformedNormalRaw) : normalWS;
    o.upWS = upWS;
    o.heightMask = heightMask;

    // Fade whole blades using stable seeds, without a screen-space noise pattern.
    float fade = 1 - smoothstep(_FadeStart, max(_FadeStart + 0.1, _FadeEnd),
                               cameraDistance);
    fade = lerp(fade, 1, saturate(_MeadowPaintPreview));
    o.visibility = lerp(1, saturate((fade - seed * 0.85) / 0.15), _DistanceFade);
    o.visibility *= saturate((density - seed * 0.92) / 0.08);
    o.positionWS = lerp(rootWS, o.positionWS, o.visibility);
    float shadow = 1 - smoothstep(_ShadowFadeStart, max(_ShadowFadeStart + 0.1, _ShadowFadeEnd), cameraDistance);
    o.shadowVisibility = lerp(1, saturate((shadow - seed * 0.85) / 0.15), continuous);

    float patch = MeadowNoise(rootWS.xz / max(_PatchSize, 0.01));
    float dry = smoothstep(1 - _DryAmount - 0.12, 1 - _DryAmount, patch);
    dry *= step(0.001, _DryAmount);
    half3 baseColor = lerp(_RootColor.rgb, _TipColor.rgb, pow(max(0, heightMask), _GradientPower));
    baseColor = lerp(baseColor, _DryColor.rgb, dry);
    half3 map = tex2Dlod(_ColorMap, float4(rootWS.xz / max(_ColorMapSize, 0.01), 0, 0)).rgb;
    o.tint = baseColor * map * (1 + (patch * 2 - 1) * _ColorVariation);
    return o;
}

void MeadowClip(float2 uv, float visibility)
{
    clip(visibility - 0.001);
    #if defined(_ALPHATEST_ON)
        clip(tex2D(_MainTex, uv).a - _Cutoff);
    #endif
}

void MeadowLodClip(float seed)
{
    #if defined(LOD_FADE_CROSSFADE)
        // Matching blades use complementary masks anchored to the blade, not screen pixels.
        float sign = unity_LODFade.x > 0 ? 1 : -1;
        clip(unity_LODFade.x - seed * sign);
    #endif
}

#endif
