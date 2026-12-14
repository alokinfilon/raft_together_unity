// River water for the phone: one surface, no lights, four texture reads. Two rippled maps drift
// downstream at different speeds and reflect the sky and sun; long soft streaks along the
// current show which way it runs.
Shader "Raft/Water"
{
    Properties
    {
        [NoScaleOffset] _Ripples ("Ripples", 2D) = "bump" {}
        [NoScaleOffset] _Noise ("Noise", 2D) = "gray" {}
        _Current ("Current", Float) = 0.9
        _AlongUv ("Current follows the UVs", Float) = 0
        _Deep ("Deep", Color) = (0.03, 0.27, 0.68, 1)
        _Shallow ("Shallow", Color) = (0.1, 0.5, 0.9, 1)
        _Sky ("Sky", Color) = (0.62, 0.82, 0.96, 1)
        _Foam ("Foam", Color) = (0.72, 0.92, 1.0, 1)
        _Haze ("Haze", Color) = (0.7, 0.83, 0.92, 1)
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vertex
            #pragma fragment Fragment
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_Ripples); SAMPLER(sampler_Ripples);
            TEXTURE2D(_Noise); SAMPLER(sampler_Noise);
            CBUFFER_START(UnityPerMaterial)
                float _Current, _AlongUv;
                half4 _Deep, _Shallow, _Sky, _Foam, _Haze;
            CBUFFER_END

            struct Varyings
            {
                float4 position : SV_POSITION;
                float3 world : TEXCOORD0;
                float2 uv : TEXCOORD1;
            };

            Varyings Vertex(float4 position : POSITION, float2 uv : TEXCOORD0)
            {
                Varyings output;
                output.uv = uv;
                output.world = TransformObjectToWorld(position.xyz);
                output.position = TransformWorldToHClip(output.world);
                return output;
            }

            half4 Fragment(Varyings input) : SV_Target
            {
                // UVs hold metres across and along the stream, so the current follows the bends
                float2 stream = _AlongUv > 0.5 ? input.uv : input.world.xz;
                float time = _Time.y;
                float2 flow = stream - float2(0, time * _Current);
                float2 one = SAMPLE_TEXTURE2D(_Ripples, sampler_Ripples, flow * float2(0.11, 0.08)).xy * 2 - 1;
                float2 two = SAMPLE_TEXTURE2D(_Ripples, sampler_Ripples,
                    (stream - float2(time * 0.15, time * _Current * 1.6)) * float2(0.23, 0.18)).xy * 2 - 1;
                float2 slope = (one + two * 0.7) * 0.22;
                float3 surface = normalize(float3(slope.x, 1, slope.y));
                float3 toEye = _WorldSpaceCameraPos - input.world;
                float distanceToEye = length(toEye);
                float3 view = toEye / distanceToEye;
                // broad patches of deeper and shallower colour, carried along slowly
                float depth = SAMPLE_TEXTURE2D(_Noise, sampler_Noise,
                    (stream - float2(0, time * _Current * 0.5)) * float2(0.035, 0.018)).r;
                half3 colour = lerp(_Deep.rgb, _Shallow.rgb, smoothstep(0.3, 0.7, depth));
                float fresnel = pow(1 - saturate(dot(surface, view)), 4);
                colour = lerp(colour, _Sky.rgb, clamp(0.04 + fresnel * 0.6, 0, 0.5));
                // streaks drawn out along the current
                float streak = SAMPLE_TEXTURE2D(_Noise, sampler_Noise, flow * float2(0.21, 0.028) + slope * 0.12).r;
                colour = lerp(colour, _Foam.rgb, smoothstep(0.64, 0.74, streak) * 0.35);
                float3 sun = normalize(float3(0.15, 0.55, 0.82));
                float glint = pow(max(dot(reflect(-view, surface), sun), 0), 90);
                colour += glint * 0.3;
                float haze = saturate((distanceToEye - 55) / 95) * 0.8;
                return half4(lerp(colour, _Haze.rgb, haze), 1);
            }
            ENDHLSL
        }
    }
}
