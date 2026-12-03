Shader "DualWorld/TimewornSlashArc"
{
    Properties
    {
        [HDR] _CoreColor ("Impact Core", Color) = (2.0, 1.92, 1.72, 1.0)
        [HDR] _EdgeColor ("Shockwave Rim", Color) = (1.35, 1.02, 0.52, 1.0)
        _Progress ("Expand Progress", Range(0, 1)) = 0.5
        _Alpha ("Alpha", Range(0, 1)) = 1.0
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent"
            "Queue" = "Transparent+50"
            "RenderPipeline" = "UniversalPipeline"
        }

        Blend SrcAlpha One
        ZWrite Off
        Cull Off

        Pass
        {
            Name "PunchShockwave"
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            CBUFFER_START(UnityPerMaterial)
                float4 _CoreColor;
                float4 _EdgeColor;
                float _Progress;
                float _Alpha;
            CBUFFER_END

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                OUT.positionHCS = TransformObjectToHClip(IN.positionOS.xyz);
                OUT.uv = IN.uv;
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                // Centered radial coordinates [-1, 1]
                float2 p = IN.uv * 2.0 - 1.0;
                float r = length(p);
                float ang = atan2(p.y, p.x);

                // Expanding razor-sharp air shockwave ring (expands from r=0.18 -> 0.92)
                float ringRadius = lerp(0.18, 0.92, _Progress);
                float ringWidth = lerp(0.16, 0.045, _Progress);
                float ring = exp(-pow((r - ringRadius) / max(0.01, ringWidth), 2.0));

                // 8-ray crisp fighting-game impact star flash at early frames (0..0.45)
                float starFade = 1.0 - smoothstep(0.08, 0.50, _Progress);
                float rays = pow(abs(cos(ang * 4.0)), 6.0) * 0.65 + pow(abs(cos(ang * 2.0 + 0.785)), 10.0) * 0.55;
                float star = starFade * exp(-r * 3.4) * (0.45 + rays);

                // Subtle sonic speed-line breaks around the shockwave ring
                float breakMask = 0.78 + 0.22 * sin(ang * 12.0 + _Progress * 6.0);

                float intensity = (ring * breakMask + star) * (1.0 - smoothstep(0.92, 1.0, r));
                float3 col = lerp(_EdgeColor.rgb, _CoreColor.rgb, saturate(star * 1.4 + ring * 0.65));

                float alpha = saturate(intensity * _Alpha);
                return half4(col, alpha);
            }
            ENDHLSL
        }
    }
}
