// Hand-drawn VFX shader for Boss attack effects (URP).
// Unlit, double-sided, configurable blend (additive / alpha), time-based UV scroll,
// HDR tint, multiplies particle vertex color.
// Keep this file ASCII-only: the ShaderLab lexer is not UTF-8 safe for property text,
// and some decorators (Tooltip) are rejected by the parser in this Unity version.
Shader "DualWorld/VFX/HandDrawn"
{
    Properties
    {
        [MainTexture] _BaseMap ("Texture", 2D) = "white" {}
        [HDR] _Color ("Tint (HDR)", Color) = (1, 1, 1, 1)
        _Scroll ("UV Scroll (uv per second)", Vector) = (0, 0, 0, 0)
        _Intensity ("Intensity", Float) = 1
        _AlphaPow ("Alpha Contrast", Range(0.2, 4)) = 1
        _RimColor ("Rim Color (HDR)", Color) = (0, 0, 0, 0)
        _RimPower ("Rim Power", Float) = 3
        _RimIntensity ("Rim Intensity", Float) = 0
        _RimAlpha ("Rim Alpha", Float) = 0
        _SrcBlend ("Src Blend", Float) = 5
        _DstBlend ("Dst Blend", Float) = 1
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent"
            "Queue" = "Transparent"
            "RenderPipeline" = "UniversalPipeline"
            "IgnoreProjector" = "True"
            "PreviewType" = "Plane"
        }

        Blend [_SrcBlend] [_DstBlend]
        ZWrite Off
        Cull Off

        Pass
        {
            Name "HandDrawnForward"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                float4 _Color;
                float4 _Scroll;
                float _Intensity;
                float _AlphaPow;
                float4 _RimColor;
                float _RimPower;
                float _RimIntensity;
                float _RimAlpha;
                float _SrcBlend;
                float _DstBlend;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
                half4 color : COLOR;
            };

            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                half4 color : COLOR;
                float3 normalWS : TEXCOORD1;
                float3 positionWS : TEXCOORD2;
            };

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                OUT.positionHCS = TransformObjectToHClip(IN.positionOS.xyz);
                float2 uv = IN.uv * _BaseMap_ST.xy + _BaseMap_ST.zw;
                uv += _Scroll.xy * _Time.y;
                OUT.uv = uv;
                OUT.color = IN.color;
                OUT.normalWS = TransformObjectToWorldNormal(IN.normalOS);
                OUT.positionWS = TransformObjectToWorld(IN.positionOS.xyz);
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                half4 tex = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, IN.uv);
                half3 rgb = tex.rgb * _Color.rgb * IN.color.rgb * _Intensity;
                half a = tex.a * _Color.a * IN.color.a;

                // 边缘光（Fresnel）：护盾泡壳靠它出体积感。默认强度 0，不影响其它材质。
                float3 V = SafeNormalize(GetWorldSpaceViewDir(IN.positionWS));
                float fres = pow(saturate(1.0 - saturate(dot(normalize(IN.normalWS), V))),
                                 max(_RimPower, 0.01));
                rgb += _RimColor.rgb * fres * _RimIntensity;
                a = saturate(a + fres * _RimAlpha);

                a = pow(saturate(a), _AlphaPow);
                return half4(rgb, a);
            }
            ENDHLSL
        }
    }

    Fallback Off
}
