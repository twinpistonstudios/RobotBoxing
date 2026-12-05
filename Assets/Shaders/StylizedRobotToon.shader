Shader "IronKnuckle/StylizedRobotToon"
{
    Properties
    {
        [Header(Base Settings)]
        _BaseMap ("Base Texture", 2D) = "white" {}
        _BaseColor ("Base Color", Color) = (0.58, 0.34, 0.22, 1)
        _ShadeTint ("Shadow Tint", Color) = (0.48, 0.48, 0.52, 1)
        _Steps ("Shading Steps", Range(1, 5)) = 4

        [Header(Triplanar and Original Overlay)]
        _UseTriplanar ("Use Triplanar Finish", Float) = 1.0
        _FinishTiling ("Finish Triplanar Tiling", Range(0.25, 12.0)) = 2.4
        _RustAmount ("Crevice Rust Amount", Range(0.0, 1.0)) = 0.12
        _OriginalMap ("Original Asset Albedo", 2D) = "white" {}
        _OriginalColor ("Original Asset Color", Color) = (1, 1, 1, 1)
        _OriginalBlend ("Original Asset Blend", Range(0.0, 1.0)) = 0.0

        [Header(Normal and Surface Mask Maps)]
        _BumpMap ("Normal Map", 2D) = "bump" {}
        _BumpScale ("Normal Strength", Range(0.0, 2.0)) = 1.35
        _MaskMap ("Surface Mask (R:AO G:Spec B:Emis A:Wear)", 2D) = "white" {}
        _AOStrength ("Crevice AO Strength", Range(0.0, 1.0)) = 0.85
        _EdgeWearBoost ("Edge Wear Highlight", Range(0.0, 1.0)) = 0.55

        [Header(Vertical Value Gradient)]
        _TopTint ("Vertical Top Tint", Color) = (1.06, 1.04, 1.02, 1)
        _BottomTint ("Vertical Bottom Tint", Color) = (0.74, 0.74, 0.78, 1)
        _GradStrength ("Vertical Gradient Strength", Range(0.0, 1.0)) = 0.25

        [Header(Stylized Specular and Rim)]
        _SpecColor ("Specular Color", Color) = (1.0, 0.92, 0.80, 1)
        _SpecSmoothness ("Specular Threshold", Range(0.45, 0.99)) = 0.82
        _MetallicSpec ("Specular Boost", Range(0.0, 2.5)) = 0.95
        _HorizonSheenColor ("Metal Horizon Reflection", Color) = (0.95, 0.56, 0.22, 1)
        _RimColor ("Rim Color", Color) = (1.0, 0.55, 0.18, 1)
        _RimSecondaryColor ("Warm Secondary Rim", Color) = (1.0, 0.36, 0.10, 1)
        _RimPower ("Rim Power", Range(0.5, 8.0)) = 2.8
        _RimIntensity ("Rim Intensity", Range(0.0, 2.0)) = 0.80

        [Header(Emission and Impact Flash)]
        [HDR] _EmissionColor ("Emission Color", Color) = (0, 0, 0, 1)
        [HDR] _PatternEmissionColor ("Pattern Emission Color", Color) = (0, 0, 0, 1)
        _HitFlash ("Hit Flash", Range(0, 1)) = 0.0

        [Header(Outline)]
        _OutlineColor ("Outline Color", Color) = (0.04, 0.025, 0.02, 1)
        _OutlineWidth ("Outline Width", Range(0.0, 0.04)) = 0.011
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "RenderType" = "Opaque"
            "Queue" = "Geometry"
        }

        // =====================================================================
        // PASS 1: INVERTED HULL OUTLINE (respects global _GlobalOutlineScale)
        // =====================================================================
        Pass
        {
            Name "Outline"
            Tags { "LightMode" = "SRPDefaultUnlit" }
            Cull Front

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 2.0

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            float _DisableOutline;

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                float4 _OriginalMap_ST;
                float4 _BumpMap_ST;
                float4 _MaskMap_ST;
                half4 _BaseColor;
                half4 _ShadeTint;
                float _Steps;
                float _UseTriplanar;
                float _FinishTiling;
                float _RustAmount;
                half4 _OriginalColor;
                float _OriginalBlend;
                float _BumpScale;
                float _AOStrength;
                float _EdgeWearBoost;
                half4 _TopTint;
                half4 _BottomTint;
                float _GradStrength;
                half4 _SpecColor;
                float _SpecSmoothness;
                float _MetallicSpec;
                half4 _HorizonSheenColor;
                half4 _RimColor;
                half4 _RimSecondaryColor;
                float _RimPower;
                float _RimIntensity;
                half4 _EmissionColor;
                half4 _PatternEmissionColor;
                float _HitFlash;
                half4 _OutlineColor;
                float _OutlineWidth;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
            };

            Varyings vert(Attributes input)
            {
                Varyings output;
                VertexPositionInputs vertexInput = GetVertexPositionInputs(input.positionOS.xyz);
                VertexNormalInputs normalInput = GetVertexNormalInputs(input.normalOS);

                // Default to 1 if _GlobalOutlineScale has not been explicitly set yet (note: Unity defaults unset floats to 0, so check <= 0.001? Wait: GraphicsSettingsManager sets it to 1, and in EditMode/uninitialized we use _OutlineWidth unless explicitly disabled by negative or flag! Let's use _OutlineDisabled global float: 0 = enabled, 1 = disabled!)
                float outlineEnabled = 1.0 - step(0.5, _DisableOutline);
                float dist = distance(_WorldSpaceCameraPos, vertexInput.positionWS);
                float width = _OutlineWidth * clamp(dist * 0.16, 0.65, 1.8) * outlineEnabled;
                float3 extrudedWS = vertexInput.positionWS + normalInput.normalWS * width;
                output.positionCS = TransformWorldToHClip(extrudedWS);
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                return _OutlineColor;
            }
            ENDHLSL
        }

        // =====================================================================
        // PASS 2: STYLIZED TOON + NORMAL MAP + HDR EMISSION FORWARD PASS
        // =====================================================================
        Pass
        {
            Name "UniversalForward"
            Tags { "LightMode" = "UniversalForward" }
            Cull Back

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0

            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile _ _SHADOWS_SOFT

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);
            TEXTURE2D(_OriginalMap);
            SAMPLER(sampler_OriginalMap);
            TEXTURE2D(_BumpMap);
            SAMPLER(sampler_BumpMap);
            TEXTURE2D(_MaskMap);
            SAMPLER(sampler_MaskMap);

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                float4 _OriginalMap_ST;
                float4 _BumpMap_ST;
                float4 _MaskMap_ST;
                half4 _BaseColor;
                half4 _ShadeTint;
                float _Steps;
                float _UseTriplanar;
                float _FinishTiling;
                float _RustAmount;
                half4 _OriginalColor;
                float _OriginalBlend;
                float _BumpScale;
                float _AOStrength;
                float _EdgeWearBoost;
                half4 _TopTint;
                half4 _BottomTint;
                float _GradStrength;
                half4 _SpecColor;
                float _SpecSmoothness;
                float _MetallicSpec;
                half4 _HorizonSheenColor;
                half4 _RimColor;
                half4 _RimSecondaryColor;
                float _RimPower;
                float _RimIntensity;
                half4 _EmissionColor;
                half4 _PatternEmissionColor;
                float _HitFlash;
                half4 _OutlineColor;
                float _OutlineWidth;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float4 tangentOS  : TANGENT;
                float2 uv         : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS  : SV_POSITION;
                float3 positionWS  : TEXCOORD0;
                float3 normalWS    : TEXCOORD1;
                float4 tangentWS   : TEXCOORD2;
                float2 uv          : TEXCOORD3;
                float3 positionOS  : TEXCOORD4;
                float3 normalOS    : TEXCOORD5;
            };

            Varyings vert(Attributes input)
            {
                Varyings output;
                VertexPositionInputs vertexInput = GetVertexPositionInputs(input.positionOS.xyz);
                VertexNormalInputs normalInput = GetVertexNormalInputs(input.normalOS, input.tangentOS);
                output.positionCS = vertexInput.positionCS;
                output.positionWS = vertexInput.positionWS;
                output.normalWS = normalInput.normalWS;
                real sign = input.tangentOS.w * GetOddNegativeScale();
                output.tangentWS = float4(normalInput.tangentWS, sign);
                output.uv = TRANSFORM_TEX(input.uv, _OriginalMap);
                output.positionOS = input.positionOS.xyz;
                output.normalOS = input.normalOS;
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                half4 tex;
                half4 mask;
                float3 N;

                if (_UseTriplanar > 0.5)
                {
                    float3 absN = abs(normalize(input.normalOS));
                    float3 triW = pow(absN, 6.0);
                    triW /= max(triW.x + triW.y + triW.z, 1e-4);

                    float2 uvX = input.positionOS.zy * _FinishTiling;
                    float2 uvY = input.positionOS.xz * _FinishTiling;
                    float2 uvZ = input.positionOS.xy * _FinishTiling;

                    tex = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uvX) * triW.x
                        + SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uvY) * triW.y
                        + SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uvZ) * triW.z;

                    mask = SAMPLE_TEXTURE2D(_MaskMap, sampler_MaskMap, uvX) * triW.x
                         + SAMPLE_TEXTURE2D(_MaskMap, sampler_MaskMap, uvY) * triW.y
                         + SAMPLE_TEXTURE2D(_MaskMap, sampler_MaskMap, uvZ) * triW.z;

                    half3 nX = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, uvX), _BumpScale);
                    half3 nY = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, uvY), _BumpScale);
                    half3 nZ = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, uvZ), _BumpScale);
                    float3 objN = normalize(input.normalOS + float3(nY.x + nZ.x, nX.y + nZ.y, nX.x + nY.y) * 0.65);
                    N = normalize(TransformObjectToWorldNormal(objN));
                }
                else
                {
                    float2 baseUV = input.uv * _BaseMap_ST.xy + _BaseMap_ST.zw;
                    tex = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, baseUV);
                    mask = SAMPLE_TEXTURE2D(_MaskMap, sampler_MaskMap, baseUV);
                    half4 packedNormal = SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, baseUV);
                    half3 normalTS = UnpackNormalScale(packedNormal, _BumpScale);
                    float3 geomN = normalize(input.normalWS);
                    float3 T = normalize(input.tangentWS.xyz);
                    float3 B = cross(geomN, T) * input.tangentWS.w;
                    N = normalize(TransformTangentToWorld(normalTS, half3x3(T, B, geomN)));
                }

                half4 origTex = SAMPLE_TEXTURE2D(_OriginalMap, sampler_OriginalMap, input.uv);
                half3 origCol = origTex.rgb * _OriginalColor.rgb;
                half3 paintTint = lerp(_BaseColor.rgb, origCol, saturate(_OriginalBlend));
                half3 albedo = tex.rgb * paintTint;

                half ao = lerp(1.0, mask.r, _AOStrength);
                half specMask = mask.g;
                half emisMask = mask.b;
                half wear = mask.a;

                // Subtle controllable crevice oxidation so painted surfaces never turn muddy brown
                half rustWeight = saturate((1.0 - mask.r) * 1.15);
                half3 rustColor = half3(0.30, 0.14, 0.06);
                albedo = lerp(albedo, lerp(albedo * 0.65, rustColor, 0.55), rustWeight * _RustAmount);

                // Subtle hammered scrap-metal micro-grit
                float grit = frac(sin(dot(floor(input.positionWS * 64.0), float3(12.9898, 78.233, 37.719))) * 43758.5453);
                albedo *= lerp(0.96, 1.04, grit * (1.0 - specMask * 0.55));

                half3 vGrad = lerp(_BottomTint.rgb, _TopTint.rgb, saturate(input.positionOS.y * 0.85 + 0.55));
                albedo *= lerp(half3(1.0, 1.0, 1.0), vGrad, _GradStrength) * ao;

                float3 V = normalize(GetWorldSpaceViewDir(input.positionWS));

                float4 shadowCoord = TransformWorldToShadowCoord(input.positionWS);
                Light mainLight = GetMainLight(shadowCoord);

                // Half-Lambert anti-aliased gritty forged-metal cel ramp
                float ndotl = dot(N, mainLight.direction) * 0.5 + 0.5;
                ndotl *= lerp(0.54, 1.0, mainLight.shadowAttenuation);

                float stepsSafe = max(_Steps, 3.0);
                float scaled = ndotl * stepsSafe;
                float bandIdx = floor(scaled);
                float edgeAA = smoothstep(0.88, 1.0, frac(scaled));
                float band = saturate((bandIdx + edgeAA) / (stepsSafe - 1.0));

                // Exposed bare-steel gleam along hammered battle scratches & edges
                half3 bareSteel = half3(0.76, 0.73, 0.68);
                albedo = lerp(albedo, bareSteel, saturate(wear * _EdgeWearBoost * 0.48)) + wear * (_EdgeWearBoost * 0.16) * max(band, 0.35);

                half3 shaded = albedo * _ShadeTint.rgb;
                half3 litColor = lerp(shaded, albedo, band) * mainLight.color;

                // Dual-tier metallic specular suppressed in oxidized rust areas + hot desert horizon sheen
                float3 H = normalize(mainLight.direction + V);
                float ndoth = saturate(dot(N, H));
                float metalGloss = saturate(specMask * (1.0 - rustWeight * 0.55));
                float specBand = smoothstep(_SpecSmoothness, _SpecSmoothness + 0.035, ndoth) * band;
                float softSheen = smoothstep(_SpecSmoothness - 0.22, _SpecSmoothness - 0.05, ndoth) * band * 0.28;
                float reflY = reflect(-V, N).y;
                float horizonSheen = smoothstep(-0.08, 0.14, reflY) * (1.0 - smoothstep(0.18, 0.42, reflY)) * metalGloss * 0.34 * saturate(_MetallicSpec * 0.85);
                half3 spec = (specBand + softSheen) * _SpecColor.rgb * _MetallicSpec * metalGloss + horizonSheen * _HorizonSheenColor.rgb;

                // Warm wasteland rim lighting
                float rimFactor = 1.0 - saturate(dot(N, V));
                float rim = pow(rimFactor, _RimPower) * max(band, 0.32);
                float warmRimMask = saturate(dot(N, normalize(float3(0.65, -0.20, 0.72))) * 0.5 + 0.5);
                float warmRim = pow(rimFactor, _RimPower + 0.6) * warmRimMask * 0.68;
                half3 rimCol = (rim * _RimColor.rgb + warmRim * _RimSecondaryColor.rgb) * _RimIntensity;

                // Trilight ambient fill + furnace emission
                half hemi = saturate(N.y * 0.5 + 0.5);
                half3 studioFill = lerp(_BottomTint.rgb * 0.16, _TopTint.rgb * 0.24, hemi) * albedo;
                half3 ambient = SampleSH(N) * albedo * 0.32 + studioFill;
                half3 patternGlow = _PatternEmissionColor.rgb * emisMask;

                half3 finalRgb = litColor + spec + rimCol + ambient + _EmissionColor.rgb + patternGlow;
                finalRgb = lerp(finalRgb, half3(1.0, 0.94, 0.80), saturate(_HitFlash));

                return half4(finalRgb, 1.0);
            }
            ENDHLSL
        }

        // =====================================================================
        // PASS 3: SHADOW CASTER
        // =====================================================================
        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On
            ZTest LEqual
            ColorMask 0
            Cull Back

            HLSLPROGRAM
            #pragma vertex ShadowPassVertex
            #pragma fragment ShadowPassFragment
            #pragma target 2.0

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            float3 _LightDirection;

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
            };

            Varyings ShadowPassVertex(Attributes input)
            {
                Varyings output;
                float3 posWS = TransformObjectToWorld(input.positionOS.xyz);
                float3 normWS = TransformObjectToWorldNormal(input.normalOS);
                output.positionCS = TransformWorldToHClip(ApplyShadowBias(posWS, normWS, _LightDirection));
                return output;
            }

            half4 ShadowPassFragment(Varyings input) : SV_Target
            {
                return 0;
            }
            ENDHLSL
        }
    }
    FallBack "Universal Render Pipeline/Lit"
}
