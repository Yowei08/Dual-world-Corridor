Shader "Timeworn/Reality Stone"
{
    Properties
    {
        _BaseColor("Base Color", Color) = (1, 1, 1, 1)
        _CoolColor("Shadow Tint", Color) = (0.58, 0.72, 0.88, 1)
        _MistColor("Horizon Tint", Color) = (0.65, 0.76, 0.89, 1)
        _Metal("Brass Highlight", Range(0, 1)) = 0
        _Ember("Crystal Glow", Range(0, 1)) = 0
        _Grain("Stone Variation", Range(0, 0.2)) = 0.04
        _Mist("Distance Haze", Range(0, 1)) = 0.62
        _Cloud("Cloud", Range(0, 1)) = 0
    }

    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" }
        Pass
        {
            Name "Painted Reality"
            Tags { "LightMode"="UniversalForward" }
            Cull Back
            ZWrite On

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vertex
            #pragma fragment Fragment
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                half4 _CoolColor;
                half4 _MistColor;
                half _Metal;
                half _Ember;
                half _Grain;
                half _Mist;
                half _Cloud;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half3 normalWS : TEXCOORD1;
            };

            Varyings Vertex(Attributes input)
            {
                Varyings output;
                output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                return output;
            }

            half4 Fragment(Varyings input) : SV_Target
            {
                half3 n = normalize(input.normalWS);
                const half3 sun = half3(-0.47h, 0.79h, 0.39h);
                half3 view = normalize(GetWorldSpaceViewDir(input.positionWS) + float3(0, 0.0001, 0));
                half direct = smoothstep(-0.20h, 0.88h, dot(n, sun));
                half hemisphere = saturate(n.y * 0.47h + 0.53h);
                half3 warm = half3(1.14h, 1.04h, 0.93h);
                half3 lit = lerp(lerp(_CoolColor.rgb, 0.93h, hemisphere * 0.36h), warm, direct);

                float3 p = input.positionWS;
                half pattern = sin(dot(p, float3(0.071, 0.33, 0.12))) * sin(dot(p, float3(-0.118, 0.12, 0.15)));
                half3 color = _BaseColor.rgb * lit * (1.0h + pattern * _Grain);
                half glint = pow(saturate(dot(n, normalize(sun + view))), 17.0h);
                color += _Metal * (glint * 0.46h + pow(1 - saturate(dot(n, view)), 3.0h) * 0.105h)
                       * half3(1.0h, 0.68h, 0.33h);
                color = lerp(color, _BaseColor.rgb * (1.0h + 0.42h * direct) + half3(0.025h, 0.035h, 0.04h), _Ember);
                color = lerp(color, _BaseColor.rgb * lerp(0.83h, 1.07h, hemisphere), _Cloud * 0.72h);

                float eye = LinearEyeDepth(input.positionCS.z, _ZBufferParams);
                float eyeOrtho = abs(dot(p - GetCameraPositionWS(), GetViewForwardDir()));
                eye = lerp(eye, eyeOrtho, unity_OrthoParams.w);
                half haze = smoothstep(27.0, 158.0, eye) * _Mist;
                return half4(lerp(color, _MistColor.rgb, haze), 1.0h);
            }
            ENDHLSL
        }
    }
}
