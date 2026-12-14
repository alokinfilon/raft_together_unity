// The far country from one picture painted around the horizon: one read for each pixel.
Shader "Raft/Sky"
{
    Properties
    {
        [NoScaleOffset] _Picture ("Picture", 2D) = "white" {}
    }
    SubShader
    {
        Tags { "Queue" = "Background" "RenderType" = "Background" "PreviewType" = "Skybox" }
        Cull Off
        ZWrite Off
        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vertex
            #pragma fragment Fragment
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_Picture); SAMPLER(sampler_Picture);

            struct Varyings
            {
                float4 position : SV_POSITION;
                float3 way : TEXCOORD0;
            };

            Varyings Vertex(float4 position : POSITION)
            {
                Varyings output;
                output.position = TransformObjectToHClip(position.xyz);
                output.way = position.xyz;
                return output;
            }

            half4 Fragment(Varyings input) : SV_Target
            {
                float3 way = normalize(input.way);
                float across = atan2(way.x, way.z) / 6.2831853 + 0.5;
                // the heights the picture's bottom and top rows hold
                float up = clamp((way.y + 0.15) / 0.5, 0.002, 0.998);
                // the sharpest copy always: the jump where atan2 wraps would otherwise pick a blurred one
                return half4(SAMPLE_TEXTURE2D_LOD(_Picture, sampler_Picture, float2(across, up), 0).rgb, 1);
            }
            ENDHLSL
        }
    }
}
