// The phone shader for everything solid: a tint, a texture or vertex colours, one fixed sun
// when lit, and the far haze. No engine lights or shadows.
Shader "Raft/Foliage"
{
    Properties
    {
        [NoScaleOffset] _BaseMap ("Texture", 2D) = "white" {}
        _Tint ("Tint (linear)", Vector) = (1, 1, 1, 1)
        _Vertex ("Use vertex colours", Float) = 0
        _Lit ("Lit", Float) = 0
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Cull", Float) = 2
        _Cutoff ("Cutoff", Range(0, 1)) = 0.5
        _Haze ("Haze", Color) = (0.7, 0.83, 0.92, 1)
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Cull [_Cull]
            HLSLPROGRAM
            #pragma vertex Vertex
            #pragma fragment Fragment
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            CBUFFER_START(UnityPerMaterial)
                float4 _Tint;
                half4 _Haze;
                float _Vertex, _Lit, _Cull, _Cutoff;
            CBUFFER_END

            struct Attributes
            {
                float4 position : POSITION;
                float3 normal : NORMAL;
                float2 uv : TEXCOORD0;
                float4 colour : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 position : SV_POSITION;
                float3 world : TEXCOORD0;
                float3 normal : TEXCOORD1;
                float2 uv : TEXCOORD2;
                float4 colour : COLOR;
            };

            Varyings Vertex(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                output.world = TransformObjectToWorld(input.position.xyz);
                output.position = TransformWorldToHClip(output.world);
                output.normal = TransformObjectToWorldNormal(input.normal);
                output.uv = input.uv;
                output.colour = lerp(float4(1, 1, 1, 1), input.colour, _Vertex);
                return output;
            }

            half4 Fragment(Varyings input) : SV_Target
            {
                half4 painted = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv);
                clip(painted.a - _Cutoff);
                half3 colour = painted.rgb * _Tint.rgb * input.colour.rgb;
                if (_Lit > 0.5)
                {
                    float sun = saturate(dot(normalize(input.normal), normalize(float3(0.40, 0.71, -0.57))));
                    colour *= 0.4 + 0.7 * sun;
                }
                float haze = saturate((length(_WorldSpaceCameraPos - input.world) - 55) / 95) * 0.8;
                return half4(lerp(colour, _Haze.rgb, haze), 1);
            }
            ENDHLSL
        }
    }
}
