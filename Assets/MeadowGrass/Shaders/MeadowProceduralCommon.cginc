#ifndef MEADOW_PROCEDURAL_COMMON_INCLUDED
#define MEADOW_PROCEDURAL_COMMON_INCLUDED

#include "MeadowGrassCommon.cginc"
#include "MeadowEnvironment.cginc"

sampler2D _GrassData, _CellLookup, _VectorWind, _GroundColorMap, _CrownTex;
float4 _GrassData_TexelSize, _CrownTex_TexelSize, _GridSpec, _BladeSize, _Population, _GroundColorBounds;
float _CellSize, _Coverage, _SlopeAlignment;
float _ClumpCoherence, _BladeRoundness, _ViewFacing, _TipDroop, _InterleavedDirections;
float _SideCurve, _BladeTwist, _BladeTaper;
float4 _PlumeColor, _StylizedWarmColor, _StylizedCoolColor;
float _PlumeDensity, _PlumeWidth, _PlumeLength, _PlumeHeight, _PlumeFeather;
float _PlumeVariation, _PlumeArch, _CrownCluster;
float _CullInMirror, _NestedLodThinning, _MeadowPlumeStyle;
float _CanopyVariation, _MacroColorMix;
float _StylizedColorMix, _NormalWaveStrength, _GroundColorBlend, _GroundColorHeight;
float _LawnStripeStrength, _LawnStripeWidth, _BladeStyle, _CrownColorVariation;

float MeadowPlumeHash(float2 p)
{
    float3 q = frac(float3(p.x, p.y, p.x) * 0.1031);
    q += dot(q, q.yzx + 33.33);
    return frac((q.x + q.y) * q.z);
}

float MeadowPlumeNoise(float2 p)
{
    float2 cell = floor(p);
    float2 f = frac(p);
    f = f * f * (3 - 2 * f);
    return lerp(lerp(MeadowPlumeHash(cell), MeadowPlumeHash(cell + float2(1, 0)), f.x),
        lerp(MeadowPlumeHash(cell + float2(0, 1)), MeadowPlumeHash(cell + 1), f.x), f.y);
}

float MeadowPlumeSample(float2 uv, float plume, float seed, out half3 crownTexTint)
{
    crownTexTint = half3(1, 1, 1);
    if (plume < 0.5) return 1;

    // High-resolution 1024x1024 Botanical Crown Atlas path (4 x 512x512 super-sampled quadrants):
    // Quadrant 0 (Top-Left):     Silky Weeping Susuki / Reed Plume (Style 1)
    // Quadrant 1 (Top-Right):    Recurved Red Spider Lily Floret (Style 2)
    // Quadrant 2 (Bottom-Left):  Painterly Multi-Blossom Wildflower (Style 3)
    // Quadrant 3 (Bottom-Right): Gossamer Cotton-Grass / Seed Puffball (Style 4)
    if (_CrownTex_TexelSize.z > 64.0 && plume > 0.9 && plume < 4.5)
    {
        float2 uvc = saturate(uv);
        // Subtle deterministic horizontal flip per seed breaks visual repetition across thousands of blooms.
        if (seed > 0.5) uvc.x = 1.0 - uvc.x;
        float2 atlasUV;
        if (plume < 1.5)
            atlasUV = float2(lerp(0.025, 0.475, uvc.x), lerp(0.512, 0.968, uvc.y));
        else if (plume < 2.5)
            atlasUV = float2(lerp(0.525, 0.975, uvc.x), lerp(0.518, 0.972, uvc.y));
        else if (plume < 3.5)
            atlasUV = float2(lerp(0.025, 0.475, uvc.x), lerp(0.025, 0.475, uvc.y));
        else
            atlasUV = float2(lerp(0.525, 0.975, uvc.x), lerp(0.025, 0.475, uvc.y));

        half4 texSample = tex2D(_CrownTex, atlasUV);
        crownTexTint = lerp(half3(1, 1, 1), texSample.rgb, 0.92h);

        // Preserve fine silk hairs & stamen filaments across mip levels and non-MSAA captures.
        float uvDeriv = max(fwidth(uv.x), fwidth(uv.y));
        float mipBoost = lerp(1.0, 1.42, saturate(uvDeriv * 9.0));
        float rawAlpha = texSample.a * mipBoost;
        #if defined(MEADOW_SHADOW_PASS)
            // Soft airy plumes & blossoms cast minimal soft shadow core without turning neighboring white plumes grey!
            if (plume < 1.5 || plume > 3.5) clip(-1);
            clip(rawAlpha - 0.55);
            return 1;
        #else
            float alpha;
            if (plume < 1.5)
            {
                // Soft photographic CC0 pampas/reed silk feather transition: preserves delicate downy hairs without jagged paper spikes.
                alpha = smoothstep(0.10, 0.76, rawAlpha);
            }
            else if (plume > 3.5)
            {
                // Real CC0 cotton-grass puffball: feathery downy outer fibers around crisp core.
                alpha = smoothstep(0.14, 0.72, rawAlpha);
            }
            else
            {
                alpha = saturate((rawAlpha - 0.10) / max(0.42, 0.64 - saturate(_PlumeFeather) * 0.16));
            }
            clip(alpha - 0.02);
            return alpha;
        #endif
    }

    float edge = abs(uv.x * 2 - 1);
    if (plume > 0.5 && plume < 1.5 && _MeadowPlumeStyle > 0.5 && _MeadowPlumeStyle < 1.5)
    {
        // Style 1: Silky Susuki / Pampas plume — airy feathered silk filament tassel.
        float v = saturate(uv.y);
        // Graceful slender plume envelope tapering gently to a long silky hair-like point.
        float bodyProfile = smoothstep(0.0, 0.12, v) * pow(max(0.001, sin(pow(v, 0.68) * 3.14159265)), 0.65);
        // Slim central rachis + fine wispy downy hairs sweeping upward & outward from the spine.
        float coreHalf = bodyProfile * lerp(0.55, 0.24, saturate(_PlumeFeather));
        float hairPhase = v * (48.0 + seed * 16.0) - edge * 10.5 + seed * 19.7;
        float finePhase = v * 92.0 - edge * 18.0 + seed * 37.3;
        float hairNoise = MeadowPlumeNoise(float2(v * 22.0 + seed * 13.1, edge * 11.0 + seed * 7.3));
        float primaryHairs = 0.5 + 0.5 * sin(hairPhase * 6.2831853 + (hairNoise - 0.5) * 2.6);
        float microHairs = 0.5 + 0.5 * sin(finePhase * 6.2831853);
        float hairDetail = 1.0 - smoothstep(0.45, 1.65, fwidth(hairPhase));
        float wispyReach = bodyProfile * lerp(0.86, 0.36 + 0.62 * (primaryHairs * 0.68 + microHairs * 0.32) * lerp(0.75, 1.12, hairNoise), saturate(_PlumeFeather) * hairDetail);
        float dist = max(coreHalf, wispyReach) - edge;
        #if defined(MEADOW_SHADOW_PASS)
            clip(dist);
            return 1;
        #else
            float alpha = saturate(dist / max(fwidth(dist), 0.0001) + 0.5);
            clip(alpha - 0.001);
            return alpha;
        #endif
    }
    if (plume > 1.5 && plume < 2.5)
    {
        // Style 2: Star Blossom / Spider Lily curved petal silhouette.
        float v = saturate(uv.y);
        float slender = saturate(_PlumeArch);
        float baseWidth = pow(max(0, sin(pow(v, lerp(0.62, 0.48, slender)) * 3.14159265)), lerp(0.55, 0.92, slender));
        float tipPinch = lerp(1.0, 0.42 + 0.58 * (1.0 - v), slender * saturate(_PlumeFeather));
        float petalHalf = max(0.06, baseWidth * tipPinch);
        float dist = petalHalf - edge;
        #if defined(MEADOW_SHADOW_PASS)
            clip(dist);
            return 1;
        #else
            float alpha = saturate(dist / max(fwidth(dist), 0.0001) + 0.5);
            clip(alpha - 0.001);
            return alpha;
        #endif
    }
    if (plume > 2.5 && plume < 3.5)
    {
        // Style 3: Pagoda Flower Spike (Lavender / Alpine Lupine / Salvia) — tiered bud clusters tapering to a crisp spire.
        float v = saturate(uv.y);
        float spire = pow(max(0.001, 1.0 - v), 0.52) * smoothstep(0.0, 0.14, v);
        float budPhase = v * (13.0 + seed * 5.0);
        float tierBump = 0.76 + 0.24 * (0.5 + 0.5 * sin(budPhase * 6.2831853 + edge * 3.2));
        float budNoise = MeadowPlumeNoise(float2(v * 14.0 + seed * 17.3, edge * 5.5 + seed * 9.1));
        float halfW = spire * lerp(1.0, tierBump * lerp(0.75, 1.15, budNoise), saturate(_PlumeFeather));
        float dist = max(0.04, halfW) - edge;
        #if defined(MEADOW_SHADOW_PASS)
            clip(dist);
            return 1;
        #else
            float alpha = saturate(dist / max(fwidth(dist), 0.0001) + 0.5);
            clip(alpha - 0.001);
            return alpha;
        #endif
    }
    if (plume > 3.5 && plume < 4.5)
    {
        // Style 4: Backlit Spherical Puff Globe (Dandelion Seed Head / Arctic Cotton-Grass) — radial fine seed corona + soft core.
        float2 p = uv * 2.0 - 1.0;
        float r = length(p);
        float ang = atan2(p.y, p.x);
        float rays = 0.5 + 0.5 * sin(ang * (22.0 + floor(seed * 8.0)) + seed * 19.3);
        float fineRays = 0.5 + 0.5 * sin(ang * 44.0 - r * 8.0 + seed * 31.1);
        float fuzz = MeadowPlumeNoise(float2(ang * 5.0 + seed * 11.7, r * 8.0));
        float outerRadius = lerp(0.92, 0.72 + 0.25 * (rays * 0.65 + fineRays * 0.35) * lerp(0.75, 1.12, fuzz), saturate(_PlumeFeather));
        float coreFill = smoothstep(0.42, 0.16, r);
        float strandMask = lerp(1.0, saturate(0.32 + 0.74 * (rays * 0.7 + fineRays * 0.3) + coreFill * 0.7), saturate(_PlumeFeather) * smoothstep(0.22, 0.88, r));
        float dist = (outerRadius - r) * strandMask;
        #if defined(MEADOW_SHADOW_PASS)
            clip(dist - 0.02);
            return 1;
        #else
            float alpha = saturate(dist / max(fwidth(dist), 0.0001) + 0.5);
            clip(alpha - 0.001);
            return alpha;
        #endif
    }
    if (plume > 4.5)
    {
        // Style 5: Heavy Golden Wheat Ear (high _PlumeArch) OR Upright Velvety Marsh Cattail (low _PlumeArch).
        float v = saturate(uv.y);
        float isWheat = smoothstep(0.35, 0.65, saturate(_PlumeArch));
        // Smooth velvet sausage capsule with thin top spire for Marsh Cattails:
        float cattailBody = smoothstep(0.0, 0.09, v) * smoothstep(0.92, 0.80, v) * 0.78;
        float cattailSpire = step(0.84, v) * lerp(0.14, 0.03, saturate((v - 0.84) / 0.16));
        float cattailHalf = max(cattailBody, cattailSpire);
        // Braided grain-kernel fusiform ear + fine wheat awns for Golden Wheat Harvest:
        float wheatBody = pow(max(0.001, sin(pow(v, 0.82) * 3.14159265)), 0.55) * (0.76 + 0.16 * sin(v * 42.0 + seed * 12.0));
        float awnWave = 0.5 + 0.5 * sin(v * 58.0 - edge * 14.0 + seed * 19.0);
        float awns = wheatBody + saturate(_PlumeFeather) * 0.24 * smoothstep(0.55, 0.92, awnWave) * smoothstep(0.12, 0.45, v);
        float halfW = lerp(cattailHalf, min(0.98, awns), isWheat);
        float dist = halfW - edge;
        #if defined(MEADOW_SHADOW_PASS)
            clip(dist);
            return 1;
        #else
            float alpha = saturate(dist / max(fwidth(dist), 0.0001) + 0.5);
            clip(alpha - 0.001);
            return alpha;
        #endif
    }
    float strand = sin(uv.y * 190 - edge * 26 + seed * 6.28) * 0.5 + 0.5;
    // Reduce subpixel feather contrast in the distance to avoid glittering holes.
    float detail = 1 - saturate(fwidth(uv.y) * 50);
    float strandWidth = lerp(1.01, lerp(0.65, 0.12, edge), _PlumeFeather * detail);
    float legacyMask = max(0.065 - edge, strandWidth - strand);
    if (_PlumeArch <= 0)
    {
        clip(legacyMask); clip(0.99 - edge); return 1;
    }
    // Jittered branch roots, unequal reach and fine side hairs leave real gaps inside the plume.
    float across = uv.x * 2 - 1;
    float plumeSide = step(0, across);
    float phaseNoise = MeadowPlumeNoise(float2(uv.y * 3.7 + seed * 19.3, plumeSide * 5.1 + seed * 31.7));
    float branchCount = 11 + seed * 4;
    float phase = uv.y * branchCount + (phaseNoise - 0.5) * 0.85;
    float branchBase = floor(phase - edge * 2.4);
    float branchPixels = fwidth(phase) + fwidth(edge) * 3.2;
    float hairPixels = fwidth(phase) * 5.3 + fwidth(edge) * 14.3;
    float branchDetail = 1 - smoothstep(0.8, 2.2, branchPixels);
    float hairDetail = 1 - smoothstep(0.45, 1.4, hairPixels);
    float branches = -1;
    [unroll]
    for (int branchIndex = -1; branchIndex <= 1; branchIndex++)
    {
        float branchId = branchBase + branchIndex;
        float random = MeadowPlumeHash(float2(branchId + plumeSide * 43.1, seed * 97.3));
        float3 variation = frac(random * float3(17.173, 37.719, 73.317));
        float reach = lerp(0.52, 0.99, variation.z);
        float rise = lerp(2, 2.8, variation.y);
        float center = branchId + lerp(0.18, 0.82, variation.x) + edge * rise;
        center += edge * edge * (variation.z - 0.5) * 0.2;
        float offset = abs(phase - center);
        float thickness = lerp(0.105, 0.028, saturate(edge / reach)) * lerp(0.7, 1.35, variation.y);
        float stem = min(thickness - offset, reach - edge);
        float hairPhase = phase * 5.3 - edge * 14.3 + random * 29.7;
        float hairId = floor(hairPhase);
        float hairRandom = MeadowPlumeHash(float2(hairId + branchId * 7.1, seed * 53.9 + plumeSide * 19.7));
        float hairDistance = abs(frac(hairPhase) - lerp(0.18, 0.82, hairRandom));
        float hairWidth = lerp(0.075, 0.18, frac(hairRandom * 31.17)) * hairDetail;
        float hairs = min(hairWidth - hairDistance, lerp(0.2, 0.38, variation.x) - offset);
        hairs = min(hairs, reach + 0.08 - edge);
        branches = max(branches, max(stem, hairs));
    }
    float organicMask = max(0.045 - edge, branches);
    // Merge unresolved branches only once the head is a few pixels wide.
    float distantMask = 0.79 + (phaseNoise - 0.5) * 0.2 - edge;
    organicMask = lerp(distantMask * 0.12, organicMask, branchDetail);
    organicMask = lerp((0.95 - edge) * 0.2, organicMask, saturate(_PlumeFeather));
    float mask = lerp(legacyMask, organicMask, smoothstep(0, 0.5, _PlumeArch));
    #if defined(MEADOW_SHADOW_PASS)
        clip(mask); clip(0.99 - edge);
        return 1;
    #else
        // Keep fine branches continuous across MSAA samples instead of flipping whole pixels.
        float alpha = saturate(mask / max(fwidth(mask), 0.0001) + 0.5);
        alpha *= saturate((0.99 - edge) / max(fwidth(edge), 0.0001) + 0.5);
        clip(alpha - 0.001);
        return alpha;
    #endif
}

float MeadowPlumeClip(float2 uv, float plume, float seed)
{
    half3 unusedTint;
    return MeadowPlumeSample(uv, plume, seed, unusedTint);
}

float4 MeadowRecord(float address)
{
    float2 uv = float2(fmod(address, _GrassData_TexelSize.z), floor(address * _GrassData_TexelSize.x));
    return tex2Dlod(_GrassData, float4((uv + 0.5) * _GrassData_TexelSize.xy, 0, 0));
}

float3 MeadowDecodeNormal(float2 p)
{
    float3 n = float3(p.x, 1 - abs(p.x) - abs(p.y), p.y);
    float fold = saturate(-n.y);
    n.x += n.x >= 0 ? -fold : fold;
    n.z += n.z >= 0 ? -fold : fold;
    return normalize(n);
}

MeadowDeformation MeadowProceduralDeform(MeadowAttributes v)
{
    MeadowDeformation o;
    UNITY_INITIALIZE_OUTPUT(MeadowDeformation, o);
    float3 origin = mul(unity_ObjectToWorld, float4(0, 0, 0, 1)).xyz;
    o.positionWS = origin;
    o.upWS = o.normalWS = float3(0, 1, 0);
    o.tint = half3(0, 0, 0);
    o.heightMask = 0;
    o.visibility = 0;
    o.seed = 0;
    o.shadowVisibility = 0;
    o.plume = 0;
    o.windWave = 0;
    bool cellActive = !((_CullInMirror > 0.5 || _UdonMeadowMirrorCull > 0.5)
        && (_VRChatMirrorMode > 0.5 || _VRChatFaceMirrorMode > 0.5));
    // A conservative horizontal bound avoids atlas reads for wholly invisible cells.
    float cellDistance = length(origin.xz - MeadowCameraPosition().xz);
    float3 quality = MeadowQuality();
    float cellRadius = _CellSize * 0.708 + _Population.y;
    #if defined(MEADOW_SHADOW_PASS)
        if (cellDistance > max(_ShadowFadeStart + 0.1, _ShadowFadeEnd) * quality.z + cellRadius) cellActive = false;
    #endif
    if (_DistanceFade > 0.5 && _MeadowPaintPreview < 0.5
        && cellDistance > max(_FadeStart + 0.1, _FadeEnd) * quality.y + cellRadius) cellActive = false;
    float2 cell = floor(origin.xz / _CellSize) - _GridSpec.xy;
    if (any(cell < 0) || any(cell >= _GridSpec.zw)) cellActive = false;
    UNITY_BRANCH
    if (cellActive)
    {
    float4 header = tex2Dlod(_CellLookup, float4((cell + 0.5) / _GridSpec.zw, 0, 0));
    float slot = floor(v.vertex.x + 0.5);
    bool slotValid = header.x >= 0.5 && slot < header.y;
    // Packed flower meshes address a small candidate list; leaves retain their original slots.
    bool compactFlower = v.vertex.z > 2.5;
    if (slotValid && compactFlower)
    {
        if (slot >= header.w) slotValid = false;
        else
        {
            slot = MeadowRecord((header.x - 1 + slot) * 3 + 2).w - 1;
            if (slot < 0 || slot >= header.y) slotValid = false;
        }
    }
    UNITY_BRANCH
    if (slotValid)
    {
    float address = (header.x - 1 + slot) * 3;
    float4 rootScale = MeadowRecord(address);
    float4 normalSeed = MeadowRecord(address + 1);
    float blade = floor(v.vertex.y + 0.5);
    float geometry = v.vertex.z - (compactFlower ? 2 : 0);
    bool isPlume = geometry > 0.5 && geometry < 1.5;
    bool isStalk = geometry > 1.5;
    bool isFlower = isPlume || isStalk;
    int plumeStyle = (int)clamp(floor(_MeadowPlumeStyle + 0.5), 0, 5);
    o.plume = isPlume ? (plumeStyle == 0 ? 0.75 : plumeStyle) : 0;
    // Unpack ribbon index and LOD ribbon count (legacy style 0 leaves ribbonCount=2).
    float ribbon = fmod(blade, 16);
    float ribbonCount = floor(blade / 16);
    if (ribbonCount < 0.5) ribbonCount = 2;
    if (isFlower) blade = 0;
    float seed = frac(normalSeed.w + blade * 0.618033989);
    float random = frac(normalSeed.w * 17.173 + blade * 0.754877666);
    float3 upRaw = lerp(float3(0, 1, 0), MeadowDecodeNormal(normalSeed.xy), _SlopeAlignment);
    float3 up = dot(upRaw, upRaw) > 1e-6 ? normalize(upRaw) : float3(0, 1, 0);
    float3 tangentX = normalize(cross(abs(up.z) > 0.95 ? float3(1, 0, 0) : float3(0, 0, 1), up));
    float3 tangentZ = cross(up, tangentX);
    int bladeStyle = (int)clamp(floor(_BladeStyle + 0.5), 0, 5);
    float bladeCount = max(1, _Population.x);
    float bladeFrac = saturate(blade / bladeCount); // 0 = inner/center hero blade, ~1 = outer perimeter blade
    float originalAngle = normalSeed.z + blade * 2.39996323;
    float radiusNorm = sqrt(random);
    if (!isFlower && bladeStyle == 0)
    {
        // Dual-layer realistic clump: inner 70% tall silk blades + outer 30% wider-reaching understory thatch bridging ground gaps!
        radiusNorm = bladeFrac < 0.70
            ? lerp(0.06, 0.82, sqrt(bladeFrac / 0.70)) * lerp(0.80, 1.15, random)
            : lerp(0.78, 1.28, (bladeFrac - 0.70) / 0.30) * lerp(0.88, 1.16, random);
    }
    else if (!isFlower && bladeStyle == 1)
    {
        // Painterly Clump: overlapping brushstroke cluster bridging neighboring tufts seamlessly.
        radiusNorm = lerp(0.08, 1.18, pow(bladeFrac, 0.78)) * lerp(0.80, 1.15, random);
    }
    else if (!isFlower && bladeStyle == 2)
    {
        // Radial Starburst Clump: compact hero core + outer ground-covering skirt.
        radiusNorm = lerp(0.06, 1.05, pow(bladeFrac, 0.82)) * lerp(0.78, 1.16, random);
    }
    else if (!isFlower && bladeStyle == 3)
    {
        // Velvet Mound Tuft: continuous pillowy velvet cover.
        radiusNorm = lerp(0.10, 1.16, sqrt(bladeFrac));
    }
    else if (!isFlower && bladeStyle == 5)
    {
        // Tundra Moss Cushion: tightly packed concentric rosette pillow mound.
        radiusNorm = lerp(0.05, 1.12, sqrt(bladeFrac));
    }
    float radius = radiusNorm * _Population.y;
    float3 radialDirWS = tangentX * cos(originalAngle) + tangentZ * sin(originalAngle);
    float3 root = origin + rootScale.xyz + radius * radialDirWS;
    float cameraDistance = distance(root, MeadowCameraPosition());
    float qualityDistance = cameraDistance / quality.y;
    float densityT = saturate((qualityDistance - _DensityStart) / max(0.1, _DensityEnd - _DensityStart));
    float density = lerp(1, _Population.z, smoothstep(0, 0.5, densityT));
    density = lerp(density, _Population.w, smoothstep(0.5, 1, densityT));
    density = lerp(density * quality.x, 1, saturate(_MeadowPaintPreview));
    float distanceFade = lerp(1, 1 - smoothstep(_FadeStart, max(_FadeStart + 0.1, _FadeEnd), qualityDistance), _DistanceFade);
    distanceFade = lerp(distanceFade, 1, saturate(_MeadowPaintPreview));
    float densityRank = _NestedLodThinning > 0.5
        ? (blade + frac(normalSeed.w * 7.13 + blade * 0.17)) / max(1, _Population.x)
        : seed;
    float visibility = saturate((density - densityRank * 0.92) / 0.08)
        * saturate((distanceFade - seed * 0.85) / 0.15);
    float colonyHeightScale = 1.0;
    if (isFlower)
    {
        float colonyMask = 1.0;
        if (_CrownCluster > 0.001)
        {
            // Natural 3-5m botanical drift/flowerbed clustering: organic blooms across foreground & hillside without empty 10m deserts!
            float cBroad = MeadowNoise(root.xz / 4.4 + float2(7.3, 14.9));
            float cMid = MeadowNoise(root.xz / 1.9 + float2(21.7, 5.3));
            float colony = cBroad * 0.65 + cMid * 0.35;
            float threshold = lerp(0.0, 0.43, saturate(_CrownCluster));
            float jitter = (frac(normalSeed.w * 13.71) - 0.5) * 0.10;
            colonyMask = step(threshold, colony + jitter);
            colonyHeightScale = lerp(0.85, 1.08, saturate((colony - threshold) * 3.2));
        }
        visibility *= step(frac(normalSeed.w * 37.17), _PlumeDensity) * step(0.0001, _PlumeDensity) * colonyMask;
    }
    o.positionWS = root;
    o.upWS = o.normalWS = up;
    o.seed = seed;
    o.visibility = visibility;
    o.heightMask = v.uv.y;
    float shadow = 1 - smoothstep(_ShadowFadeStart, max(_ShadowFadeStart + 0.1, _ShadowFadeEnd), cameraDistance / quality.z);
    o.shadowVisibility = saturate((shadow - seed * 0.85) / 0.15);
    bool bladeActive = visibility > 0.001;
    #if defined(LOD_FADE_CROSSFADE)
        // Collapse whole crossfaded blades in the vertex shader so opaque forward passes can eliminate fragment clip() and unlock hardware Early-Z.
        float lodSign = unity_LODFade.x > 0 ? 1 : -1;
        if (bladeActive && (unity_LODFade.x - seed * lodSign < 0))
        {
            o.visibility = 0;
            o.shadowVisibility = 0;
            bladeActive = false;
        }
    #endif
    #if defined(MEADOW_SHADOW_PASS)
        if (visibility * o.shadowVisibility <= 0.05) bladeActive = false;
    #endif
    UNITY_BRANCH
    if (bladeActive)
    {
    // Defer the clump texel read until after distance/LOD visibility early-out.
    float4 clump = MeadowRecord(address + 2);
    float clusterAngle = clump.x;
    float2 facing = normalize(lerp(float2(sin(originalAngle), cos(originalAngle)),
        float2(sin(clusterAngle), cos(clusterAngle)), _ClumpCoherence * 0.85) + 0.0001);
    if (!isFlower && _InterleavedDirections > 0)
    {
        // Continuous golden-angle cross-weave: eliminates mechanical X-hatching and parallel wire look.
        float organicWave = sin(blade * 2.39996323 + normalSeed.w * 6.2831853);
        float turn = organicWave * 0.96 * saturate(_InterleavedDirections);
        float turnSin, turnCos;
        sincos(turn, turnSin, turnCos);
        facing = float2(facing.x * turnCos + facing.y * turnSin, facing.y * turnCos - facing.x * turnSin);
    }
    float3 forward = tangentX * facing.x + tangentZ * facing.y;
    if (!isFlower && bladeStyle == 1)
    {
        // Painterly Clump: outer blades fan gracefully outward around the sculpted tuft center.
        forward = MeadowSafeNormalize(lerp(forward, radialDirWS, 0.35 + 0.45 * bladeFrac), radialDirWS);
    }
    else if (!isFlower && bladeStyle == 2)
    {
        // Radial Starburst Clump: bold radial starburst splay from the compact tuft root.
        forward = MeadowSafeNormalize(lerp(radialDirWS, forward, 0.22), radialDirWS);
    }
    else if (!isFlower && bladeStyle == 3)
    {
        // Velvet Mound Tuft: gentle dome outward radiate.
        forward = MeadowSafeNormalize(lerp(radialDirWS, forward, 0.38), radialDirWS);
    }
    else if (!isFlower && bladeStyle == 5)
    {
        // Tundra Moss Cushion: true radial rosette splay forming a domed moss pillow.
        forward = MeadowSafeNormalize(lerp(radialDirWS, forward, 0.14), radialDirWS);
    }
    float stripeDir = 0;
    if (!isFlower && _LawnStripeStrength > 0.001)
    {
        // Alternating mowed-lawn roller bands gently tilt adjacent lanes opposite ways for park/turf sheen.
        float lane = sin(root.x * (3.14159265 / max(0.5, _LawnStripeWidth)));
        stripeDir = smoothstep(-0.22, 0.22, lane) * 2.0 - 1.0;
        forward = MeadowSafeNormalize(lerp(forward, tangentX * stripeDir, saturate(_LawnStripeStrength) * 0.55), tangentX * stripeDir);
    }
    float3 side = MeadowSafeNormalize(cross(up, forward), tangentX);

    float t = v.uv.y;
    if (!isFlower)
    {
        // Remap upper vertex row close to apex for true flat-sheared lawn tips (Style 4) and smooth rounded plush/moss tips (Styles 3 & 5) without extra vertices!
        if (bladeStyle == 4 && t > 0.45 && t < 0.999)
            t = lerp(t, 0.985, smoothstep(0.45, 0.90, t));
        else if ((bladeStyle == 3 || bladeStyle == 5) && t > 0.58 && t < 0.999)
            t = lerp(t, 0.86, smoothstep(0.58, 0.92, t));
    }
    float h = lerp(_BladeSize.x, _BladeSize.y, lerp(random, clump.y, _ClumpCoherence * 0.65))
        * rootScale.w * _HeightScale;
    if (!isFlower)
    {
        if (bladeStyle == 0 && bladeFrac >= 0.70)
        {
            // Understory thatch layer: shorter, ground-covering foliage hiding bare soil polygons between tufts.
            h *= lerp(0.68, 0.48, (bladeFrac - 0.70) / 0.30);
        }
        else if (bladeStyle == 1)
        {
            // Painterly Flame/Teardrop Clump: tall sculpted central hero blades flanked by shorter embracing outer leaves.
            float centerHero = lerp(1.20, 0.64, bladeFrac * bladeFrac);
            h *= centerHero;
        }
        else if (bladeStyle == 2)
        {
            // Radial Starburst Clump: distinct stepped tall-accent + mid + short outer fringe silhouette.
            float stepH = bladeFrac < 0.25 ? 1.22 : (bladeFrac < 0.65 ? 0.92 : 0.56);
            h *= stepH * lerp(0.88, 1.12, random);
        }
        else if (bladeStyle == 3)
        {
            // Plush Meadow Tuft: soft rounded mound height profile.
            h *= lerp(1.10, 0.70, bladeFrac);
        }
        else if (bladeStyle == 4)
        {
            // Sheared Flat Lawn: mower cuts all blades to a crisp uniform ceiling height!
            float lawnTarget = (_BladeSize.x + _BladeSize.y) * 0.5 * _HeightScale;
            h = lerp(h, lawnTarget * lerp(0.94, 1.04, random), 0.82);
        }
        else if (bladeStyle == 5)
        {
            // Tundra Moss Cushion: compact domed pillow center + low hugging skirt along the terrain rock.
            h *= lerp(0.96, 0.46, bladeFrac * bladeFrac);
        }
    }
    float canopyTier = 0.5;
    if (!isFlower && _CanopyVariation > 0.001)
    {
        // Multi-tier ecosystem layering: dense darker lower grass carpet + tall sweeping hero blades.
        float tierSeed = lerp(random, clump.y, 0.55);
        canopyTier = smoothstep(0.15, 0.85, tierSeed);
        float tierScale = lerp(0.64, 1.36, canopyTier);
        h *= lerp(1.0, tierScale, saturate(_CanopyVariation));
    }
    float plumeLength = _PlumeLength;
    float plumeWidthScale = 1;
    float flowerShape = 0;
    if (isFlower)
    {
        // Stalk and ribbons share these values, keeping their curve junction intact.
        flowerShape = frac(normalSeed.w * 71.371 + 0.173);
        float variation = saturate(_PlumeVariation);
        plumeLength = lerp(plumeLength, clamp(plumeLength * lerp(0.80, 1.18, flowerShape), 0.08, 0.55), variation);
        plumeWidthScale = lerp(1, lerp(0.78, 1.22, frac(normalSeed.w * 43.719)), variation);
        h *= lerp(1, lerp(0.80, 1, frac(normalSeed.w * 29.317)), variation) * colonyHeightScale;
    }
    if (isPlume)
    {
        t = plumeStyle == 0 ? (1 - plumeLength + v.uv.y * plumeLength)
          : plumeStyle == 1 ? (1 - plumeLength * 0.26)
          : plumeStyle == 2 ? (1 - plumeLength * 0.22)
          : plumeStyle == 3 ? (1 - plumeLength * 0.16)
          : plumeStyle == 4 ? (1 - plumeLength * 0.14)
          : (1 - plumeLength + v.uv.y * plumeLength);
        h *= _PlumeHeight;
    }
    if (isStalk)
    {
        t = plumeStyle == 0 ? (v.uv.y * (1 - plumeLength))
          : plumeStyle == 1 ? (v.uv.y * (1 - plumeLength * 0.26))
          : plumeStyle == 2 ? (v.uv.y * (1 - plumeLength * 0.22))
          : plumeStyle == 3 ? (v.uv.y * (1 - plumeLength * 0.16))
          : plumeStyle == 4 ? (v.uv.y * (1 - plumeLength * 0.14))
          : (v.uv.y * (1 - plumeLength));
        h *= _PlumeHeight;
    }
    float width = lerp(_BladeSize.z, _BladeSize.w, frac(random * 7.31)) * _WidthScale
        * lerp(1, min(2.0, rsqrt(max(0.02, density))), _Coverage);
    float time = lerp(_Time.y, _MeadowTimeOverride, saturate(_MeadowUseTimeOverride)) * _WindSpeed;
    float windAngle = radians(_WindDirection);
    float2 windUV = root.xz / max(1, _WindMapSize) - float2(sin(windAngle), cos(windAngle)) * time * 0.035;
    float4 windSample = tex2Dlod(_VectorWind, float4(windUV, 0, 0));
    float2 localWind = MeadowLocalWind(root, time);
    float2 wind = windSample.rg + localWind;
    o.windWave = saturate(windSample.b * saturate(_GustStrength * 1.5) + length(localWind));
    float flutter = sin(time * 6.7 + random * 6.2831853) * _FlutterStrength;
    float3 windDirection = float3(wind.x, 0, wind.y) + side * flutter;
    windDirection += MeadowInteraction(root);
    float stiffness = max(0.25, _BladeStiffness);
    windDirection /= sqrt(stiffness);
    float bend = _Bend * lerp(0.68, 1.28, clump.z);
    float droop = _TipDroop;
    if (!isFlower)
    {
        if (bladeStyle == 0 && bladeFrac >= 0.70)
        {
            bend = bend * 1.42 + 0.16;
            droop = droop * 1.25 + 0.10;
        }
        else if (bladeStyle == 1)
        {
            // Painterly Clump: upright sculpted core + sweeping arched outer petals.
            bend = lerp(bend * 0.52, bend * 1.42 + 0.24, bladeFrac);
            droop = lerp(droop * 0.60, droop * 1.12 + 0.10, bladeFrac);
        }
        else if (bladeStyle == 2)
        {
            // Radial Starburst Clump: graceful outward crescent splay from the root.
            bend = lerp(bend * 0.45, bend * 1.65 + 0.34, bladeFrac);
            droop = lerp(droop * 0.45, droop * 1.05 + 0.08, bladeFrac);
        }
        else if (bladeStyle == 3)
        {
            // Velvet Mound Tuft: soft plump dome outward curve.
            bend = lerp(0.18, 0.72, bladeFrac);
            droop = lerp(0.10, 0.35, bladeFrac);
        }
        else if (bladeStyle == 4)
        {
            // Sheared Flat Lawn: crisp nearly upright mowed turf with subtle roller stripe tilt.
            bend = lerp(0.06, 0.18, random);
            droop = 0.03;
        }
        else if (bladeStyle == 5)
        {
            // Tundra Moss Cushion: compact domed pillow hugging highland rock contours.
            bend = lerp(0.28, 1.35, bladeFrac);
            droop = lerp(0.25, 0.78, bladeFrac);
        }
    }
    if (isFlower)
    {
        float arch = saturate(_PlumeArch);
        float naturalReed = saturate(_CanopyVariation);
        if (plumeStyle == 3)
        {
            // Painterly wildflower stems sway gently in the breeze.
            bend *= 0.32;
            droop *= 0.20;
            windDirection *= 0.55;
        }
        else if (plumeStyle == 4)
        {
            // Cotton-grass / puffball stems stand slender and bob softly.
            bend *= 0.34;
            droop *= 0.22;
            windDirection *= 0.62;
        }
        else if (plumeStyle == 5)
        {
            float isWheat = smoothstep(0.35, 0.65, arch);
            bend *= lerp(0.16, 0.92, isWheat);
            droop *= lerp(0.10, 0.88, isWheat);
            windDirection *= lerp(0.36, 0.72, isWheat);
        }
        else
        {
            bend *= lerp(0.35, lerp(0.82, 1.12, flowerShape), arch) * lerp(1.0, 0.66, naturalReed);
            droop *= lerp(0.20, 0.78, arch) * lerp(1.0, 0.58, naturalReed);
            windDirection *= 0.65;
        }
    }
    float sideCurve = (random * 2 - 1) * _SideCurve;
    float3 p1Dir = up + forward * bend * 0.12;
    p1Dir += up * max(0, 0.05 - dot(p1Dir, up));
    float3 p1 = normalize(p1Dir) * (h * 0.32);
    float3 p2Dir = up + forward * bend * 0.65 + side * sideCurve + windDirection * 0.4;
    p2Dir += up * max(0, 0.05 - dot(p2Dir, up));
    float3 p2 = normalize(p2Dir) * (h * (0.72 + droop * 0.2));
    float3 p3Dir = up * (1 - droop * 0.8) + forward * bend + side * sideCurve * 1.6 + windDirection;
    p3Dir += up * max(0, 0.05 - dot(p3Dir, up));
    float3 p3 = normalize(p3Dir) * (h * (1 - droop * 0.45));
    float u = 1 - t;
    float3 curve = 3 * u * u * t * p1 + 3 * u * t * t * p2 + t * t * t * p3;
    float3 derivativeRaw = 3 * u * u * p1 + 6 * u * t * (p2 - p1) + 3 * t * t * (p3 - p2);
    float3 derivative = dot(derivativeRaw, derivativeRaw) > 1e-10 ? normalize(derivativeRaw) : up;
    float3 viewRaw = MeadowCameraPosition() - root + 0.0001;
    float3 view = dot(viewRaw, viewRaw) > 1e-8 ? normalize(viewRaw) : float3(0, 0, 1);
    float3 viewSideRaw = cross(up, view) + 0.0001;
    float3 viewSide = dot(viewSideRaw, viewSideRaw) > 1e-8 ? normalize(viewSideRaw) : side;
    viewSide *= dot(side, viewSide) >= 0 ? 1 : -1;
    float grazing = pow(max(0, 1 - abs(dot(forward, view))), 3);
    float3 sideLerpRaw = lerp(side, viewSide, grazing * _ViewFacing);
    side = dot(sideLerpRaw, sideLerpRaw) > 1e-8 ? normalize(sideLerpRaw) : side;
    float3 sideOrtho = side - derivative * dot(side, derivative);
    if (dot(sideOrtho, sideOrtho) > 1e-8) side = normalize(sideOrtho);
    else side = normalize(cross(abs(derivative.y) < 0.95 ? float3(0, 1, 0) : float3(1, 0, 0), derivative));
    if (isPlume && plumeStyle == 0)
    {
        float3 plumeSideRaw = side * cos(ribbon * 1.57079633) + cross(derivative, side) * sin(ribbon * 1.57079633);
        if (dot(plumeSideRaw, plumeSideRaw) > 1e-8) side = normalize(plumeSideRaw);
    }
    float twist = (seed * 2 - 1) * _BladeTwist * t * t;
    side = side * cos(twist) + cross(derivative, side) * sin(twist);
    float bladeWidth = width * pow(max(0, 1 - t), _BladeTaper) * (1 + 0.15 * sin(t * 3.14159265));
    if (!isFlower)
    {
        if (bladeStyle == 1)
        {
            float ghibliProfile = (0.78 + 0.36 * sin(pow(saturate(t), 0.80) * 3.14159265)) * pow(saturate(1.0 - t * 0.97), 0.68);
            bladeWidth = width * 0.98 * ghibliProfile;
        }
        else if (bladeStyle == 2)
        {
            float animeProfile = lerp(0.82, 1.10, smoothstep(0.0, 0.28, t)) * pow(saturate(1.0 - t * 0.98), max(0.58, _BladeTaper * 0.85));
            bladeWidth = width * 0.96 * animeProfile;
        }
        else if (bladeStyle == 3)
        {
            float plushProfile = (0.84 + 0.24 * sin(saturate(t) * 3.14159265)) * sqrt(saturate(1.0 - t * t * 0.90)) * step(t, 0.995);
            bladeWidth = width * 1.00 * plushProfile;
        }
        else if (bladeStyle == 4)
        {
            float shearedProfile = lerp(1.0, 0.86, saturate(t)) * step(t, 0.995);
            bladeWidth = width * 1.02 * shearedProfile;
        }
        else if (bladeStyle == 5)
        {
            float mossProfile = (0.78 + 0.36 * sin(pow(saturate(t), 0.78) * 3.14159265)) * sqrt(saturate(1.0 - t * t * 0.92)) * step(t, 0.995);
            bladeWidth = width * 1.04 * mossProfile;
        }
        else if (_CanopyVariation > 0.001)
        {
            float lanceWidth = width * (0.84 + 0.20 * sin(saturate(t * 1.32) * 3.14159265))
                * pow(saturate(1 - t * t), max(0.38, _BladeTaper * 0.75));
            bladeWidth = lerp(bladeWidth, lanceWidth, saturate(_CanopyVariation));
        }
        #if !defined(MEADOW_SHADOW_PASS)
        if (_SpecularAntialiasing > 0.001)
        {
            // Screen-space minimum blade width (~1.25 px floor from 5.5m+): stops sub-pixel triangle dropout & mid-distance shimmering.
            float projScale = max(0.5, abs(UNITY_MATRIX_P[1][1]));
            float pixelWS = cameraDistance / max(1.0, _ScreenParams.y * 0.5 * projScale);
            float distRamp = smoothstep(5.5, 14.0, cameraDistance) * saturate(_SpecularAntialiasing * 1.35);
            float minWidth = min(pixelWS * 1.25, width * 3.6) * smoothstep(1.0, 0.84, t);
            bladeWidth = max(bladeWidth, minWidth * distRamp);
        }
        #endif
    }
    float3 normal = up;
    if (isPlume && plumeStyle == 1)
    {
        // Style 1: Botanical Atlas Silky Weeping Susuki / Reed Bouquet (Quadrant 0).
        // 5 soft feathery panicle fronds arch out of the reed apex and cascade gracefully downwind.
        float vFrond = saturate(v.uv.y);
        float frondHash = frac(normalSeed.w * 23.17 + ribbon * 0.618033989);
        float isCenterSpire = ribbon < 0.5 ? 1.0 : 0.0;
        float spreadRing = ribbon < 0.5 ? 0.0 : ((ribbon - 1.0) / max(1.0, ribbonCount - 1.0));
        float frondAngle = spreadRing * 6.2831853 + normalSeed.z + (frondHash - 0.5) * 0.42;
        // Reed/pampas culms stay gracefully upright with gentle wind arch instead of collapsing horizontally along drooping leaf curves.
        float3 crownUp = MeadowSafeNormalize(lerp(up, derivative, 0.32), up);
        float3 crownRight = side;
        float3 crownFwd = MeadowSafeNormalize(cross(crownUp, crownRight), forward);
        float3 radialDir = MeadowSafeNormalize(crownRight * cos(frondAngle) + crownFwd * sin(frondAngle), crownRight);

        float3 windHoriz = float3(windDirection.x, 0, windDirection.z);
        float windMag = length(windHoriz);
        float3 mainSweep = windMag > 0.05 ? MeadowSafeNormalize(windHoriz + forward * 0.55, forward) : forward;
        // Cohesive graceful upright-arching pampas/reed panicle (matches real Austroderia/Miscanthus silhouette: proud tall arch, gentle wind-swept tip).
        float3 splayDir = MeadowSafeNormalize(lerp(radialDir, mainSweep, 0.88 + 0.08 * saturate(windMag)) * (1.0 - isCenterSpire * 0.82) + mainSweep * isCenterSpire * 0.82, mainSweep);

        float frondLen = h * plumeLength * lerp(0.84, 1.08, isCenterSpire) * lerp(0.88, 1.12, frondHash);
        float droopWeight = (0.30 + 0.34 * saturate(_PlumeArch)) * lerp(1.0, 0.72, isCenterSpire);
        float outReach = frondLen * (0.04 * smoothstep(0.0, 0.20, vFrond) + 0.42 * pow(vFrond, 1.35)) * lerp(1.0, 0.76, isCenterSpire);
        float upLift = frondLen * (lerp(0.84, 0.98, isCenterSpire) * vFrond - 0.34 * vFrond * vFrond * droopWeight);
        float3 frondOffset = splayDir * outReach + crownUp * upLift;

        float dOut = frondLen * (0.42 * 1.35 * pow(max(0.04, vFrond), 0.35)) * lerp(1.0, 0.76, isCenterSpire);
        float dUp = frondLen * (lerp(0.84, 0.98, isCenterSpire) - 0.68 * vFrond * droopWeight);
        float3 frondTan = MeadowSafeNormalize(splayDir * dOut + crownUp * dUp, crownUp);
        // Axial camera alignment prevents thin card edges while preserving true 3D weeping parallax.
        float3 viewOrtho = MeadowSafeNormalize(cross(frondTan, view), crownRight);
        float3 naturalSide = MeadowSafeNormalize(cross(frondTan, crownUp), crownRight);
        if (dot(naturalSide, viewOrtho) < 0) naturalSide = -naturalSide;
        float3 frondSide = MeadowSafeNormalize(lerp(naturalSide, viewOrtho, 0.76), viewOrtho);

        // Q0 real photographic plume occupies ~36% of quadrant width -> scale quad ~2.1x so plume reads lush & feathery, never skinny!
        float lodWidthBoost = lerp(1.0, 1.28, saturate((5.0 - ribbonCount) / 3.0));
        float frondWidth = _PlumeWidth * 2.15 * lodWidthBoost * _WidthScale * rootScale.w * plumeWidthScale * lerp(0.82, 1.15, isCenterSpire);
        o.positionWS = root + (curve + frondOffset + frondSide * (v.uv.x - 0.5) * frondWidth) * visibility;
        normal = MeadowSafeNormalize(up * lerp(0.88, 0.58, vFrond) + splayDir * 0.36 + frondSide * (v.uv.x * 2 - 1) * 0.16, up);
    }
    else if (isPlume && plumeStyle == 2)
    {
        // Style 2: 3D Recurved Red Spider Lily Umbel (Quadrant 1).
        // 4 ruffled florets with sweeping stamens radiate in a 360-deg spherical umbel.
        float vPetal = saturate(v.uv.y);
        float petalHash = frac(normalSeed.w * 31.41 + ribbon * 0.618033989);
        float petalAngle = (ribbon / max(1, ribbonCount)) * 6.2831853 + normalSeed.z + (petalHash - 0.5) * 0.26;
        float3 crownUp = derivative;
        float3 crownRight = side;
        float3 crownFwd = MeadowSafeNormalize(cross(crownUp, crownRight), forward);
        float3 petalDir = MeadowSafeNormalize(crownRight * cos(petalAngle) + crownFwd * sin(petalAngle), crownRight);

        float floretScale = h * plumeLength * 0.72 * lerp(0.90, 1.14, petalHash);
        float outReach = floretScale * (0.06 + 0.74 * pow(vPetal, 0.86));
        float upLift = floretScale * (0.78 * sin(vPetal * 1.72) - 0.16 * vPetal * vPetal * saturate(_PlumeArch));
        float3 petalOffset = petalDir * outReach + crownUp * upLift;

        float3 floretTan = MeadowSafeNormalize(petalDir * 0.64 + crownUp * (1.34 * cos(vPetal * 1.72) - 0.32 * vPetal), crownUp);
        float3 naturalSide = MeadowSafeNormalize(cross(crownUp, petalDir), crownRight);
        float3 viewOrtho = MeadowSafeNormalize(cross(floretTan, view), naturalSide);
        if (dot(naturalSide, viewOrtho) < 0) viewOrtho = -viewOrtho;
        float3 petalSide = MeadowSafeNormalize(lerp(naturalSide, viewOrtho, 0.46), naturalSide);

        float lodWidthBoost = lerp(1.0, 1.32, saturate((4.0 - ribbonCount) / 2.0));
        float floretWidth = _PlumeWidth * 1.65 * lodWidthBoost * _WidthScale * rootScale.w * plumeWidthScale;
        o.positionWS = root + (curve + petalOffset + petalSide * (v.uv.x - 0.5) * floretWidth) * visibility;
        normal = MeadowSafeNormalize(up * 0.76 + petalDir * 0.48 + petalSide * (v.uv.x * 2 - 1) * 0.18, up);
    }
    else if (isPlume && plumeStyle == 3)
    {
        // Style 3: Painterly Multi-Blossom Wildflower Bouquet (Quadrant 2).
        // Each ribbon is a separate round cupped blossom offset into a natural 3-flower mini-bouquet (zero X-plane intersection).
        float bHash = frac(normalSeed.w * 29.71 + ribbon * 0.618033989);
        float isHero = ribbon < 0.5 ? 1.0 : 0.0;
        float ringAng = normalSeed.z + ribbon * 2.18 + (bHash - 0.5) * 0.35;
        float3 radialOut = MeadowSafeNormalize(tangentX * cos(ringAng) + tangentZ * sin(ringAng), tangentX);
        float spreadDist = isHero > 0.5 ? 0.0 : _PlumeWidth * lerp(0.88, 1.35, bHash) * rootScale.w;
        float dropDown = isHero > 0.5 ? 0.0 : h * lerp(0.08, 0.18, bHash);
        float3 blossomCenter = curve + radialOut * spreadDist - up * dropDown;

        // Soft sky-and-camera cupped orientation: reads plump from both horizon and top-down without billboard spin.
        float3 faceN = MeadowSafeNormalize(lerp(up, view, 0.44) + radialOut * (isHero > 0.5 ? 0.08 : 0.22), up);
        float3 qRight = MeadowSafeNormalize(cross(up, view), tangentX);
        float spin = (bHash - 0.5) * 3.14159265 + ribbon * 1.05;
        float3 qUpBase = MeadowSafeNormalize(cross(faceN, qRight), tangentZ);
        float3 rotR = qRight * cos(spin) + qUpBase * sin(spin);
        float3 rotU = -qRight * sin(spin) + qUpBase * cos(spin);

        float blossomRadius = _PlumeWidth * lerp(0.74, 1.02, isHero) * lerp(0.88, 1.14, bHash) * _WidthScale * rootScale.w * plumeWidthScale;
        float2 localP = float2(v.uv.x - 0.5, v.uv.y - 0.5) * 2.0;
        float cupLift = (localP.x * localP.x + localP.y * localP.y) * blossomRadius * 0.16;
        o.positionWS = root + (blossomCenter + rotR * (localP.x * blossomRadius) + rotU * (localP.y * blossomRadius) + faceN * cupLift) * visibility;
        normal = MeadowSafeNormalize(up * 0.82 + faceN * 0.38 + (rotR * localP.x + rotU * localP.y) * 0.22, up);
    }
    else if (isPlume && plumeStyle == 4)
    {
        // Style 4: Gossamer Cotton-Grass / Seed Puffball (Quadrant 3).
        // Separate twin view-aligned gossamer spheres with 3D sphere normals (zero intersecting X-discs).
        float pHash = frac(normalSeed.w * 41.13 + ribbon * 0.618033989);
        float isPrimary = ribbon < 0.5 ? 1.0 : 0.0;
        float twinAng = normalSeed.z + 1.75 + (pHash - 0.5) * 0.5;
        float3 twinDir = MeadowSafeNormalize(tangentX * cos(twinAng) + tangentZ * sin(twinAng), tangentX);
        float3 puffCenter = curve + (1.0 - isPrimary) * (twinDir * (_PlumeWidth * 0.72 * rootScale.w) - up * (h * 0.10));

        float3 faceN = MeadowSafeNormalize(lerp(up, view, 0.76), up);
        float3 qRight = MeadowSafeNormalize(cross(up, view), tangentX);
        float3 qUp = MeadowSafeNormalize(cross(faceN, qRight), tangentZ);
        float puffRadius = _PlumeWidth * lerp(0.68, 0.96, isPrimary) * _WidthScale * rootScale.w * plumeWidthScale;
        float2 localP = float2(v.uv.x - 0.5, v.uv.y - 0.5) * 2.0;
        o.positionWS = root + (puffCenter + qRight * (localP.x * puffRadius) + qUp * (localP.y * puffRadius)) * visibility;
        normal = MeadowSafeNormalize(up * 0.48 + faceN * 0.52 + qRight * (localP.x * 0.62) + qUp * (localP.y * 0.62), up);
    }
    else if (isPlume && plumeStyle == 5)
    {
        float earAngle = (ribbon / max(1, ribbonCount)) * 3.14159265 + normalSeed.z;
        float3 crownUp = derivative;
        float3 crownRight = side;
        float3 crownFwd = normalize(cross(crownUp, crownRight));
        float3 planeSide = normalize(crownRight * cos(earAngle) + crownFwd * sin(earAngle));
        float isWheat = smoothstep(0.35, 0.65, saturate(_PlumeArch));
        float extraDroop = isWheat * (v.uv.y * v.uv.y) * h * plumeLength * 0.28;
        float3 droopShift = (forward * 0.65 - up * 0.75) * extraDroop;
        float earWidth = _PlumeWidth * lerp(0.82, 1.05, isWheat) * _WidthScale * rootScale.w * plumeWidthScale;
        o.positionWS = root + (curve + droopShift + planeSide * (v.uv.x - 0.5) * earWidth) * visibility;
        float across = v.uv.x * 2 - 1;
        normal = normalize(cross(crownUp, planeSide) * sqrt(max(0.05, 1.0 - across * across)) + planeSide * across + crownUp * 0.25);
    }
    else
    {
        if (isPlume)
        {
            float envelope = pow(max(0, sin(v.uv.y * 3.14159265)), 0.65);
            float featherShape = pow(max(0, sin(pow(max(0, v.uv.y), 1.35) * 3.14159265)), 0.5);
            if (_CanopyVariation > 0.001)
            {
                float wispyShape = pow(max(0, sin(pow(saturate(v.uv.y), 0.78) * 3.14159265)), 0.72);
                featherShape = lerp(featherShape, wispyShape, saturate(_CanopyVariation));
            }
            envelope = lerp(envelope, featherShape, saturate(_PlumeArch));
            float ribRipple = lerp(0.85 + 0.15 * sin(v.uv.y * 37 + seed * 6.28),
                0.94 + 0.06 * sin(v.uv.y * 19 + seed * 6.28), saturate(_CanopyVariation));
            bladeWidth = _PlumeWidth * _WidthScale * rootScale.w * plumeWidthScale * envelope * ribRipple;
            bladeWidth *= lerp(1, ribbon < 0.5 ? 1 : 0.82, saturate(_PlumeArch));
        }
        if (isStalk) bladeWidth = lerp(0.006, lerp(0.0085, 0.0045, saturate(v.uv.y)), saturate(_CanopyVariation)) * _WidthScale * rootScale.w;
        o.positionWS = root + (curve + side * (v.uv.x - 0.5) * bladeWidth) * visibility;
        float acrossBlade = v.uv.x * 2 - 1;
        float midribFold = lerp(acrossBlade, sign(acrossBlade) * pow(abs(acrossBlade), 0.72), saturate(_CanopyVariation) * 0.45);
        normal = normalize(cross(derivative, side) + side * midribFold * _BladeRoundness);
        if (isPlume)
        {
            float across = v.uv.x * 2 - 1;
            float3 cylindricalNormal = normalize(cross(derivative, side) * sqrt(max(0.01, 1 - across * across)) + side * across);
            normal = normalize(lerp(normal, cylindricalNormal, saturate(_PlumeArch)));
        }
    }
    if (!isFlower && (bladeStyle == 1 || bladeStyle == 2 || bladeStyle == 3 || bladeStyle == 5))
    {
        // Smooth painterly/velvet dome normal: unifies neighboring blades into soft brushstrokes.
        float3 clumpDomeNormal = MeadowSafeNormalize(up * lerp(0.96, 0.62, bladeFrac) + radialDirWS * (0.28 * bladeFrac + 0.06), up);
        float domeWeight = bladeStyle == 1 ? 0.82 : (bladeStyle == 2 ? 0.76 : (bladeStyle == 3 ? 0.90 : 0.92));
        normal = MeadowSafeNormalize(lerp(normal, clumpDomeNormal, domeWeight), clumpDomeNormal);
    }
    if (!isFlower && _NormalWaveStrength > 0.001)
    {
        // Tip-only scrolling normal tilt (leaves roots undisturbed) to paint soft rolling wheat-waves via lighting angle.
        float3 waveTilt = float3(wind.x, 0, wind.y) * (saturate(t) * saturate(t) * _NormalWaveStrength * 0.95);
        normal = MeadowSafeNormalize(normal + waveTilt, up);
    }
    float earlyNormalSmooth = smoothstep(8.0, 42.0, cameraDistance) * saturate(_SpecularAntialiasing) * 0.72;
    o.normalWS = MeadowSafeNormalize(lerp(normal, up, max(densityT * 0.7, earlyNormalSmooth)), up);
    float patch = MeadowNoise(root.xz / max(0.25, _PatchSize));
    if (_MacroColorMix > 0.001)
    {
        float broad = MeadowNoise(root.xz / max(1.0, _PatchSize * 2.6) + float2(11.3, 7.1));
        float fine = MeadowNoise(root.xz / max(0.25, _PatchSize * 0.55) + float2(29.7, 3.9));
        float organic = broad * 0.56 + patch * 0.28 + fine * 0.16;
        patch = lerp(patch, organic, saturate(_MacroColorMix));
    }
    float dry = smoothstep(1 - _DryAmount - 0.12, 1 - _DryAmount, patch) * step(0.001, _DryAmount);
    half3 tint = lerp(_RootColor.rgb, _TipColor.rgb, pow(saturate(t), _GradientPower));
    UNITY_BRANCH
    if (_StylizedColorMix > 0.001)
    {
        float warmPatch = smoothstep(0.32, 0.62, MeadowNoise(root.xz / max(1.0, _PatchSize * 0.65) + float2(5.7, 13.2)));
        float coolPatch = smoothstep(0.34, 0.64, MeadowNoise(root.xz / max(1.0, _PatchSize * 0.85) + float2(23.4, 4.1)));
        half ht = saturate(t * 0.85h + 0.15h);
        half3 warmTint = lerp(_RootColor.rgb * 0.48h + _StylizedWarmColor.rgb * 0.52h, _StylizedWarmColor.rgb, ht);
        half3 coolTint = lerp(_RootColor.rgb * 0.48h + _StylizedCoolColor.rgb * 0.52h, _StylizedCoolColor.rgb, ht);
        half mixW = saturate(_StylizedColorMix);
        tint = lerp(tint, warmTint, warmPatch * mixW * 0.82h);
        tint = lerp(tint, coolTint, coolPatch * (1.0h - warmPatch * 0.55h) * mixW * 0.78h);
    }
    if (!isFlower && _CanopyVariation > 0.001)
    {
        float canopyShade = lerp(0.82, 1.18, canopyTier);
        tint *= lerp(1.0, canopyShade, saturate(_CanopyVariation) * lerp(0.7, 1.0, saturate(t)));
    }
    tint = lerp(tint, _DryColor.rgb, dry);
    half3 map = tex2Dlod(_ColorMap, float4(root.xz / max(_ColorMapSize, 0.01), 0, 0)).rgb;
    o.tint = tint * map * (1 + (patch * 2 - 1) * _ColorVariation);
    if (!isFlower)
    {
        // Subtle per-tuft & per-blade chlorophyll hue variation (warm young shoots vs cool mature blades; zero brightness drift).
        half tuftHue = frac(normalSeed.w * 41.73h) * 2.0h - 1.0h;
        half bladeHue = frac(seed * 19.37h + normalSeed.w * 7.13h) * 2.0h - 1.0h;
        half hueDelta = (tuftHue * 0.56h + bladeHue * 0.44h) * saturate(_ColorVariation * 1.45h + 0.08h);
        o.tint *= half3(1.0h + hueDelta * 0.11h, 1.0h + hueDelta * 0.03h, 1.0h - hueDelta * 0.12h);
    }
    if (!isFlower && _LawnStripeStrength > 0.001)
    {
        o.tint *= 1.0h + stripeDir * saturate(_LawnStripeStrength) * 0.14h;
    }
    UNITY_BRANCH
    if (!isFlower && _GroundColorBlend > 0.001)
    {
        float2 gUV = saturate((root.xz - _GroundColorBounds.xy) / max(float2(0.01, 0.01), _GroundColorBounds.zw));
        half3 groundCol = tex2Dlod(_GroundColorMap, float4(gUV, 0, 0)).rgb;
        half rootMask = (1.0h - pow(saturate(t), max(0.15h, _GroundColorHeight))) * saturate(_GroundColorBlend);
        o.tint = lerp(o.tint, groundCol * lerp(0.88h, 1.05h, saturate(t)), rootMask);
    }
    if (isStalk && plumeStyle == 1)
    {
        half3 stalkTone = lerp(_RootColor.rgb * 0.85h + half3(0.08h, 0.07h, 0.02h), half3(0.54h, 0.46h, 0.24h), smoothstep(0.15h, 0.92h, saturate(t)));
        o.tint = stalkTone * map * (0.92 + random * 0.16);
    }
    if (isPlume)
    {
        if (plumeStyle == 1)
        {
            // Silky Susuki / Reed Plume tint: cool soft underside -> luminous warm ivory-white crown shoulder!
            float crownShade = lerp(0.84, 1.05, sin(saturate(v.uv.y) * 2.55)) * lerp(0.92, 1.03, ribbon < 0.5 ? 1.0 : 0.45);
            half3 underside = _PlumeColor.rgb * half3(0.84h, 0.87h, 0.92h);
            half3 bouquet = lerp(underside, _PlumeColor.rgb, smoothstep(0.0, 0.24, v.uv.y));
            o.tint = bouquet * map * crownShade * (0.94 + random * 0.12);
        }
        else if (plumeStyle == 2)
        {
            // Recurved Spider Lily umbel tint: deep velvety crimson throat -> glowing scarlet petals & stamens!
            half3 floret = lerp(_PlumeColor.rgb * 0.72h, _PlumeColor.rgb * 1.08h, smoothstep(0.04, 0.48, v.uv.y));
            o.tint = floret * map * (0.92 + random * 0.16);
        }
        else if (plumeStyle == 3)
        {
            // Patch-coherent wildflower colonies (pink cosmos / white daisies / sky forget-me-nots / sunny buttercups).
            half3 flowerCol = _PlumeColor.rgb;
            if (_CrownColorVariation > 0.001)
            {
                float speciesNoise = MeadowNoise(root.xz / 4.2 + float2(17.3, 8.9)) + (frac(normalSeed.w * 11.3) - 0.5) * 0.15;
                half3 paletteCol = speciesNoise < 0.36 ? _PlumeColor.rgb
                    : (speciesNoise < 0.64 ? half3(0.98h, 0.97h, 0.93h)
                    : (speciesNoise < 0.84 ? half3(0.54h, 0.74h, 0.98h)
                    : half3(0.98h, 0.84h, 0.24h)));
                flowerCol = lerp(flowerCol, paletteCol, saturate(_CrownColorVariation));
            }
            o.tint = flowerCol * map * (0.94 + random * 0.12);
        }
        else if (plumeStyle == 4)
        {
            // Gossamer Cotton-Grass / Puffball tint: cozy warm cream core -> luminous snowy silk tips.
            o.tint = _PlumeColor.rgb * map * (0.94 + random * 0.12);
        }
        else if (plumeStyle == 5)
        {
            half3 ear = lerp(_PlumeColor.rgb * 0.74h, _PlumeColor.rgb * 1.12h, smoothstep(0.08, 0.82, v.uv.y));
            o.tint = ear * map * (0.90 + random * 0.20);
        }
        else
        {
            o.tint = lerp(tint, _PlumeColor.rgb, smoothstep(0, 0.22, v.uv.y)) * map * (0.9 + random * 0.2);
        }
    }
    }
    }
    }
    return o;
}

#define MeadowDeform MeadowProceduralDeform
#endif
