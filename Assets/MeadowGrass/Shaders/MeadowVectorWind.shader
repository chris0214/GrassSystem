Shader "Hidden/Meadow/Vector Wind"
{
    Properties
    {
        _WindDirection ("Direction", Float) = 65
        _WindSpeed ("Speed", Float) = 1
        _WindStrength ("Strength", Float) = 0.2
        _GustStrength ("Gust", Float) = 0.45
        _GustSize ("Wave width", Float) = 14
        _GustSharpness ("Wave focus", Float) = 2
        _WindTurbulence ("Turbulence", Float) = 0.18
        _WindMapSize ("World period", Float) = 128
    }
    SubShader
    {
        Cull Off ZWrite Off ZTest Always
        CGINCLUDE
            #include "UnityCustomRenderTexture.cginc"
            float _WindDirection, _WindSpeed, _WindStrength, _GustStrength;
            float _GustSize, _GustSharpness, _WindTurbulence, _WindMapSize;
            float4 WindField(float2 uv)
            {
                float angle = radians(_WindDirection);
                float2 direction = float2(sin(angle), cos(angle));
                // Cache the periodic spatial field; blades advect their sample positions using camera time.
                // Integer frequencies preserve the field at both repeat boundaries, including when wind turns.
                float cycles = max(1, floor(_WindMapSize / max(1, _GustSize) + 0.5));
                float low = sin(6.2831853 * (uv.x * 2 + uv.y) + sin(uv.y * 12.5663706));
                float waveA = 0.5 + 0.5 * sin(6.2831853 * cycles * uv.x + low * 1.5);
                float waveB = 0.5 + 0.5 * sin(6.2831853 * cycles * uv.y + low * 1.5);
                float directional = abs(direction.x) / max(0.001, abs(direction.x) + abs(direction.y));
                float wave = pow(saturate(lerp(waveB, waveA, directional)), max(0.5, _GustSharpness));
                float turbulence = sin(uv.x * 43.982297 + uv.y * 31.4159265)
                    * sin(uv.y * 56.5486678);
                float force = _WindStrength * (0.8 + low * 0.2) + _GustStrength * wave;
                float2 wind = direction * force + float2(direction.y, -direction.x) * turbulence * _WindTurbulence * force;
                return float4(wind, wave, 1);
            }
        ENDCG
        Pass
        {
            Name "INITIALIZE"
            CGPROGRAM
            #pragma target 3.5
            #pragma vertex InitCustomRenderTextureVertexShader
            #pragma fragment InitializeWind
            float4 InitializeWind(v2f_init_customrendertexture i) : SV_Target
            {
                return WindField(i.texcoord.xy);
            }
            ENDCG
        }
        Pass
        {
            Name "UPDATE"
            CGPROGRAM
            #pragma target 3.5
            #pragma vertex CustomRenderTextureVertexShader
            #pragma fragment UpdateWind
            float4 UpdateWind(v2f_customrendertexture i) : SV_Target
            {
                return WindField(i.globalTexcoord.xy);
            }
            ENDCG
        }
    }
    FallBack Off
}
