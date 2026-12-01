Shader "Timeworn/Cloud Sea Skybox"
{
    Properties
    {
        [Header(Sky Gradient)]
        _ZenithColor("Zenith Color", Color) = (0.39, 0.55, 0.76, 1)
        _MidSkyColor("Mid Sky Color", Color) = (0.59, 0.74, 0.89, 1)
        _HorizonColor("Horizon Mist Color", Color) = (0.76, 0.84, 0.93, 1)
        _GroundColor("Lower Cloud Sea Color", Color) = (0.58, 0.68, 0.82, 1)
        _HorizonSharpness("Horizon Band Softness", Range(0.5, 6.0)) = 2.4

        [Header(Sun and Warm Glow)]
        _SunColor("Sun Disc Color", Color) = (1.0, 0.95, 0.82, 1)
        _SunGlowColor("Warm Horizon Glow", Color) = (0.98, 0.86, 0.72, 1)
        _SunSize("Sun Disc Radius", Range(0.01, 0.12)) = 0.042
        _SunGlowStrength("Sun Halo Strength", Range(0, 1)) = 0.55

        [Header(Painterly Drifting Clouds)]
        _CloudColor("Cloud Lit Color", Color) = (0.98, 0.96, 0.92, 1)
        _CloudShadowColor("Cloud Shadow Tint", Color) = (0.68, 0.77, 0.89, 1)
        _CloudOpacity("Cloud Softness / Opacity", Range(0, 1)) = 0.42
        _CloudScale("Cloud Scale", Range(0.5, 4.0)) = 1.65
        _CloudSpeed("Cloud Drift Speed", Range(0, 0.05)) = 0.006

        [Header(Faint High Altitude Stars)]
        _StarIntensity("Subtle Zenith Stars", Range(0, 1)) = 0.22
    }

    SubShader
    {
        Tags
        {
            "Queue" = "Background"
            "RenderType" = "Background"
            "PreviewType" = "Skybox"
            "RenderPipeline" = "UniversalPipeline"
        }

        Cull Off
        ZWrite Off

        Pass
        {
            Name "TimewornSkybox"
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _ZenithColor;
                half4 _MidSkyColor;
                half4 _HorizonColor;
                half4 _GroundColor;
                half _HorizonSharpness;
                half4 _SunColor;
                half4 _SunGlowColor;
                half _SunSize;
                half _SunGlowStrength;
                half4 _CloudColor;
                half4 _CloudShadowColor;
                half _CloudOpacity;
                half _CloudScale;
                half _CloudSpeed;
                half _StarIntensity;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 viewDirWS  : TEXCOORD0;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            float Hash21(float2 p)
            {
                p = frac(p * float2(127.1, 311.7));
                p += dot(p, p + 34.53);
                return frac(p.x * p.y);
            }

            float Noise2D(float2 p)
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

            float FbmClouds(float2 p)
            {
                float v = 0.0;
                float amp = 0.55;
                v += Noise2D(p) * amp; p = p * 2.02 + float2(13.4, 7.1); amp *= 0.5;
                v += Noise2D(p) * amp; p = p * 2.06 + float2(5.7, 19.3); amp *= 0.5;
                v += Noise2D(p) * amp;
                return v;
            }

            Varyings Vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.viewDirWS = input.positionOS.xyz;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

                float3 dir = normalize(input.viewDirWS);
                half y = half(dir.y);

                // --- 1. Dreamy 3-band sky + seamless lower cloud-sea abyss ---
                half upT = saturate(y);
                half midBlend = smoothstep(0.0h, 0.42h, upT);
                half zenithBlend = smoothstep(0.28h, 0.92h, upT);

                half3 upperSky = lerp(_HorizonColor.rgb, _MidSkyColor.rgb, midBlend);
                upperSky = lerp(upperSky, _ZenithColor.rgb, zenithBlend);

                half downT = saturate(-y);
                half3 lowerAbyss = lerp(_HorizonColor.rgb, _GroundColor.rgb, smoothstep(0.0h, 0.55h, downT));
                // Subtle soft bright band right along horizon so distant mist merges seamlessly
                half3 sky = y >= 0.0h ? upperSky : lowerAbyss;
                half horizonBand = exp(-abs(y) * _HorizonSharpness * 2.6h);
                sky = lerp(sky, _HorizonColor.rgb, horizonBand * 0.45h);

                // --- 2. Stylized Sun Disc + Warm Champagne Atmospheric Halo ---
                float3 sunDir = dot(_MainLightPosition.xyz, _MainLightPosition.xyz) > 0.001
                    ? normalize(_MainLightPosition.xyz)
                    : normalize(float3(-0.47, 0.79, 0.39));

                half sunDot = half(saturate(dot(dir, sunDir)));
                // Warm scatter near sun & along sun-facing horizon
                half wideGlow = pow(sunDot, 5.0h) * _SunGlowStrength * 0.42h;
                half horizonWarm = pow(sunDot, 2.5h) * horizonBand * _SunGlowStrength * 0.50h;
                sky = lerp(sky, _SunGlowColor.rgb, saturate(wideGlow + horizonWarm));

                // Painterly concentric halo + crisp soft-edged sun disc
                half sunAngle = half(acos(clamp(dot(dir, sunDir), -1.0, 1.0)));
                half sunHalo = smoothstep(_SunSize * 4.2h, _SunSize * 0.8h, sunAngle) * 0.24h * _SunGlowStrength;
                half sunDisc = smoothstep(_SunSize * 1.18h, _SunSize * 0.82h, sunAngle);
                sky += _SunGlowColor.rgb * sunHalo;
                sky = lerp(sky, _SunColor.rgb * 1.18h, sunDisc);

                // --- 3. Soft Painterly Drifting Cloud Bands (upper sky & lower cloud sea) ---
                if (_CloudOpacity > 0.005h)
                {
                    float2 skyUV = dir.xz / (abs(dir.y) + 0.26);
                    float drift = _Time.y * _CloudSpeed;
                    float2 uv1 = skyUV * _CloudScale * 0.55 + float2(drift, drift * 0.35);
                    float2 uv2 = skyUV * _CloudScale * 1.10 - float2(drift * 0.6, -drift * 0.25);

                    half c1 = half(FbmClouds(uv1));
                    half c2 = half(FbmClouds(uv2 + float2(4.2, 9.1)));
                    half cloudField = c1 * 0.68h + c2 * 0.32h;

                    // Upper soft wispy clouds (fade smoothly near horizon to avoid harsh UV stretching)
                    half upperMask = smoothstep(0.03h, 0.26h, y) * (1.0h - smoothstep(0.70h, 0.98h, y));
                    half upperShape = smoothstep(0.48h, 0.78h, cloudField) * upperMask;

                    // Lower billowy cloud-sea floor when looking down off skybridges
                    half lowerMask = smoothstep(0.02h, 0.28h, -y);
                    half lowerShape = smoothstep(0.42h, 0.74h, cloudField) * lowerMask;

                    half cloudLight = saturate(0.45h + 0.55h * sunDot + (c1 - 0.5h) * 0.5h);
                    half3 cCol = lerp(_CloudShadowColor.rgb, _CloudColor.rgb, cloudLight);
                    cCol = lerp(cCol, _SunGlowColor.rgb * 1.04h, pow(sunDot, 4.0h) * 0.35h);

                    sky = lerp(sky, cCol, saturate((upperShape * 0.85h + lowerShape * 0.45h) * _CloudOpacity));
                }

                // --- 4. Delicate Faint High-Altitude Starlight near Zenith ---
                if (_StarIntensity > 0.005h && y > 0.25h)
                {
                    float2 starGrid = floor((dir.xz / (dir.y + 0.5)) * 75.0);
                    float rnd = Hash21(starGrid);
                    half star = step(0.9945, rnd) * smoothstep(0.28h, 0.82h, y);
                    half twinkle = 0.72h + 0.28h * half(sin(_Time.y * 1.4 + rnd * 40.0));
                    sky += half3(0.95h, 0.97h, 1.0h) * star * twinkle * _StarIntensity * 0.65h;
                }

                return half4(sky, 1.0h);
            }
            ENDHLSL
        }
    }
}
