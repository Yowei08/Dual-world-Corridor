// DimensionRush.shader
// 维度穿越的开屏式过渡（屏幕空间，Overlay Canvas）
// 视觉语言参考"版本活动开屏"：径向光爆 + 放射状光束 + 中心高光核 + 扩散光环
//   · 不使用整屏纯色铺满（_Wash 默认 0，需要时才开）
//   · 光束数量/锐度/扩散半径/颜色全部由材质参数控制

Shader "Integration/DimensionRush"
{
    Properties
    {
        [PerRendererData] _MainTex ("Texture", 2D) = "white" {}

        _Power     ("Power (0~1)", Range(0, 1)) = 0
        _Core      ("Core Flash (0~1)", Range(0, 1)) = 0
        _RingR     ("Ring Radius", Range(0, 1.6)) = 0.05
        _RingW     ("Ring Width", Range(0.01, 0.8)) = 0.18
        _Streaks   ("Streak Count", Range(4, 80)) = 34
        _StreakPow ("Streak Sharpness", Range(2, 40)) = 14
        _StreakLen ("Streak Length", Range(0.05, 1.5)) = 0.85

        _ColorA    ("Color A (暖金)", Color) = (1.00, 0.82, 0.42, 1)
        _ColorB    ("Color B (冷蓝)", Color) = (0.42, 0.78, 1.00, 1)

        _Wash      ("Full-screen Wash", Range(0, 1)) = 0
        _Vignette  ("Vignette", Range(0, 1)) = 0
    }

    SubShader
    {
        Tags
        {
            "Queue" = "Overlay"
            "RenderType" = "Transparent"
            "IgnoreProjector" = "True"
            "PreviewType" = "Plane"
        }

        Blend SrcAlpha One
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

            float  _Power;
            float  _Core;
            float  _RingR;
            float  _RingW;
            float  _Streaks;
            float  _StreakPow;
            float  _StreakLen;
            float4 _ColorA;
            float4 _ColorB;
            float  _Wash;
            float  _Vignette;

            v2f vert (appdata_t v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                return o;
            }

            fixed4 frag (v2f i) : SV_Target
            {
                float2 p = i.uv - 0.5;
                p.x *= 1.7778;                     // 16:9 下让光爆接近正圆
                float r = length(p);
                float ang = atan2(p.y, p.x);
                float2 dir = r > 0.0001 ? p / r : float2(0, 0);

                // ① 放射状光束：角度上的高频条纹
                float spokes = sin(ang * _Streaks) * 0.5 + 0.5;
                spokes = pow(spokes, _StreakPow);

                // 光束只往外延伸一段，形成"拖尾"
                float tail = saturate(1.0 - r / _StreakLen);
                float streak = spokes * tail;

                // ② 扩散光环：_RingR 由组件从 0 推到 1.4
                float ring = saturate(1.0 - abs(r - _RingR) / max(_RingW, 0.001));
                ring = pow(ring, 2.2);

                // ③ 中心高光核（很短，一瞬间的白热）
                float core = saturate(1.0 - r / 0.16);
                core = pow(core, 2.5);

                // ④ 冷热混合：越靠中心越热，外围偏向另一色
                float3 col = lerp(_ColorA.rgb, _ColorB.rgb, saturate(r * 1.6));
                float3 hot = lerp(col, float3(1, 1, 1), 0.55);

                float3 finalCol = col * streak * _Power * 1.8
                                + hot * ring * _Power * 2.6
                                + float3(1, 1, 1) * core * _Core;

                // 全屏色染（默认关；开着会变"整屏铺色"，一般不开）
                finalCol += col * _Wash * _Power * 0.25;

                // 暗角：把注意力压到中心
                float vig = saturate(dot(p, p) * 1.9) * _Vignette;
                finalCol *= (1.0 - vig * 0.75);

                // Additive 混合：alpha 当作亮度权重
                float alpha = saturate(streak * _Power + ring * _Power + core * _Core);

                return fixed4(finalCol, alpha);
            }
            ENDHLSL
        }
    }

    Fallback Off
}
