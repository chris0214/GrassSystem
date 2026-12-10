#ifndef MEADOW_ENVIRONMENT_INCLUDED
#define MEADOW_ENVIRONMENT_INCLUDED

float4 _LocalGustA, _LocalGustB, _LocalFlowA, _LocalFlowB;
float _LocalPulseSpeed, _LocalPulseAmount;
float _AutoGustEnabled, _AutoGustStrength, _AutoGustScale, _AutoGustSpeed;
float _AutoGustDensity, _AutoGustInterval, _AutoGustVariation, _AutoGustSeed;
float _MeadowUseTimeOverride, _MeadowTimeOverride;
float _InteractionStrength, _InteractionHeight;
// Globals deliberately have no Properties entries, so Udon can drive all meadow materials.
// 16 simultaneous actor + wake slots with 4-slot UNITY_BRANCH chunking (zero extra ALU when <= 4 actors).
float _UdonMeadowActorCount;
float4 _UdonMeadowActor0, _UdonMeadowActor1, _UdonMeadowActor2, _UdonMeadowActor3;
float4 _UdonMeadowActor4, _UdonMeadowActor5, _UdonMeadowActor6, _UdonMeadowActor7;
float4 _UdonMeadowActor8, _UdonMeadowActor9, _UdonMeadowActor10, _UdonMeadowActor11;
float4 _UdonMeadowActor12, _UdonMeadowActor13, _UdonMeadowActor14, _UdonMeadowActor15;
float4 _UdonMeadowWake0, _UdonMeadowWake1, _UdonMeadowWake2, _UdonMeadowWake3;
float4 _UdonMeadowWake4, _UdonMeadowWake5, _UdonMeadowWake6, _UdonMeadowWake7;
float4 _UdonMeadowWake8, _UdonMeadowWake9, _UdonMeadowWake10, _UdonMeadowWake11;
float4 _UdonMeadowWake12, _UdonMeadowWake13, _UdonMeadowWake14, _UdonMeadowWake15;

float _UdonMeadowGustCount;
float4 _UdonMeadowGustRegion0, _UdonMeadowGustRegion1, _UdonMeadowGustRegion2, _UdonMeadowGustRegion3;
float4 _UdonMeadowGustRegion4, _UdonMeadowGustRegion5, _UdonMeadowGustRegion6, _UdonMeadowGustRegion7;
float4 _UdonMeadowGustFlow0, _UdonMeadowGustFlow1, _UdonMeadowGustFlow2, _UdonMeadowGustFlow3;
float4 _UdonMeadowGustFlow4, _UdonMeadowGustFlow5, _UdonMeadowGustFlow6, _UdonMeadowGustFlow7;
float4 _UdonMeadowGustPulse0, _UdonMeadowGustPulse1, _UdonMeadowGustPulse2, _UdonMeadowGustPulse3;
float4 _UdonMeadowGustPulse4, _UdonMeadowGustPulse5, _UdonMeadowGustPulse6, _UdonMeadowGustPulse7;
float4 _UdonMeadowQuality;
float _UdonMeadowMirrorCull;
float _VRChatMirrorMode, _VRChatFaceMirrorMode;
float3 MeadowQuality() { return lerp(float3(1, 1, 1), clamp(_UdonMeadowQuality.xyz, 0.1, 1), step(0.5, _UdonMeadowQuality.w)); }

float MeadowWindHash(float2 p)
{
    p = frac(p * float2(0.1031, 0.11369));
    p += dot(p, p.yx + 19.19);
    return frac((p.x + p.y) * (p.x + 0.37));
}

float MeadowWindNoise(float2 p)
{
    float2 cell = floor(p), f = frac(p);
    float2 blend = f * f * f * (f * (f * 6 - 15) + 10);
    return lerp(lerp(MeadowWindHash(cell), MeadowWindHash(cell + float2(1, 0)), blend.x),
        lerp(MeadowWindHash(cell + float2(0, 1)), MeadowWindHash(cell + 1), blend.x), blend.y);
}

float2 MeadowAutomaticWind(float3 root, float time)
{
    if (_AutoGustEnabled < 0.5 || _AutoGustStrength <= 0) return 0;
    float angle = radians(_WindDirection);
    float2 direction = float2(sin(angle), cos(angle));
    float2 side = float2(direction.y, -direction.x);
    float2 seed = float2(_AutoGustSeed * 0.137, _AutoGustSeed * 0.269);
    // World-space packets travel with the main wind; cameras and chunk boundaries do not enter the field.
    float2 p = float2(dot(root.xz, direction) - time * _AutoGustSpeed, dot(root.xz, side))
        / max(2, _AutoGustScale) * float2(1.6, 0.65);
    float field = MeadowWindNoise(p + seed);
    float variation = MeadowWindNoise(p * 0.63 + seed.yx + float2(17.3, 41.7));
    float phase = time / max(1, _AutoGustInterval);
    float epoch = floor(phase), blend = frac(phase);
    blend = blend * blend * (3 - 2 * blend);
    float envelope = lerp(MeadowWindHash(float2(epoch, _AutoGustSeed)),
        MeadowWindHash(float2(epoch + 1, _AutoGustSeed)), blend);
    float threshold = lerp(0.78, 0.22, saturate(_AutoGustDensity));
    float packet = smoothstep(threshold, min(0.99, threshold + 0.24), field);
    float strength = packet * _AutoGustStrength * lerp(0.3, 1, envelope) * lerp(0.7, 1.1, variation);
    return (direction + side * (variation * 2 - 1) * _AutoGustVariation) * strength;
}

float2 MeadowGustCustom(float3 root, float time, float4 region, float4 flow, float pulseSpeed, float pulseAmount)
{
    if (region.w <= 0.001) return 0;
    float3 delta = root - region.xyz;
    float dist = length(delta);
    float radius = max(region.w, 0.001);
    if (dist >= radius) return 0;
    float weight = 1 - smoothstep(0, radius, dist);
    float2 radial = delta.xz / max(length(delta.xz), 0.1);
    float2 direction = flow.xy / max(length(flow.xy), 0.001);
    float pulse = lerp(1, 0.5 + 0.5 * sin(time * pulseSpeed - dist * 0.35), saturate(pulseAmount));
    return (direction * flow.z + float2(-radial.y, radial.x) * flow.w) * weight * pulse;
}

float2 MeadowGust(float3 root, float time, float4 region, float4 flow)
{
    return MeadowGustCustom(root, time, region, flow, _LocalPulseSpeed, _LocalPulseAmount);
}

float2 MeadowRegionalWind(float3 root, float time)
{
    float2 wind = MeadowGust(root, time, _LocalGustA, _LocalFlowA)
                + MeadowGust(root, time, _LocalGustB, _LocalFlowB);
    UNITY_BRANCH
    if (_UdonMeadowGustCount > 0.5)
    {
        wind += MeadowGustCustom(root, time, _UdonMeadowGustRegion0, _UdonMeadowGustFlow0, _UdonMeadowGustPulse0.x, _UdonMeadowGustPulse0.y);
        UNITY_BRANCH if (_UdonMeadowGustCount > 1.5)
            wind += MeadowGustCustom(root, time, _UdonMeadowGustRegion1, _UdonMeadowGustFlow1, _UdonMeadowGustPulse1.x, _UdonMeadowGustPulse1.y);
        UNITY_BRANCH if (_UdonMeadowGustCount > 2.5)
            wind += MeadowGustCustom(root, time, _UdonMeadowGustRegion2, _UdonMeadowGustFlow2, _UdonMeadowGustPulse2.x, _UdonMeadowGustPulse2.y);
        UNITY_BRANCH if (_UdonMeadowGustCount > 3.5)
            wind += MeadowGustCustom(root, time, _UdonMeadowGustRegion3, _UdonMeadowGustFlow3, _UdonMeadowGustPulse3.x, _UdonMeadowGustPulse3.y);
        UNITY_BRANCH if (_UdonMeadowGustCount > 4.5)
            wind += MeadowGustCustom(root, time, _UdonMeadowGustRegion4, _UdonMeadowGustFlow4, _UdonMeadowGustPulse4.x, _UdonMeadowGustPulse4.y);
        UNITY_BRANCH if (_UdonMeadowGustCount > 5.5)
            wind += MeadowGustCustom(root, time, _UdonMeadowGustRegion5, _UdonMeadowGustFlow5, _UdonMeadowGustPulse5.x, _UdonMeadowGustPulse5.y);
        UNITY_BRANCH if (_UdonMeadowGustCount > 6.5)
            wind += MeadowGustCustom(root, time, _UdonMeadowGustRegion6, _UdonMeadowGustFlow6, _UdonMeadowGustPulse6.x, _UdonMeadowGustPulse6.y);
        UNITY_BRANCH if (_UdonMeadowGustCount > 7.5)
            wind += MeadowGustCustom(root, time, _UdonMeadowGustRegion7, _UdonMeadowGustFlow7, _UdonMeadowGustPulse7.x, _UdonMeadowGustPulse7.y);
    }
    return wind;
}

float2 MeadowLocalWind(float3 root, float time)
{
    return MeadowAutomaticWind(root, time) + MeadowRegionalWind(root, time);
}

float3 MeadowActorPush(float3 root, float4 actor, float4 wake)
{
    if (actor.w <= 0.001) return 0;
    float radius = max(0.001, actor.w);
    float minH = max(0.01, _InteractionHeight * 0.5);
    float maxH = max(minH + 0.01, _InteractionHeight);

    float3 pushCenter = actor.xyz;
    float wakeWeight = 1.0;
    if (wake.w > 0.001)
    {
        float2 seg = wake.xz - actor.xz;
        float segLenSq = dot(seg, seg);
        if (segLenSq > 1e-5)
        {
            // Zero-lag capsule contact at actor.xyz (t=0) plus smooth trailing wake back to wake.xyz (t=1).
            float t = saturate(dot(root.xz - actor.xz, seg) / segLenSq);
            pushCenter = lerp(actor.xyz, wake.xyz, t);
            wakeWeight = lerp(1.0, (0.35 + 0.55 * saturate(wake.w)) * (1.0 - 0.35 * t), t);
            radius *= lerp(1.0, 0.80, t);
        }
    }

    float2 delta = root.xz - pushCenter.xz;
    float distanceXZ = length(delta);
    float weight = (1 - smoothstep(0, radius, distanceXZ)) * step(0.001, actor.w) * wakeWeight;
    weight *= 1 - smoothstep(minH, maxH, abs(root.y - pushCenter.y));
    float2 direction = distanceXZ > 0.001 ? delta / distanceXZ : float2(1, 0);
    return float3(direction.x, -0.48, direction.y) * weight;
}

float3 MeadowInteraction(float3 root)
{
    if (_InteractionStrength <= 0) return 0;
    float baseActive = max(max(_UdonMeadowActor0.w, _UdonMeadowActor1.w), max(_UdonMeadowActor2.w, _UdonMeadowActor3.w));
    if (baseActive <= 0.001 && _UdonMeadowActorCount < 4.5) return 0;

    float3 push = MeadowActorPush(root, _UdonMeadowActor0, _UdonMeadowWake0)
        + MeadowActorPush(root, _UdonMeadowActor1, _UdonMeadowWake1)
        + MeadowActorPush(root, _UdonMeadowActor2, _UdonMeadowWake2)
        + MeadowActorPush(root, _UdonMeadowActor3, _UdonMeadowWake3);

    UNITY_BRANCH
    if (_UdonMeadowActorCount > 4.5)
    {
        push += MeadowActorPush(root, _UdonMeadowActor4, _UdonMeadowWake4)
            + MeadowActorPush(root, _UdonMeadowActor5, _UdonMeadowWake5)
            + MeadowActorPush(root, _UdonMeadowActor6, _UdonMeadowWake6)
            + MeadowActorPush(root, _UdonMeadowActor7, _UdonMeadowWake7);
    }
    UNITY_BRANCH
    if (_UdonMeadowActorCount > 8.5)
    {
        push += MeadowActorPush(root, _UdonMeadowActor8, _UdonMeadowWake8)
            + MeadowActorPush(root, _UdonMeadowActor9, _UdonMeadowWake9)
            + MeadowActorPush(root, _UdonMeadowActor10, _UdonMeadowWake10)
            + MeadowActorPush(root, _UdonMeadowActor11, _UdonMeadowWake11);
    }
    UNITY_BRANCH
    if (_UdonMeadowActorCount > 12.5)
    {
        push += MeadowActorPush(root, _UdonMeadowActor12, _UdonMeadowWake12)
            + MeadowActorPush(root, _UdonMeadowActor13, _UdonMeadowWake13)
            + MeadowActorPush(root, _UdonMeadowActor14, _UdonMeadowWake14)
            + MeadowActorPush(root, _UdonMeadowActor15, _UdonMeadowWake15);
    }
    return push / max(1, length(push)) * _InteractionStrength;
}

#endif
