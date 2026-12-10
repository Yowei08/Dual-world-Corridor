Shader "Custom/SkyAncestorGhost"
{
    Properties
    {
        [HDR] _MainColor ("主体灵光颜色 (冰蓝/暖金)", Color) = (0.48, 0.84, 1.0, 0.55)
        [HDR] _RimColor ("边缘菲涅尔圣光色", Color) = (1.15, 1.35, 1.55, 1.0)
        _RimPower ("边缘光锐度", Range(0.5, 6.0)) = 2.0
        _OverallAlpha ("整体透明度", Range(0.0, 1.0)) = 0.46
        _FadeBottom ("脚底渐隐起始高度 (局部Y)", Float) = 0.02
        _FadeRange ("脚底渐隐过渡范围", Float) = 0.58
        _ShimmerSpeed ("灵光微波动速度", Float) = 1.6
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent"
            "Queue" = "Transparent"
            "RenderPipeline" = "UniversalPipeline"
        }
        LOD 100

        // Pass 1: Depth Pre-Pass so translucent spirit never shows messy overlapping back-faces
        Pass
        {
            Name "DepthPrepass"
            ZWrite On
            ColorMask 0
            Cull Back

            HLSLPROGRAM
            #pragma vertex vertDepth
            #pragma fragment fragDepth
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
            };

            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                float localY : TEXCOORD0;
            };

            CBUFFER_START(UnityPerMaterial)
                float4 _MainColor;
                float4 _RimColor;
                float _RimPower;
                float _OverallAlpha;
                float _FadeBottom;
                float _FadeRange;
                float _ShimmerSpeed;
            CBUFFER_END

            Varyings vertDepth(Attributes IN)
            {
                Varyings OUT;
                OUT.positionHCS = TransformObjectToHClip(IN.positionOS.xyz);
                OUT.localY = IN.positionOS.y;
                return OUT;
            }

            half4 fragDepth(Varyings IN) : SV_Target
            {
                // Discard completely faded sole pixels so they don't occlude floor behind them
                float bottomFade = smoothstep(_FadeBottom, _FadeBottom + max(0.01, _FadeRange), IN.localY);
                clip(bottomFade - 0.05);
                return 0;
            }
            ENDHLSL
        }

        // Pass 2: Luminous Fresnel Ghost Shell + Bottom-Up Ethereal Fade
        Pass
        {
            Name "GhostForward"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            ZTest LEqual
            Cull Back

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
            };

            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                float3 normalWS : TEXCOORD0;
                float3 viewDirWS : TEXCOORD1;
                float localY : TEXCOORD2;
            };

            CBUFFER_START(UnityPerMaterial)
                float4 _MainColor;
                float4 _RimColor;
                float _RimPower;
                float _OverallAlpha;
                float _FadeBottom;
                float _FadeRange;
                float _ShimmerSpeed;
            CBUFFER_END

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                VertexPositionInputs posInputs = GetVertexPositionInputs(IN.positionOS.xyz);
                VertexNormalInputs normInputs = GetVertexNormalInputs(IN.normalOS);

                OUT.positionHCS = posInputs.positionCS;
                OUT.normalWS = normInputs.normalWS;
                OUT.viewDirWS = GetWorldSpaceNormalizeViewDir(posInputs.positionWS);
                OUT.localY = IN.positionOS.y;
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float3 N = normalize(IN.normalWS);
                float3 V = normalize(IN.viewDirWS);

                // Fresnel rim luminescence (ethereal glowing edge, crystal-clear center)
                float fresnel = pow(1.0 - saturate(dot(N, V)), _RimPower);

                // Subtle upward flowing spirit shimmer
                float shimmer = 0.90 + 0.10 * sin(IN.localY * 6.5 - _Time.y * _ShimmerSpeed);

                float3 finalRGB = lerp(_MainColor.rgb, _RimColor.rgb, fresnel) * shimmer;

                // Smooth bottom-up foot dissipation
                float bottomFade = smoothstep(_FadeBottom, _FadeBottom + max(0.01, _FadeRange), IN.localY);
                float finalAlpha = saturate((_OverallAlpha + fresnel * 0.50) * bottomFade);

                return half4(finalRGB, finalAlpha);
            }
            ENDHLSL
        }
    }
}
