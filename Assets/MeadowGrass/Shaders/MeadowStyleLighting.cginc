#ifndef MEADOW_STYLE_LIGHTING_INCLUDED
#define MEADOW_STYLE_LIGHTING_INCLUDED
#include "UnityPBSLighting.cginc"

half _Roughness, _ReflectionStrength, _NPRBands, _NPRSoftness, _NPRThreshold;
half4 _NPRShadowColor;
half _DistanceRoughness, _DistanceSpecularFade;
#ifndef MEADOW_SPEC_AA_DECLARED
#define MEADOW_SPEC_AA_DECLARED
half _SpecularAntialiasing;
#endif
float _LightingDistanceStart, _LightingDistanceEnd;
half _ThinLeafTransmission, _LeafThickness, _TransmissionDistortion, _TransmissionShadow;
half4 _TransmissionTint;
half _StylizedRimStrength, _StylizedRimPower, _StylizedWindHighlight;
half4 _StylizedRimColor, _StylizedWindHighlightColor;
half _RoughnessGradient, _WindSheen, _WindSparkle;
half4 _WindSheenColor;
half _BladeSilkSheen, _ShadowTintStrength;
half4 _BladeSilkColor, _ShadowTintColor;
half _CloudShadowStrength;
float _CloudShadowScale, _CloudShadowSpeed;

// Jimenez SIGGRAPH 2016 colored multi-bounce ambient occlusion (0 textures, 4 ALU):
// simulates chlorophyll/pigment light bounce inside dense grass canopies so roots stay lush emerald/amber instead of muddy grey.
half3 MeadowMultiBounceAO(half ao, half3 albedo)
{
    half3 a =  2.0404h * albedo - 0.3324h;
    half3 b = -4.7951h * albedo + 0.6417h;
    half3 c =  2.7552h * albedo + 0.6903h;
    return saturate(max(ao, ((ao * a + b) * ao + c) * ao));
}

// World-space drifting soft cloud shadow modulation (0 textures, early-out when 0, deterministic under _MeadowTimeOverride).
half MeadowCloudShadow(float3 worldPos)
{
    half atten = 1.0h;
    #if defined(MEADOW_GRASS_COMMON_INCLUDED) && defined(MEADOW_ENVIRONMENT_INCLUDED)
        UNITY_BRANCH
        if (_CloudShadowStrength > 0.001h)
        {
            float angle = radians(_WindDirection);
            float time = lerp(_Time.y, _MeadowTimeOverride, saturate(_MeadowUseTimeOverride)) * _WindSpeed;
            float2 drift = float2(sin(angle), cos(angle)) * (time * _CloudShadowSpeed);
            float2 p = (worldPos.xz - drift) / max(6.0, _CloudShadowScale);
            float n1 = MeadowNoise(p);
            float n2 = MeadowNoise(p * 2.13 + float2(7.4, 13.9));
            float cloud = smoothstep(0.32, 0.74, n1 * 0.68 + n2 * 0.32);
            atten = lerp(1.0h, 1.0h - saturate(_CloudShadowStrength) * 0.62h, cloud);
        }
    #endif
    return atten;
}

// crownKind: 0 = grass blade, 1 = airy silk plume / cotton puff, 2 = velvety flower petal.
half3 MeadowStyleLight(half3 albedo, half3 n, half3 up, float3 worldPos,
    half3 view, half3 lightDir, half attenuation, half height, half3 vertexLight, half crownKind = 0)
{
    half ao = lerp(_RootOcclusion, 1, height);
    half3 aoColor = MeadowMultiBounceAO(ao, albedo);
    half transmission = pow(saturate(dot(view, -lightDir)), max(0.01h, _TranslucencyPower))
        * _Translucency * lerp(0.15h, 1.0h, height);
    half lightingDistance = 0;
    UNITY_BRANCH
    if (_DistanceRoughness > _Roughness || _DistanceSpecularFade > 0)
        lightingDistance = smoothstep(_LightingDistanceStart,
            max(_LightingDistanceStart + 0.1, _LightingDistanceEnd),
            distance(worldPos, MeadowCameraPosition()));
    half specularWeight = 1 - lightingDistance * saturate(_DistanceSpecularFade);
    half normalVariance = 0;
    UNITY_BRANCH
    if (_SpecularAntialiasing > 0)
    {
        half3 normalDx = ddx(n);
        half3 normalDy = ddy(n);
        normalVariance = min(0.48h, (dot(normalDx, normalDx) + dot(normalDy, normalDy)) * 2.0h)
            * saturate(_SpecularAntialiasing);
    }
    half aaDamp = rcp(1.0h + normalVariance * 5.5h);
    specularWeight *= aaDamp;
    half transAA = lerp(1.0h, 0.56h, lightingDistance * saturate(_SpecularAntialiasing)) * lerp(0.74h, 1.0h, aaDamp);
    transmission *= transAA;
    half3 transmissionCorrection = 0;
    UNITY_BRANCH
    if (_ThinLeafTransmission > 0)
    {
        half incidence = saturate(abs(dot(n, lightDir)));
        half3 scatterDirection = normalize(-lightDir + n * min(0.95h, saturate(_TransmissionDistortion)));
        half phase = pow(saturate(dot(view, scatterDirection)), max(0.01h, _TranslucencyPower));
        half thickness = exp2(-max(0, _LeafThickness) / max(0.15h, incidence));
        half leafTransmission = phase * incidence * thickness * _Translucency
            * lerp(0.15h, 1.0h, height) * transAA;
        half transmissionAttenuation = attenuation;
        // Punctual falloff and cookies must never be mistaken for a leaf shadow.
        #if !defined(POINT) && !defined(SPOT) && !defined(POINT_COOKIE) && !defined(DIRECTIONAL_COOKIE)
            transmissionAttenuation = lerp(1, attenuation, saturate(_TransmissionShadow));
        #endif
        // Flower petals transmit their own petal pigment instead of borrowing green leaf _TransmissionTint.
        half3 effectiveTransTint = lerp(saturate(_TransmissionTint.rgb), half3(1, 1, 1), step(1.5h, crownKind));
        transmissionCorrection = (effectiveTransTint * leafTransmission
            * transmissionAttenuation - transmission * attenuation) * saturate(_ThinLeafTransmission);
    }
    half3 ambient = 0;
    #if !defined(MEADOW_FORWARD_ADD)
        #if defined(_MEADOW_NPR)
            // Lower 25% of stylized blades blend seamlessly into terrain-up ambient; upper tips pick up sky curvature.
            half shBlend = 0.22h * smoothstep(0.15h, 0.78h, height);
        #else
            // PBR blades sample sky-vs-ground bounce along their actual curved normal.
            half shBlend = 0.42h;
        #endif
        half3 shDir = (half3)Unity_SafeNormalize(lerp((float3)up, (float3)n, (float)shBlend));
        ambient = (max(0, ShadeSH9(half4(shDir, 1))) * _AmbientStrength + vertexLight) * aoColor;
    #endif
    #if defined(_MEADOW_NPR)
        half levels = max(1, _NPRBands - 1);
        half value = saturate((dot(n, lightDir) + _LightWrap) / (1 + _LightWrap)
            + 0.5h - _NPRThreshold) * levels;
        half softness = max(0.001h, _NPRSoftness);
        half band = (floor(value) + smoothstep(0.5h - softness * 0.5h,
            0.5h + softness * 0.5h, frac(value))) / levels;
        half bandSat = saturate(band);
        // 3-stop painterly hue-shifted lighting:
        // cool translucent shadow -> rich saturated terminator midband -> warm sunlit blade tips.
        half midBell = 4.0h * bandSat * (1.0h - bandSat);
        half3 warmLit = lerp(half3(1.0h, 1.0h, 1.0h), half3(1.10h, 1.04h, 0.84h), smoothstep(0.22h, 0.92h, height));
        half3 shade = lerp(_NPRShadowColor.rgb, warmLit, bandSat);
        shade += saturate(albedo * 1.15h + 0.05h) * (midBell * 0.14h);
        half filteredPower = _SpecularPower / (1 + max(0, _SpecularPower) * normalVariance);
        half spec = pow(saturate(dot(n, Unity_SafeNormalize(float3(lightDir) + float3(view)))), max(0.01h, filteredPower));
        spec = smoothstep(0.45h, 0.45h + max(0.01h, _NPRSoftness), spec) * _Specular * height;
        spec *= specularWeight / (1 + max(0, _SpecularPower) * normalVariance);
        half3 rim = 0;
        UNITY_BRANCH
        if (_StylizedRimStrength > 0)
        {
            half ndotv = saturate(abs(dot(n, view)));
            half fresnel = pow(1.0h - ndotv, max(0.1h, _StylizedRimPower));
            half rimEdge = smoothstep(0.35h, 0.35h + max(0.02h, _NPRSoftness * 0.6h), fresnel);
            half sunAlign = saturate(dot(n, lightDir) * 0.5h + 0.5h);
            rim = _StylizedRimColor.rgb * (rimEdge * _StylizedRimStrength * 0.44h * lerp(0.12h, 1.0h, height * height) * sunAlign * specularWeight);
        }
        // Chromatic sunlit translucency keeps backlit stylized blades luminous & vivid rather than flat lime.
        half3 nprBackTint = albedo * lerp(half3(1, 1, 1), saturate(albedo * 1.24h + 0.08h), 0.42h);
        half3 directNPR = (albedo * shade + nprBackTint * (transmission * 0.52h) + spec + rim * (albedo * 0.42h + 0.58h)) * _LightColor0.rgb * attenuation;
        half3 nprAmbientTint = lerp(_NPRShadowColor.rgb, half3(1, 1, 1), lerp(0.64h, 0.50h, smoothstep(0.0h, 0.32h, height)));
        half3 nprOut = directNPR
            + albedo * ambient * nprAmbientTint
            + nprBackTint * (transmissionCorrection * 0.52h) * _LightColor0.rgb;
        // Soft painterly highlight shoulder prevents yellow-white blowout under bright directional suns.
        #if !defined(MEADOW_FORWARD_ADD)
            half peak = max(nprOut.r, max(nprOut.g, nprOut.b));
            if (peak > 0.84h)
            {
                half excess = peak - 0.84h;
                nprOut *= (0.84h + excess / (1.0h + excess * 1.65h)) / peak;
            }
        #endif
        return nprOut;
    #else
        half baseRoughness = _Roughness;
        UNITY_BRANCH
        if (_RoughnessGradient > 0 && crownKind < 0.5h)
        {
            // Matte damp roots transitioning into silky sunlit blade tips (never applied to velvety petals/plumes).
            half rootMatte = min(0.96h, baseRoughness + 0.28h);
            half tipSilky = max(0.24h, baseRoughness - 0.22h);
            baseRoughness = lerp(baseRoughness, lerp(rootMatte, tipSilky, height * height), saturate(_RoughnessGradient));
        }
        // Velvety petals (0.88) and downy silk plumes (0.78) are matte organic surfaces, never glossy plastic.
        if (crownKind > 1.5h) baseRoughness = max(baseRoughness, 0.88h);
        else if (crownKind > 0.5h) baseRoughness = max(baseRoughness, 0.78h);
        half roughness = lerp(baseRoughness, max(baseRoughness, saturate(_DistanceRoughness)), lightingDistance);
        UNITY_BRANCH
        if (_SpecularAntialiasing > 0)
            roughness = sqrt(sqrt(saturate(roughness * roughness * roughness * roughness + normalVariance)));
        half smoothness = 1 - roughness;
        // Micro-cavity grazing specular attenuation for matte porous foliage (moss, lawn, velvety petals):
        // eliminates white dielectric mirror wash on backlit slopes while keeping silky glossy sedge blades intact.
        half porousDamp = lerp(1.0h, 0.26h, smoothstep(0.56h, 0.88h, roughness));
        if (crownKind > 1.5h) porousDamp *= 0.18h;
        else if (crownKind > 0.5h) porousDamp *= 0.30h;
        specularWeight *= porousDamp;
        half3 specColor = unity_ColorSpaceDielectricSpec.rgb * lerp(0.55h, 1.0h, porousDamp);
        UnityLight light;
        light.dir = lightDir;
        light.color = _LightColor0.rgb * attenuation;
        light.ndotl = saturate(dot(n, lightDir));
        UnityIndirect indirect;
        indirect.diffuse = ambient;
        indirect.specular = 0;
        #if !defined(MEADOW_FORWARD_ADD)
            UnityGIInput gi = (UnityGIInput)0;
            gi.worldPos = worldPos;
            gi.probeHDR[0] = unity_SpecCube0_HDR;
            gi.probeHDR[1] = unity_SpecCube1_HDR;
            #if defined(UNITY_SPECCUBE_BLENDING) || defined(UNITY_SPECCUBE_BOX_PROJECTION)
                gi.boxMin[0] = unity_SpecCube0_BoxMin;
                gi.boxMin[1] = unity_SpecCube1_BoxMin;
            #endif
            #if defined(UNITY_SPECCUBE_BOX_PROJECTION)
                gi.boxMax[0] = unity_SpecCube0_BoxMax;
                gi.boxMax[1] = unity_SpecCube1_BoxMax;
                gi.probePosition[0] = unity_SpecCube0_ProbePosition;
                gi.probePosition[1] = unity_SpecCube1_ProbePosition;
            #endif
            Unity_GlossyEnvironmentData gloss = UnityGlossyEnvironmentSetup(smoothness, view, n, specColor);
            // Deeper specular occlusion at roots/short turf & matte petals prevents flat sky-white plastic glare.
            half specAO = ao * lerp(0.22h, 1.0h, height * height) * porousDamp;
            indirect.specular = UnityGI_IndirectSpecular(gi, specAO, gloss) * _ReflectionStrength;
        #endif
        half3 diffColor = albedo * unity_ColorSpaceDielectricSpec.a;
        half3 color;
        #if defined(UNITY_PBS_USE_BRDF1)
            UNITY_BRANCH
            if (specularWeight >= 1)
            {
                color = BRDF1_Unity_PBS(diffColor, specColor, unity_ColorSpaceDielectricSpec.a,
                    smoothness, n, view, light, indirect).rgb;
            }
            else
            {
                float perceptualRoughness = SmoothnessToPerceptualRoughness(smoothness);
                float3 halfDir = Unity_SafeNormalize(float3(light.dir) + float3(view));
                half nv = abs(dot(n, view));
                float nl = saturate(dot(n, light.dir));
                float nh = saturate(dot(n, halfDir));
                half lh = saturate(dot(light.dir, halfDir));
                half diffuseTerm = DisneyDiffuse(nv, nl, lh, perceptualRoughness) * nl;
                float brdfRoughness = PerceptualRoughnessToRoughness(perceptualRoughness);
                #if UNITY_BRDF_GGX
                    brdfRoughness = max(brdfRoughness, 0.002);
                    float V = SmithJointGGXVisibilityTerm(nl, nv, brdfRoughness);
                    float D = GGXTerm(nh, brdfRoughness);
                #else
                    half V = SmithBeckmannVisibilityTerm(nl, nv, brdfRoughness);
                    half D = NDFBlinnPhongNormalizedTerm(nh, PerceptualRoughnessToSpecPower(perceptualRoughness));
                #endif
                float specularTerm = V * D * UNITY_PI;
                #ifdef UNITY_COLORSPACE_GAMMA
                    specularTerm = sqrt(max(1e-4h, specularTerm));
                    half surfaceReduction = 1.0 - 0.28 * brdfRoughness * perceptualRoughness;
                #else
                    half surfaceReduction = 1.0 / (brdfRoughness * brdfRoughness + 1.0);
                #endif
                specularTerm = max(0, specularTerm * nl);
                #if defined(_SPECULARHIGHLIGHTS_OFF)
                    specularTerm = 0.0;
                #endif
                specularTerm *= any(specColor) ? 1.0 : 0.0;
                half grazingTerm = saturate(smoothness + (1 - unity_ColorSpaceDielectricSpec.a));
                // Fade the final mirror energy, including grazing Fresnel, in a single BRDF pass.
                color = diffColor * (indirect.diffuse + light.color * diffuseTerm)
                    + (specularTerm * light.color * FresnelTerm(specColor, lh)
                    + surfaceReduction * indirect.specular * FresnelLerp(specColor, grazingTerm, nv)) * specularWeight;
            }
        #else
            color = UNITY_BRDF_PBS(diffColor, specColor,
                unity_ColorSpaceDielectricSpec.a, smoothness, n, view, light, indirect).rgb;
            UNITY_BRANCH
            if (specularWeight < 1)
            {
                // Fade the final mirror energy, including grazing Fresnel, without dimming diffuse.
                indirect.specular = 0;
                half3 diffuse = UNITY_BRDF_PBS(diffColor, half3(0, 0, 0),
                    unity_ColorSpaceDielectricSpec.a, smoothness, n, view, light, indirect).rgb;
                color = lerp(diffuse, color, specularWeight);
            }
        #endif
        // Energy-conserving Beer-Lambert chromatic subsurface transmission:
        // pigment-filtered backlit scattering keeps crimson petals glowing ruby & leaves rich emerald without whitewashing front-lit surfaces.
        half3 pigmentAbsorb = albedo * lerp(half3(1, 1, 1), saturate(albedo * 1.18h + 0.04h), crownKind > 1.5h ? 0.92h : 0.72h);
        half frontGuard = lerp(1.0h, 0.48h, saturate(dot(n, lightDir)));
        half3 finalColor = color
            + pigmentAbsorb * (transmission * frontGuard) * light.color
            + pigmentAbsorb * (transmissionCorrection * frontGuard) * _LightColor0.rgb;
        UNITY_BRANCH
        if (_BladeSilkSheen > 0.001h)
        {
            // Curved-blade cuticle silk sheen + GGX forward-scattering ribbon aligned to arched blade tips.
            // Velvety petals (crownKind==2) take pure petal-colored subtle edge glow instead of cyan/white leaf silk!
            half nvSilk = saturate(dot(n, view));
            half nlSilk = dot(n, lightDir);
            half rimSilk = pow(1.0h - nvSilk, 2.6h) * smoothstep(0.24h, 0.94h, height);
            half backAlign = saturate(dot(view, -lightDir));
            half a2Silk = 0.14h;
            half dSilk = max(1e-4h, (a2Silk * backAlign - backAlign) * backAlign + 1.0h);
            half ggxForward = min(3.6h, a2Silk / (dSilk * dSilk)) * 0.16h;
            half topCatch = saturate(nlSilk * 0.55h + 0.45h);
            half archBias = lerp(0.68h, 1.0h, saturate(1.0h - abs(dot(n, up)) * 0.65h));
            half silkMask = rimSilk * (0.42h + ggxForward * 1.30h) * topCatch * archBias * lerp(0.18h, 1.0h, attenuation);
            silkMask *= aaDamp * lerp(1.0h, 0.18h, lightingDistance);
            half3 silkTint = crownKind > 1.5h ? (pigmentAbsorb * 0.22h) : (_BladeSilkColor.rgb * (albedo * 0.68h + 0.32h));
            finalColor += silkTint * (silkMask * _BladeSilkSheen * 0.46h) * _LightColor0.rgb;
        }
        UNITY_BRANCH
        if (_ShadowTintStrength > 0.001h)
        {
            // Atmospheric cool shadow & deep-crevice tint strictly in shadows/back-sides; airy white silk plumes stay luminous silver-cream.
            half rootCrevice = pow(saturate(1.0h - height), 2.0h);
            half backShade = 1.0h - saturate(dot(n, lightDir) * 0.65h + 0.35h);
            half shadeFactor = saturate((1.0h - attenuation) * 0.78h + backShade * 0.30h + rootCrevice * 0.44h);
            half tintWeight = saturate(_ShadowTintStrength) * (crownKind > 0.5h && crownKind < 1.5h ? 0.34h : 1.0h);
            half3 tinted = finalColor * lerp(half3(1, 1, 1), _ShadowTintColor.rgb * 1.95h, tintWeight * shadeFactor * 0.60h);
            finalColor = lerp(finalColor, tinted, tintWeight);
        }
        #if !defined(MEADOW_FORWARD_ADD)
            // Photographic hue-preserving highlight shoulder: prevents sunlit white pampas plumes & crimson lilies from clipping to flat white/pink.
            half pbrPeak = max(finalColor.r, max(finalColor.g, finalColor.b));
            if (pbrPeak > 0.78h)
            {
                half excess = pbrPeak - 0.78h;
                half compressed = 0.78h + (excess / (1.0h + excess * 3.4h)) * 0.96h;
                finalColor *= compressed / pbrPeak;
            }
        #endif
        return finalColor;
    #endif
}

half3 MeadowStylizedWindHighlight(half3 albedo, half windWave, half height, half attenuation, half3 lightColor, half seed = 0.5h, half sunCatch = 1.0h, half distanceFade = 0.0h)
{
    half3 result = 0;
    half rawSparkle = lerp(1.0h, 0.35h + 1.35h * smoothstep(0.22h, 0.86h, frac(seed * 13.37h)), saturate(_WindSparkle));
    // Smooth out per-tuft high-frequency sparkle at mid-to-far distance to prevent sparkling salt-and-pepper shimmer.
    half sparkle = lerp(rawSparkle, 1.0h, saturate(distanceFade * saturate(_SpecularAntialiasing)));
    half litGate = lerp(0.42h, 1.0h, saturate(sunCatch));
    UNITY_BRANCH
    if (_StylizedWindHighlight > 0)
    {
        half band = smoothstep(0.38h, 0.38h + max(0.08h, _NPRSoftness * 0.48h), saturate(windWave));
        half heightWeight = pow(saturate(height), 2.3h) * smoothstep(0.10h, 0.44h, height);
        result += _StylizedWindHighlightColor.rgb * (albedo * 0.66h + 0.24h)
            * (band * _StylizedWindHighlight * 0.44h * heightWeight * sparkle * litGate) * lightColor * lerp(0.24h, 1.0h, attenuation);
    }
    UNITY_BRANCH
    if (_WindSheen > 0)
    {
        // Soft sweeping realistic wind-wave crest sheen focused along arched grass tops.
        half crest = smoothstep(0.24h, 0.86h, saturate(windWave));
        half tipMask = pow(saturate(height), 2.4h) * smoothstep(0.14h, 0.48h, height);
        result += _WindSheenColor.rgb * (albedo * 0.68h + 0.16h)
            * (crest * _WindSheen * 0.38h * tipMask * sparkle * litGate) * lightColor * lerp(0.18h, 1.0h, attenuation);
    }
    return result;
}
#endif
