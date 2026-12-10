Shader "Timeworn/Past/Background Atmosphere"
{
    Properties
    {
        _Tint ("Pearl tint", Color) = (0.94, 0.88, 0.86, 1)
        _Opacity ("Background wash", Range(0, 0.65)) = 0.26
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent" }
        Pass
        {
            Cull Off
            ZWrite Off
            ZTest LEqual
            Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _Tint;
                half _Opacity;
            CBUFFER_END
            struct Varyings { float4 positionCS : SV_POSITION; };
            Varyings Vert(float3 positionOS : POSITION)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(positionOS);
                // The reality camera can see the distant paper stage across the cloud sea.
                // Only draw the wash for cameras on the near side of the past stage.
                float depth = TransformObjectToWorld(float3(0, 0, 0)).z - GetCameraPositionWS().z;
                if (depth < 0 || depth > 100) o.positionCS = float4(2, 2, 2, 1);
                return o;
            }
            half4 Frag(Varyings input) : SV_Target { return half4(_Tint.rgb, _Opacity); }
            ENDHLSL
        }
    }
}
