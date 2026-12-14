// See-through and unlit, coloured by the vertices: particles and the rings on the water.
Shader "Raft/Soft"
{
    Properties
    {
        [NoScaleOffset] _BaseMap ("Texture", 2D) = "white" {}
        _Solid ("How solid", Float) = 1
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vertex
            #pragma fragment Fragment
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            CBUFFER_START(UnityPerMaterial)
                float _Solid;
            CBUFFER_END

            struct Varyings
            {
                float4 position : SV_POSITION;
                float2 uv : TEXCOORD0;
                float4 colour : COLOR;
            };

            Varyings Vertex(float4 position : POSITION, float2 uv : TEXCOORD0, float4 colour : COLOR)
            {
                Varyings output;
                output.position = TransformObjectToHClip(position.xyz);
                output.uv = uv;
                output.colour = colour;
                return output;
            }

            half4 Fragment(Varyings input) : SV_Target
            {
                half4 colour = input.colour * SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv);
                colour.a *= _Solid;
                return colour;
            }
            ENDHLSL
        }
    }
}
