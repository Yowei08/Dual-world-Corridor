Shader "Timeworn/Act1 Miniature"
{
    Properties
    {
        _BaseColor("Stone Color", Color) = (1, 1, 1, 1)
        _ShadeStrength("Directional Shading", Range(0, 1)) = 0.3
    }

    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" }
        Pass
        {
            Name "Illustration"
            Tags { "LightMode"="UniversalForward" }
            Cull Back
            ZWrite On

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                half _ShadeStrength;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                half3 normalWS : TEXCOORD0;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                half angle = dot(normalize(input.normalWS), half3(-0.38h, 0.83h, -0.41h));
                half shade = 1.0h - _ShadeStrength * (1.0h - saturate(angle * 0.68h + 0.39h));
                return half4(_BaseColor.rgb * shade, 1.0h);
            }
            ENDHLSL
        }
    }
}
