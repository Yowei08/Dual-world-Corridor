Shader "Timeworn/Floating Dust Mote"
{
    Properties
    {
        _GlowIntensity("Glow Intensity", Range(0.5, 3.0)) = 1.45
    }

    SubShader
    {
        Tags
        {
            "Queue" = "Transparent"
            "RenderType" = "Transparent"
            "IgnoreProjector" = "True"
            "RenderPipeline" = "UniversalPipeline"
        }

        Blend SrcAlpha One
        Cull Off
        ZWrite Off

        Pass
        {
            Name "DustMote"
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half _GlowIntensity;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv         : TEXCOORD0;
                half4  color      : COLOR;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv         : TEXCOORD0;
                half4  color      : COLOR;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.uv = input.uv;
                output.color = input.color;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float2 centered = input.uv * 2.0 - 1.0;
                float r2 = dot(centered, centered);
                // Smooth soft bokeh falloff with warm bright core
                half radial = half(saturate(1.0 - r2));
                half softGlow = radial * radial * radial;
                half core = half(smoothstep(0.32, 0.0, r2)) * 0.55h;
                half alpha = saturate(softGlow + core) * input.color.a;
                half3 col = input.color.rgb * (_GlowIntensity * (0.75h + core * 0.8h));
                return half4(col, alpha);
            }
            ENDHLSL
        }
    }
}
