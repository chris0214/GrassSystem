#ifndef MEADOW_GRASS_LIGHTING_INCLUDED
#define MEADOW_GRASS_LIGHTING_INCLUDED

#include "MeadowGrassCommon.cginc"
#include "Lighting.cginc"
#include "AutoLight.cginc"
#include "UnityStandardBRDF.cginc"
#if defined(MEADOW_STYLE_LIGHTING)
    #include "MeadowStyleLighting.cginc"
#endif
#if defined(MEADOW_PROCEDURAL_COMMON_INCLUDED)
    half _MeadowAlphaToMask, _LeafVeinStrength, _CrownEmission;
#endif

struct MeadowVaryings
{
    float4 pos : SV_POSITION;
    float3 worldPos : TEXCOORD0;
    half3 normalWS : TEXCOORD1;
    half3 upWS : TEXCOORD2;
    half3 tint : COLOR0;
    float4 uv : TEXCOORD3;
    float4 heightVisibility : TEXCOORD4;
    UNITY_SHADOW_COORDS(5)
    UNITY_FOG_COORDS(6)
    half4 vertexLight : TEXCOORD7;
    #if defined(MEADOW_PROCEDURAL_COMMON_INCLUDED)
        // Perspective rounding must not change the hash that generates each plume's branches.
        nointerpolation float bladeSeed : TEXCOORD8;
    #endif
    UNITY_VERTEX_INPUT_INSTANCE_ID
    UNITY_VERTEX_OUTPUT_STEREO
};

MeadowVaryings MeadowVertex(MeadowAttributes v)
{
    MeadowVaryings o;
    UNITY_SETUP_INSTANCE_ID(v);
    UNITY_INITIALIZE_OUTPUT(MeadowVaryings, o);
    UNITY_TRANSFER_INSTANCE_ID(v, o);
    UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);

    MeadowDeformation blade = MeadowDeform(v);
    o.pos = UnityWorldToClipPos(blade.positionWS);
    o.worldPos = blade.positionWS;
    o.normalWS = blade.normalWS;
    o.upWS = blade.upWS;
    o.tint = blade.tint;
    o.uv = float4(TRANSFORM_TEX(v.uv, _MainTex), v.uv.xy);
    o.heightVisibility = float4(blade.heightMask, blade.visibility, blade.seed, blade.plume);
    #if defined(MEADOW_PROCEDURAL_COMMON_INCLUDED)
        o.bladeSeed = blade.seed;
    #endif
    o.vertexLight.w = blade.windWave;
    #if defined(VERTEXLIGHT_ON) && !defined(MEADOW_FORWARD_ADD)
        o.vertexLight.xyz = Shade4PointLights(unity_4LightPosX0, unity_4LightPosY0,
            unity_4LightPosZ0, unity_LightColor[0].rgb, unity_LightColor[1].rgb,
            unity_LightColor[2].rgb, unity_LightColor[3].rgb,
            unity_4LightAtten0, blade.positionWS, blade.upWS);
    #endif
    v.vertex = mul(unity_WorldToObject, float4(blade.positionWS, 1));
    UNITY_TRANSFER_SHADOW(o, float2(0, 0));
    UNITY_TRANSFER_FOG(o, o.pos);
    return o;
}

half4 MeadowFragment(MeadowVaryings i, float facing : VFACE) : SV_Target
{
    // LOD fade is instanced data too; restore the index before fragment clipping.
    UNITY_SETUP_INSTANCE_ID(i);
    UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
    #if defined(MEADOW_FORWARD_ADD)
        clip(_AdditionalLights - 0.5);
    #endif
    float seed = i.heightVisibility.z;
    #if defined(MEADOW_PROCEDURAL_COMMON_INCLUDED)
        seed = i.bladeSeed;
    #endif
    // In opaque procedural FORWARD_BASE (no alpha cutout and no feathered plumes), visibility & LOD crossfade are
    // already collapsed in the vertex shader — omitting clip() unlocks GPU hardware Early-Z / Hi-Z occlusion!
    #if !defined(MEADOW_PROCEDURAL_COMMON_INCLUDED) || defined(_ALPHATEST_ON) || defined(_MEADOW_ALPHATOMASK) || defined(MEADOW_FORWARD_ADD)
        MeadowClip(i.uv.xy, i.heightVisibility.y);
        MeadowLodClip(seed);
    #endif
    half coverage = 1;
    half3 crownTexTint = half3(1, 1, 1);
    #if defined(MEADOW_PROCEDURAL_COMMON_INCLUDED) && defined(_MEADOW_ALPHATOMASK)
        coverage = MeadowPlumeSample(i.uv.zw, i.heightVisibility.w, seed, crownTexTint);
    #endif

    half3 albedo = i.tint * crownTexTint;
    #if defined(MEADOW_PROCEDURAL_COMMON_INCLUDED)
        if (i.heightVisibility.w > 0.9h && i.heightVisibility.w < 1.5h)
        {
            // Silky pampas / reed plume volumetric depth: luminous silver-ivory feather tips around soft warm-cream rachis core.
            half spineEdge = smoothstep(0.06h, 0.54h, abs(i.uv.z - 0.5h) * 2.0h);
            half plumeGrad = lerp(0.88h, 1.05h, spineEdge) * lerp(0.90h, 1.05h, saturate(i.uv.w));
            albedo *= plumeGrad;
        }
        else if (i.heightVisibility.w > 1.5h && i.heightVisibility.w < 2.5h)
        {
            // Recurved spider lily umbel depth: velvety deep burgundy throat -> vibrant scarlet petal tips.
            half throatGrad = lerp(0.74h, 1.08h, smoothstep(0.05h, 0.62h, saturate(i.uv.w)));
            albedo *= throatGrad;
        }
        else if (i.heightVisibility.w > 2.5h && i.heightVisibility.w < 3.5h)
        {
            // Radial wildflower cup depth: softly shaded inner bowl -> rich mid-petal -> translucent petal rim + golden pollen heart.
            half heartR = length(i.uv.zw - 0.5h);
            half petalBowl = lerp(0.76h, 1.08h, smoothstep(0.08h, 0.42h, heartR));
            half petalRim = smoothstep(0.28h, 0.48h, heartR) * 0.08h;
            albedo = albedo * petalBowl + albedo * petalRim;
            half heartMask = smoothstep(0.115h, 0.068h, heartR) * saturate(1.0h - _CrownEmission * 1.4h);
            albedo = lerp(albedo, half3(0.98h, 0.74h, 0.16h) * crownTexTint, heartMask);
        }
        else if (i.heightVisibility.w > 3.5h && i.heightVisibility.w < 4.5h)
        {
            // Fluffy arctic cotton-grass puffball: soft spherical underside shadow & downy core volume.
            half puffR = length(i.uv.zw - 0.5h);
            half puffVol = lerp(1.05h, 0.84h, smoothstep(0.14h, 0.48h, puffR)) * lerp(0.84h, 1.04h, saturate(i.uv.w));
            albedo *= puffVol;
        }
    #endif
    #if defined(_ALPHATEST_ON)
        albedo *= tex2D(_MainTex, i.uv.xy).rgb;
    #elif defined(MEADOW_PROCEDURAL_COMMON_INCLUDED)
        UNITY_BRANCH
        if (i.heightVisibility.w < 0.5h && _MainTex_TexelSize.z > 8.0)
        {
            // Zero-discard opaque CC0 scanned reed/grass blade surface texture (preserves 100% hardware Early-Z, fades cleanly at distance).
            half bladeTexAA = 1.0h - smoothstep(0.08h, 0.32h, max(fwidth(i.uv.z), fwidth(i.uv.w)));
            half3 bladeSample = tex2D(_MainTex, i.uv.zw).rgb;
            albedo *= lerp(half3(1, 1, 1), bladeSample, bladeTexAA);
        }
    #endif
    #if defined(MEADOW_PROCEDURAL_COMMON_INCLUDED)
        if (_LeafVeinStrength > 0.001h && i.heightVisibility.w < 0.5h)
        {
            // Procedural 1D longitudinal leaf micro-veins + V-shaped midrib crease self-shading (fwidth anti-aliased, 0 texture reads).
            half bladeU = i.uv.z;
            half veinAA = 1.0h - smoothstep(0.06h, 0.24h, fwidth(bladeU));
            half centered = abs(bladeU - 0.5h) * 2.0h;
            half midrib = exp(-pow(centered * 4.2h, 2.0h));
            half vGroove = smoothstep(0.05h, 0.42h, centered) * (1.0h - smoothstep(0.42h, 0.92h, centered));
            half veins = sin(bladeU * 31.4159h) * 0.5h + 0.5h;
            half microShade = 0.91h + veins * 0.11h + midrib * 0.13h - vGroove * 0.06h;
            albedo *= lerp(1.0h, microShade, saturate(_LeafVeinStrength) * veinAA);
        }
    #endif
    half3 upNorm = dot(i.upWS, i.upWS) > 1e-6h ? normalize(i.upWS) : half3(0, 1, 0);
    half3 normalNorm = dot(i.normalWS, i.normalWS) > 1e-6h ? normalize(i.normalWS) : upNorm;
    bool isCrown = false;
    bool isBotanicalCrown = false;
    bool hasDomeNormal = false;
    #if defined(MEADOW_PROCEDURAL_COMMON_INCLUDED)
        isCrown = i.heightVisibility.w > 0.5h;
        isBotanicalCrown = i.heightVisibility.w > 0.9h;
        hasDomeNormal = isCrown || (_BladeStyle > 0.5);
    #endif
    #if defined(_MEADOW_NPR)
        hasDomeNormal = true;
    #endif
    half fragDist = (half)distance(i.worldPos, MeadowCameraPosition());
    half antiFlip = smoothstep(8.0h, 38.0h, fragDist) * saturate(_SpecularAntialiasing);
    // Never invert synthetic upward dome/crown normals on backfaces; smoothly damp VFACE flips at mid-distance to prevent sub-pixel strobing.
    half3 geomFaceNormal = normalNorm * (facing >= 0 ? 1 : -1);
    half3 faceNormal = hasDomeNormal ? normalNorm : lerp(geomFaceNormal, upNorm, antiFlip * 0.74h);
    half3 nRaw = lerp(upNorm, faceNormal, _NormalBlend);
    half3 n = dot(nRaw, nRaw) > 1e-6h ? normalize(nRaw) : upNorm;
    float3 lRaw = UnityWorldSpaceLightDir(i.worldPos);
    half3 l = (half3)MeadowSafeNormalize(lRaw, float3(0, 1, 0));
    half crownKind = 0;
    #if defined(MEADOW_PROCEDURAL_COMMON_INCLUDED)
        if (i.heightVisibility.w > 1.5h && i.heightVisibility.w < 3.5h) crownKind = 2;
        else if (i.heightVisibility.w > 0.9h && i.heightVisibility.w < 4.5h) crownKind = 1;
    #endif
    if (isBotanicalCrown)
    {
        // Soft omnidirectional scattering prevents dead backface greys while retaining genuine 3D sunlit-vs-shaded crown volume.
        float scatterW = crownKind > 1.5h ? 0.24 : 0.34;
        float3 scatterN = MeadowSafeNormalize((float3)upNorm * 0.72 + (float3)l * 0.42, (float3)upNorm);
        n = (half3)MeadowSafeNormalize(lerp((float3)n, scatterN, scatterW), scatterN);
    }
    half3 viewRaw = UnityWorldSpaceViewDir(i.worldPos);
    half3 viewDirection = dot(viewRaw, viewRaw) > 1e-8 ? normalize(viewRaw) : half3(0, 0, 1);
    half diffuse = saturate((dot(n, l) + _LightWrap) / (1 + _LightWrap));
    UNITY_LIGHT_ATTENUATION(attenuation, i, i.worldPos);
    // Shadow strength may soften shadows, but must not remove point-light falloff.
    // Airy white silk plumes scatter softly (0.24x shadow); solid petals integrate naturally (0.44x shadow) so flowers never float like stickers.
    #if !defined(POINT) && !defined(SPOT) && !defined(POINT_COOKIE) && !defined(DIRECTIONAL_COOKIE)
        half crownShadowFactor = (crownKind > 0.5h && crownKind < 1.5h) ? 0.24h : 0.44h;
        half effectiveShadowStrength = isBotanicalCrown ? (_ShadowStrength * crownShadowFactor) : _ShadowStrength;
        attenuation = lerp(1, attenuation, effectiveShadowStrength);
        #if defined(MEADOW_STYLE_LIGHTING)
            attenuation *= MeadowCloudShadow(i.worldPos);
        #endif
    #endif
    half crownHeight = isBotanicalCrown ? max(crownKind > 1.5h ? 0.62h : 0.74h, i.heightVisibility.x) : i.heightVisibility.x;
    #if defined(MEADOW_STYLE_LIGHTING)
    half3 color = MeadowStyleLight(albedo, n, upNorm, i.worldPos,
        viewDirection, l, attenuation, crownHeight, i.vertexLight.xyz, crownKind);
    #if !defined(MEADOW_FORWARD_ADD)
        half sunCatch = saturate(dot(n, l) * 0.55h + 0.55h);
        if (crownKind < 1.5h)
            color += MeadowStylizedWindHighlight(albedo, i.vertexLight.w, i.heightVisibility.x, attenuation, _LightColor0.rgb, seed, sunCatch, antiFlip);
        #if defined(MEADOW_PROCEDURAL_COMMON_INCLUDED)
            if (_CrownEmission > 0.001h && i.heightVisibility.w > 0.5h)
                color += albedo * (_CrownEmission * lerp(0.35h, 1.25h, saturate(i.uv.w)));
        #endif
    #endif
    #else
    half backlight = pow(saturate(dot(viewDirection, -l)), max(0.01h, _TranslucencyPower))
                     * _Translucency * lerp(0.25, 1, i.heightVisibility.x);
    half3 halfway = Unity_SafeNormalize(float3(l) + float3(viewDirection));
    half highlight = pow(saturate(dot(n, halfway)), max(0.01h, _SpecularPower)) * _Specular * i.heightVisibility.x;
    half3 color = (albedo * (diffuse + backlight) + highlight)
                  * _LightColor0.rgb * attenuation;
    #endif

    #if !defined(MEADOW_FORWARD_ADD)
        #if !defined(MEADOW_STYLE_LIGHTING)
        half rootAO = lerp(_RootOcclusion, 1, i.heightVisibility.x);
        half3 ambient = max(0, ShadeSH9(half4(upNorm, 1)));
        color += albedo * (ambient * _AmbientStrength + i.vertexLight.xyz) * rootAO;
        #endif
        UNITY_APPLY_FOG(i.fogCoord, color);
    #else
        UNITY_APPLY_FOG_COLOR(i.fogCoord, color, half3(0, 0, 0));
    #endif
    #if defined(MEADOW_PROCEDURAL_COMMON_INCLUDED) && !defined(_MEADOW_ALPHATOMASK)
        coverage = lerp(1.0h, coverage, saturate(_MeadowAlphaToMask));
    #endif
    return half4(color, coverage);
}

#endif
