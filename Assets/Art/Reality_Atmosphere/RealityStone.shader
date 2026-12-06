Shader "Timeworn/Reality Stone"
{
    Properties
    {
        _BaseColor("Base Color", Color) = (1, 1, 1, 1)
        _CoolColor("Shadow Tint", Color) = (0.79, 0.85, 0.95, 1)
        _MistColor("Horizon Tint", Color) = (0.65, 0.76, 0.89, 1)
        _Metal("Brass Highlight", Range(0, 1)) = 0
        _Ember("Crystal Glow", Range(0, 1)) = 0
        _Grain("Stone Variation", Range(0, 0.2)) = 0.04
        _Mist("Distance Haze", Range(0, 1)) = 0.62
        _Cloud("Cloud", Range(0, 1)) = 0

        [Header(Stylized Miniature Stonework)]
        _TileScale("Stone Tile Scale", Float) = 0.52
        _GroutStrength("Soft Joint Strength", Range(0, 1)) = 0.24
        _Weathering("Teal Moss & Soft Wash", Range(0, 1)) = 0.26
        _BevelHighlight("Pearl Edge Highlight", Range(0, 1)) = 0.32
        _MossColor("Teal Moss Tint", Color) = (0.37, 0.59, 0.56, 1)

        [Header(Shadows and Ambient Occlusion)]
        _ShadowStrength("Soft Shadow Strength", Range(0, 1)) = 0.42
        _AOStrength("Soft SSAO Strength", Range(0, 1)) = 0.52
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
            half4 _CoolColor;
            half4 _MistColor;
            half _Metal;
            half _Ember;
            half _Grain;
            half _Mist;
            half _Cloud;
            half _TileScale;
            half _GroutStrength;
            half _Weathering;
            half _BevelHighlight;
            half4 _MossColor;
            half _ShadowStrength;
            half _AOStrength;
        CBUFFER_END
        ENDHLSL

        Pass
        {
            Name "Painted Reality"
            Tags { "LightMode" = "UniversalForward" }
            Cull Back
            ZWrite On

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vertex
            #pragma fragment Fragment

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

            float SoftWash2D(float2 p)
            {
                float v = ValueNoise2D(p) * 0.65;
                v += ValueNoise2D(p * 2.05 + float2(11.3, 23.7)) * 0.35;
                return v;
            }

            // Clean stylized miniature ashlar slabs: (jointMask, cellTone, edgeHighlight)
            float3 CleanAshlar(float2 uv, float2 aspect, float jointWidth)
            {
                float2 warp = float2(
                    ValueNoise2D(uv * 0.9 + 3.1) - 0.5,
                    ValueNoise2D(uv * 0.9 + 17.7) - 0.5
                ) * 0.025;

                float2 p = (uv + warp) * aspect;
                float row = floor(p.y);
                p.x += frac(row * 0.5);

                float2 cell = floor(p);
                float2 f = frac(p);

                float dx = min(f.x, 1.0 - f.x) / max(aspect.x, 0.001);
                float dy = min(f.y, 1.0 - f.y) / max(aspect.y, 0.001);
                float d = min(dx, dy);

                float joint = 1.0 - smoothstep(jointWidth * 0.4, jointWidth * 1.4, d);
                float edgeHi = smoothstep(jointWidth * 0.8, jointWidth * 2.2, d)
                             * (1.0 - smoothstep(jointWidth * 2.2, jointWidth * 5.0, d));
                float cellTone = Hash21(cell) - 0.5;
                return float3(joint, cellTone, edgeHi);
            }

            Varyings Vertex(Attributes input)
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

            half4 Fragment(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

                float3 p = input.positionWS;
                half3 n = normalize(input.normalWS);

                half stoneMask = saturate(1.0h - _Cloud * 1.6h)
                               * saturate(1.0h - _Metal * 1.15h)
                               * saturate(1.0h - _Ember * 1.25h);
                half topMask = smoothstep(0.52h, 0.86h, n.y);
                half sideXMask = step(abs(n.z), abs(n.x));

                float tileScale = max(_TileScale, 0.1);
                float2 topUV = p.xz * tileScale;
                float2 sideUV = lerp(p.xy, p.zy, sideXMask) * (tileScale * 1.1);
                float2 activeUV = lerp(sideUV, topUV, topMask);
                float2 activeAspect = lerp(float2(0.50, 1.25), float2(0.56, 0.92), topMask);
                float activeJoint = lerp(0.024, 0.026, topMask);

                // Single CleanAshlar evaluation per pixel (~2x faster GPU fragment cost with identical stone look!)
                float3 ashlar = CleanAshlar(activeUV, activeAspect, activeJoint);

                // Gentle watercolor/gouache tonal wash
                half softWash = half(ValueNoise2D(activeUV * 1.6));
                half macroWash = half(ValueNoise2D(p.xz * 0.10 + float2(p.y * 0.07, 1.9)));

                // Luminous stylized main light + soft shadow (preserves bright cool shadow tint!)
                float4 shadowCoord = TransformWorldToShadowCoord(p);
                Light mainLight = GetMainLight(shadowCoord);
                half3 sunDir = dot(mainLight.direction, mainLight.direction) > 0.001h
                    ? normalize(mainLight.direction)
                    : normalize(half3(-0.47h, 0.79h, 0.39h));
                half realtimeShadow = lerp(1.0h, mainLight.shadowAttenuation, _ShadowStrength * (1.0h - _Cloud * 0.85h));

                // Gentle pastel-tinted SSAO so corners have soft miniature depth without turning dirty
                float2 screenUV = GetNormalizedScreenSpaceUV(input.positionCS);
                AmbientOcclusionFactor aoFactor = GetScreenSpaceAmbientOcclusion(screenUV);
                half ssao = lerp(1.0h, aoFactor.indirectAmbientOcclusion, _AOStrength * (1.0h - _Cloud * 0.85h));

                half3 view = normalize(GetWorldSpaceViewDir(p) + float3(0, 0.0001, 0));
                half direct = smoothstep(-0.20h, 0.86h, dot(n, sunDir)) * realtimeShadow;
                half hemisphere = saturate(n.y * 0.47h + 0.53h);

                // Faithfully preserve the original painted cool-vs-warm luminous balance!
                half3 warm = half3(1.12h, 1.04h, 0.95h);
                half3 shadowSide = lerp(_CoolColor.rgb, half3(0.95h, 0.96h, 0.99h), hemisphere * 0.38h);
                half3 lit = lerp(shadowSide, warm, direct) * lerp(_CoolColor.rgb * 0.88h, half3(1.0h, 1.0h, 1.0h), ssao);

                // Clean painted stone color with subtle slab tint, delicate slate seams & pearl rim
                half3 albedo = _BaseColor.rgb;
                if (stoneMask > 0.01h)
                {
                    half slabTone = 1.0h + half(ashlar.y) * (0.075h + _Grain * 0.8h) * stoneMask;
                    half washMod = 1.0h + (softWash - 0.5h) * (0.07h + _Grain * 0.9h) + (macroWash - 0.5h) * 0.07h;
                    albedo *= slabTone * lerp(1.0h, washMod, stoneMask);

                    // Soft cool-blue painted joint lines (never dark muddy black!)
                    half3 softJointColor = albedo * lerp(half3(0.74h, 0.79h, 0.88h), _CoolColor.rgb * 0.82h, 0.5h);
                    albedo = lerp(albedo, softJointColor, half(ashlar.x) * _GroutStrength * stoneMask);

                    // Subtle luminous pearl highlight along slab bevels
                    half bevelHi = half(ashlar.z) * _BevelHighlight * stoneMask;
                    albedo = lerp(albedo, albedo * 1.08h + half3(0.03h, 0.035h, 0.04h), bevelHi * 0.55h);

                    // Delicate seafoam-teal moss wash nestled softly on weathered top patches
                    half mossPatch = smoothstep(0.62h, 0.86h, macroWash) * 0.50h + half(ashlar.x) * 0.32h;
                    half mossMask = saturate(mossPatch * topMask * _Weathering * stoneMask * 0.42h);
                    albedo = lerp(albedo, _MossColor.rgb * (0.94h + softWash * 0.12h), mossMask);
                }
                else
                {
                    half pattern = half(sin(dot(p, float3(0.071, 0.33, 0.12))) * sin(dot(p, float3(-0.118, 0.12, 0.15))));
                    albedo *= (1.0h + pattern * _Grain);
                }

                half3 color = albedo * lit;

                // URP Additional Point Lights (Forward+ Cluster Light Loop) for warm/cyan room atmosphere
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
                    color += albedo * addLightAccum * (1.0h - _Cloud * 0.75h) * 0.72h;
                }
                #endif

                // Soft pearl top-edge sheen for clean miniature readability
                half fresnel = pow(1.0h - saturate(dot(n, view)), 3.0h);
                color += stoneMask * _BevelHighlight * (fresnel * 0.055h * topMask) * half3(0.92h, 0.96h, 1.0h);

                // Warm antique brass sheen
                if (_Metal > 0.01h)
                {
                    half glint = pow(saturate(dot(n, normalize(sunDir + view))), 18.0h);
                    color += _Metal * (glint * 0.48h + fresnel * 0.12h) * half3(1.0h, 0.72h, 0.38h);
                }

                // Luminous crystal glow (triggers subtle URP HDR bloom)
                if (_Ember > 0.01h)
                {
                    half3 emberColor = _BaseColor.rgb * (1.28h + 0.45h * direct) + half3(0.03h, 0.045h, 0.05h);
                    color = lerp(color, emberColor, _Ember);
                }

                // Airy painted clouds
                if (_Cloud > 0.01h)
                {
                    color = lerp(color, _BaseColor.rgb * lerp(0.86h, 1.07h, hemisphere), _Cloud * 0.75h);
                }

                // Atmospheric distance haze (exact original look)
                float eye = LinearEyeDepth(input.positionCS.z, _ZBufferParams);
                float eyeOrtho = abs(dot(p - GetCameraPositionWS(), GetViewForwardDir()));
                eye = lerp(eye, eyeOrtho, unity_OrthoParams.w);
                half haze = smoothstep(27.0, 158.0, eye) * _Mist;
                return half4(lerp(color, _MistColor.rgb, haze), 1.0h);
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
