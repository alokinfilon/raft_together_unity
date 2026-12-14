// Everything standing on the banks. The sun never moves, so its light is added once per corner.
// Painted by the corners' colours, times one tint.
Shader "Raft/Scenery"
{
    Properties
    {
        _Tint ("Tint (linear)", Vector) = (1, 1, 1, 1)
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
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _Tint;
                half4 _Haze;
            CBUFFER_END

            struct Attributes
            {
                float4 position : POSITION;
                float3 normal : NORMAL;
                float4 colour : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 position : SV_POSITION;
                half3 lit : TEXCOORD0;
                half haze : TEXCOORD1;
            };

            Varyings Vertex(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                float3 world = TransformObjectToWorld(input.position.xyz);
                output.position = TransformWorldToHClip(world);
                float3 facing = normalize(TransformObjectToWorldNormal(input.normal));
                float light = 0.32 + max(dot(facing, normalize(float3(0.4015, 0.714, -0.5734))), 0.0);
                // the colours are kept as seen on screen
                output.lit = SRGBToLinear(input.colour.rgb) * _Tint.rgb * light;
                output.haze = saturate((length(_WorldSpaceCameraPos - world) - 55) / 95) * 0.8;
                return output;
            }

            half4 Fragment(Varyings input) : SV_Target
            {
                return half4(lerp(input.lit, _Haze.rgb, input.haze), 1);
            }
            ENDHLSL
        }
    }
}
