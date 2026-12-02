Shader "Timeworn/Act1 Miniature"
{
    Properties
    {
        _BaseColor("Stone Color", Color) = (1, 1, 1, 1)
        _ShadeStrength("Directional Shading", Range(0, 1)) = 0.3

        [Header(Stylized Storybook Detail)]
        _TileScale("Stone Course Scale", Float) = 0.52
        _PatternStrength("Soft Linework Detail", Range(0, 1)) = 0.22
        _TopRimStrength("Warm Top Rim", Range(0, 1)) = 0.18

        [Header(Shadows and Ambient Occlusion)]
        _ShadowStrength("Soft Shadow Strength", Range(0, 1)) = 0.36
        _AOStrength("Soft SSAO Strength", Range(0, 1)) = 0.45
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Opaque"
            "RenderPipeline" = "UniversalPipeline"
            "Queue" = "Geometry"
        }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            half4 _BaseColor;
            half _ShadeStrength;
            half _TileScale;
            half _PatternStrength;
            half _TopRimStrength;
            half _ShadowStrength;
            half _AOStrength;
        CBUFFER_END
        ENDHLSL

        Pass
        {
            Name "Illustration"
            Tags { "LightMode" = "UniversalForward" }
            Cull Back
            ZWrite On

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag

            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half3  normalWS   : TEXCOORD1;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            float Hash21(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            float ValueNoise2D(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                float2 u = f * f * (3.0 - 2.0 * f);
                float a = Hash21(i);
                float b = Hash21(i + float2(1.0, 0.0));
                float c = Hash21(i + float2(0.0, 1.0));
                float d = Hash21(i + float2(1.0, 1.0));
                return lerp(lerp(a, b, u.x), lerp(c, d, u.x), u.y);
            }

            // Crisp, minimal storybook architectural lines (Monument Valley / Gris inspired)
            float2 MiniatureCourses(float2 uv, float2 aspect, float jointWidth)
            {
                float2 p = uv * aspect;
                float row = floor(p.y);
                p.x += frac(row * 0.5);

                float2 cell = floor(p);
                float2 f = frac(p);

                float dx = min(f.x, 1.0 - f.x) / max(aspect.x, 0.001);
                float dy = min(f.y, 1.0 - f.y) / max(aspect.y, 0.001);
                float d = min(dx, dy);

                float joint = 1.0 - smoothstep(jointWidth * 0.35, jointWidth * 1.25, d);
                float cellTone = Hash21(cell) - 0.5;
                return float2(joint, cellTone);
            }

            Varyings Vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);

                output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

                float3 p = input.positionWS;
                half3 n = normalize(input.normalWS);

                half isPast2D = 1.0h - smoothstep(0.01h, 0.06h, _ShadeStrength);
                half isRealityStone = smoothstep(0.22h, 0.30h, _ShadeStrength);
                half isCloud3D = saturate(1.0h - isPast2D - isRealityStone);

                half luma = dot(_BaseColor.rgb, half3(0.299h, 0.587h, 0.114h));
                half pastSolidMask = saturate((0.91h - luma) * 5.0h);

                float tileScale = max(_TileScale, 0.1);
                half topMask = smoothstep(0.55h, 0.85h, n.y);
                half sideXMask = step(abs(n.z), abs(n.x));

                float2 topUV = p.xz * tileScale;
                float2 sideUV = lerp(p.xy, p.zy, sideXMask) * tileScale;
                float2 detailUV = lerp(sideUV, topUV, topMask);

                float2 topStone = MiniatureCourses(topUV, float2(0.55, 0.90), 0.022);
                float2 sideStone = MiniatureCourses(sideUV, float2(0.48, 1.20), 0.020);
                float2 stone = lerp(sideStone, topStone, topMask);

                half softPaper = half(ValueNoise2D(detailUV * 2.4));

                float2 screenUV = GetNormalizedScreenSpaceUV(input.positionCS);
                AmbientOcclusionFactor aoFactor = GetScreenSpaceAmbientOcclusion(screenUV);
                half ssao3D = lerp(1.0h, aoFactor.indirectAmbientOcclusion, _AOStrength * (1.0h - isCloud3D * 0.85h));
                half ssao2D = lerp(1.0h, aoFactor.indirectAmbientOcclusion, _AOStrength * 0.28h * pastSolidMask);

                half3 albedo = _BaseColor.rgb;

                // --- 2D Past World: Luminous warm peach/cream illustration (faithfully clean!) ---
                if (isPast2D > 0.01h)
                {
                    half d = _PatternStrength * pastSolidMask * isPast2D;
                    half3 pastCol = albedo * (1.0h + half(stone.y) * 0.045h * d + (softPaper - 0.5h) * 0.035h * d);

                    // Very gentle warm-terracotta architectural linework
                    half3 warmLine = pastCol * half3(0.87h, 0.80h, 0.76h);
                    pastCol = lerp(pastCol, warmLine, half(stone.x) * 0.42h * d);

                    // Crisp warm cream top rim on walkable edges
                    pastCol += half3(0.07h, 0.055h, 0.035h) * topMask * _TopRimStrength * pastSolidMask;

                    // Subtle warm-rose contact AO
                    pastCol *= lerp(half3(0.95h, 0.89h, 0.87h), half3(1.0h, 1.0h, 1.0h), ssao2D);
                    albedo = lerp(albedo, pastCol, isPast2D);
                }

                // --- 3D Reality Materials: Clean painted cerulean-blue miniature shading ---
                if (isPast2D < 0.99h)
                {
                    half d3 = _PatternStrength * isRealityStone;
                    half3 realAlbedo = _BaseColor.rgb * (1.0h + half(stone.y) * 0.065h * d3 + (softPaper - 0.5h) * 0.045h * d3);
                    realAlbedo = lerp(realAlbedo, realAlbedo * half3(0.76h, 0.81h, 0.90h), half(stone.x) * 0.48h * d3);

                    float4 shadowCoord = TransformWorldToShadowCoord(p);
                    Light mainLight = GetMainLight(shadowCoord);
                    half3 sunDir = dot(mainLight.direction, mainLight.direction) > 0.001h
                        ? normalize(mainLight.direction)
                        : normalize(half3(-0.38h, 0.83h, -0.41h));
                    half shadowAtten = lerp(1.0h, mainLight.shadowAttenuation, _ShadowStrength * isRealityStone);

                    half angle = dot(n, sunDir);
                    half litFactor = saturate(angle * 0.68h + 0.39h) * shadowAtten;
                    half shade = 1.0h - _ShadeStrength * (1.0h - litFactor);

                    half3 pastelShadow = lerp(half3(0.90h, 0.94h, 1.02h), half3(1.04h, 1.02h, 0.98h), litFactor);
                    half3 realCol = realAlbedo * shade * pastelShadow * lerp(half3(0.84h, 0.89h, 0.97h), half3(1.0h, 1.0h, 1.0h), ssao3D);

                    #if defined(_ADDITIONAL_LIGHTS)
                    {
                        InputData inputData = (InputData)0;
                        inputData.positionWS = p;
                        inputData.normalizedScreenSpaceUV = screenUV;
                        uint pixelLightCount = GetAdditionalLightsCount();
                        half3 addLightAccum = half3(0.0h, 0.0h, 0.0h);
                        LIGHT_LOOP_BEGIN(pixelLightCount)
                            Light addLight = GetAdditionalLight(lightIndex, p);
                            half addNdotL = saturate(dot(n, addLight.direction) * 0.72h + 0.28h);
                            addLightAccum += addLight.color * (addLight.distanceAttenuation * addNdotL);
                        LIGHT_LOOP_END
                        realCol += realAlbedo * addLightAccum * (1.0h - isCloud3D * 0.8h) * 0.65h;
                    }
                    #endif

                    albedo = lerp(realCol, albedo, isPast2D);
                }

                return half4(albedo, 1.0h);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }

            ZWrite On
            ZTest LEqual
            ColorMask 0
            Cull Back

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex ShadowVert
            #pragma fragment ShadowFrag
            #pragma multi_compile_instancing
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            float3 _LightDirection;
            float3 _LightPosition;

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            Varyings ShadowVert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);

                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                float3 normalWS = TransformObjectToWorldNormal(input.normalOS);

                #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                    float3 lightDirectionWS = normalize(_LightPosition - positionWS);
                #else
                    float3 lightDirectionWS = _LightDirection;
                #endif

                float4 positionCS = TransformWorldToHClip(ApplyShadowBias(positionWS, normalWS, lightDirectionWS));
                output.positionCS = ApplyShadowClamping(positionCS);
                return output;
            }

            half4 ShadowFrag(Varyings input) : SV_Target
            {
                return 0;
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }

            ZWrite On
            ColorMask R
            Cull Back

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex DepthVert
            #pragma fragment DepthFrag
            #pragma multi_compile_instancing

            struct Attributes
            {
                float4 positionOS : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings DepthVert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                return output;
            }

            half DepthFrag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                return input.positionCS.z;
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }

            ZWrite On
            Cull Back

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex DepthNormalsVert
            #pragma fragment DepthNormalsFrag
            #pragma multi_compile_instancing
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/RenderingLayers.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                half3  normalWS   : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings DepthNormalsVert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.normalWS = NormalizeNormalPerVertex(TransformObjectToWorldNormal(input.normalOS));
                return output;
            }

            void DepthNormalsFrag(
                Varyings input,
                out half4 outNormalWS : SV_Target0
            #ifdef _WRITE_RENDERING_LAYERS
                , out uint outRenderingLayers : SV_Target1
            #endif
            )
            {
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

                #if defined(_GBUFFER_NORMALS_OCT)
                    float3 normalWS = normalize(input.normalWS);
                    float2 octNormalWS = PackNormalOctQuadEncode(normalWS);
                    float2 remappedOctNormalWS = saturate(octNormalWS * 0.5 + 0.5);
                    half3 packedNormalWS = half3(PackFloat2To888(remappedOctNormalWS));
                    outNormalWS = half4(packedNormalWS, 0.0);
                #else
                    outNormalWS = half4(NormalizeNormalPerPixel(input.normalWS), 0.0);
                #endif

                #ifdef _WRITE_RENDERING_LAYERS
                    outRenderingLayers = EncodeMeshRenderingLayer();
                #endif
            }
            ENDHLSL
        }
    }
}
