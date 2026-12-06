// DimensionWipe.shader
// 维度切换的全屏过渡层（Overlay Canvas 用）
//   · 沿 X 推进的发光扫光带（世界就是沿 X 展开的，方向对上更有"被切开"的感觉）
//   · 红/蓝轻微错位（模拟色差）
//   · 暗角 + 整体闪白
// 所有强度都由 DimensionTransition 组件按曲线驱动，默认全 0 = 完全透明。

Shader "Integration/DimensionWipe"
{
    Properties
    {
        [PerRendererData] _MainTex ("Texture", 2D) = "white" {}

        _Progress  ("Progress (0~1)", Range(0, 1)) = 0
        _ColorA    ("Color A (去 2D 暖金)", Color) = (1.00, 0.82, 0.45, 1)
        _ColorB    ("Color B (回 3D 冷蓝)", Color) = (0.45, 0.78, 1.00, 1)

        _BandX     ("Band X (-0.3~1.3)", Range(-0.3, 1.3)) = -0.3
        _BandWidth ("Band Width", Range(0.01, 0.6)) = 0.22
        _Edge      ("Edge Sharpness", Range(0.5, 8)) = 3.0

        _Wash      ("Color Wash", Range(0, 1)) = 0
        _Flash     ("Flash", Range(0, 1)) = 0
        _Vignette  ("Vignette", Range(0, 1)) = 0
        _Aberration("Aberration", Range(0, 0.08)) = 0
    }

    SubShader
    {
        Tags
        {
            "Queue" = "Overlay"
            "RenderType" = "Transparent"
            "IgnoreProjector" = "True"
            "PreviewType" = "Plane"
            "CanUseSpriteAtlas" = "True"
        }

        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        ZTest Always
        Cull Off

        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            #include "UnityCG.cginc"

            struct appdata_t
            {
                float4 vertex : POSITION;
                float2 uv     : TEXCOORD0;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float2 uv  : TEXCOORD0;
            };

            float  _Progress;
            float4 _ColorA;
            float4 _ColorB;
            float  _BandX;
            float  _BandWidth;
            float  _Edge;
            float  _Wash;
            float  _Flash;
            float  _Vignette;
            float  _Aberration;

            v2f vert (appdata_t v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                return o;
            }

            // 一条沿 X 的竖直发光带：x 越接近 _BandX 越亮
            float BandMask(float x, float offset)
            {
                float d = abs(x - (_BandX + offset));
                float w = max(_BandWidth, 0.001);
                float core = saturate(1.0 - d / w);
                return pow(core, _Edge);
            }

            fixed4 frag (v2f i) : SV_Target
            {
                float2 uv = i.uv;

                // 左右渐进色：左暖右冷，让扫过的方向有色彩走向
                float3 col = lerp(_ColorA.rgb, _ColorB.rgb, saturate(uv.x));

                // 扫光带本体 + 红蓝错位（假色差）
                float band   = BandMask(uv.x, 0.0);
                float bandR  = BandMask(uv.x, -_Aberration);
                float bandB  = BandMask(uv.x,  _Aberration);
                float3 bandCol = float3(bandR, band, bandB);

                // 扫光前后的一点余辉，避免"只有一条线"太干净
                float glow = BandMask(uv.x, 0.0) * 0.35;

                // 暗角
                float2 c = uv - 0.5;
                float vig = saturate(dot(c, c) * 2.6) * _Vignette;

                // 合成 alpha：闪白 + 扫光 + 暗角
                float washA = _Wash * _Progress * 0.45;
                float alpha = saturate(band * _Progress * 1.35 + glow * _Progress * 1.3 + vig * 0.9 + _Flash + washA);

                // 扫光区域更亮一点，暗角区域偏黑
                float3 finalCol = col * (0.60 + band * 2.1 + washA * 1.4) + float3(0.08, 0.08, 0.08) * vig;
                finalCol = lerp(finalCol, col, bandCol.b * 0.35);

                // 整体闪白时压向白色，避免过曝太脏
                finalCol = lerp(finalCol, float3(1, 1, 1), saturate(_Flash) * 0.55);

                return fixed4(finalCol, alpha);
            }
            ENDHLSL
        }
    }

    Fallback Off
}
