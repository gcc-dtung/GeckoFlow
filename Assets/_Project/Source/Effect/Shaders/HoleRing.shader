// Shader vòng lỗ (M_HoleRing): dùng chung hệ chiếu sáng và độ bão hòa với da / đầu tắc kè (GeckoToonLighting.hlsl)
// để màu lỗ khớp đồng nhất với màu rắn và tranh, đồng thời giữ 8 vệt sáng cong xoay quanh vòng lỗ.
Shader "SnackyGo/HoleRing"
{
    Properties
    {
        [MainColor] _BaseColor ("Base Color", Color) = (1, 1, 1, 1)
        _RingBands ("Ring Bands", Range(0, 1)) = 1
        _RingSpinSpeed ("Ring Spin Speed", Float) = 0.14
        _StepPosition ("Shadow Step", Range(0, 1)) = 0.28
        _StepSoftness ("Shadow Step Softness", Range(0.01, 1)) = 0.48
        _ShadowDarken ("Shadow Darken", Range(0, 1)) = 0.24
        [HideInInspector] _ShadowTint ("Shadow Tint", Color) = (0, 0, 0, 0)
        [HideInInspector] _HighlightTint ("Highlight Tint", Color) = (0, 0, 0, 0)
        _ShadowSaturate ("Shadow Saturate", Range(1, 3)) = 1.24
        _WhiteCap ("White Snake Brightness", Range(0.5, 1)) = 0.72
        _ColorSaturation ("Color Saturation (sRGB)", Range(0.5, 1.2)) = 0.87
        _EdgeDarken ("Edge Darken", Range(0, 1)) = 0.07
        _TopHighlight ("Top Highlight", Range(0, 1)) = 0.17
        [HideInInspector] _HintGlow ("Hint Glow", Range(0, 1)) = 0
        [HideInInspector] _HintGlowColor ("Hint Glow Color", Color) = (1, 1, 1, 1)
        [HideInInspector] _SelectOutline ("Select Outline Width", Float) = 0
        [HideInInspector] _SelectOutlineColor ("Select Outline Color", Color) = (1, 1, 1, 1)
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
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
        #include "GeckoToonLighting.hlsl"

        CBUFFER_START(UnityPerMaterial)
            half4 _BaseColor;
            half _RingBands;
            float _RingSpinSpeed;
            half _StepPosition;
            half _StepSoftness;
            half _ShadowDarken;
            half4 _ShadowTint;
            half4 _HighlightTint;
            half _ShadowSaturate;
            half _WhiteCap;
            half _ColorSaturation;
            half _EdgeDarken;
            half _TopHighlight;
            half _HintGlow;
            half4 _HintGlowColor;
            half _SelectOutline;
            half4 _SelectOutlineColor;
        CBUFFER_END
        ENDHLSL

        Pass
        {
            Name "UniversalForward"
            Tags { "LightMode" = "UniversalForward" }

            Cull Back
            ZWrite On
            ZTest LEqual
            // Đánh dấu bit 64 vùng vòng lỗ để pass viền Stencil bám sát 100% mép ngoài, không bao giờ hở khe nền bên dưới.
            Stencil { Ref 64 WriteMask 64 Comp Always Pass Replace }

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                half3 normalWS : TEXCOORD1;
                float3 positionWS : TEXCOORD2;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);

                VertexPositionInputs pos = GetVertexPositionInputs(input.positionOS.xyz);
                output.positionHCS = pos.positionCS;
                output.positionWS = pos.positionWS;
                output.normalWS = half3(TransformObjectToWorldNormal(input.normalOS));
                output.uv = input.uv;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);

                half3 baseCol = SnackyNearWhite(_BaseColor.rgb, _WhiteCap);
                half3 albedo = baseCol;

                if (_RingBands > 0.001h)
                {
                    // Viền lỗ kiểu Gecko Out: 8 vệt sáng cong nhẹ chạy ngang thân vòng, quay chậm theo chiều kim đồng hồ.
                    float tubeTop = sin(input.uv.y * TWO_PI);
                    float stripePhase = (input.uv.x + _Time.y * _RingSpinSpeed) * 8.0 + 0.14 * tubeTop;
                    float stripeDist = abs(frac(stripePhase) - 0.5);
                    float stripeAA = max(fwidth(stripePhase), 0.02);
                    half stripe = 1.0h - (half)smoothstep(0.18 - stripeAA, 0.18 + stripeAA, stripeDist);
                    half stripeEdge = (half)(smoothstep(0.13, 0.18, stripeDist) * (1.0 - smoothstep(0.18, 0.25, stripeDist)));

                    // Vệt cùng tông màu vòng, sáng nhẹ (hoặc tối hơn với màu trắng / băng) để giữ đúng độ rực của rắn.
                    half minChannel = min(baseCol.r, min(baseCol.g, baseCol.b));
                    half3 stripeColor = lerp(saturate(baseCol * 1.18h + 0.05h), baseCol * 0.78h, (half)smoothstep(0.50h, 0.68h, minChannel));
                    albedo = lerp(baseCol, stripeColor, stripe * _RingBands);
                    albedo *= 1.0h - 0.08h * stripeEdge * _RingBands;
                }

                half3 col = GeckoToonShade(albedo, normalize(input.normalWS), input.positionWS,
                    _StepPosition, _StepSoftness, _ShadowDarken, _ShadowSaturate, _EdgeDarken, _TopHighlight, _ShadowTint, _HighlightTint);
                col = SnackyMuteColor(col, _ColorSaturation);
                if (_HintGlow > 0.001h)
                {
                    half3 glowTarget = lerp(col * 1.28h + 0.06h, _HintGlowColor.rgb, 0.38h);
                    col = lerp(col, glowTarget, saturate(_HintGlow) * 0.55h);
                }
                return half4(col, 1.0h);
            }
            ENDHLSL
        }

        Pass
        {
            Name "SelectOutline"
            Tags { "LightMode" = "SRPDefaultUnlit" }

            Cull Front
            ZWrite Off
            Stencil { Ref 64 ReadMask 64 Comp NotEqual }

            HLSLPROGRAM
            #pragma vertex HoleOutlineVert
            #pragma fragment HoleOutlineFrag
            #pragma multi_compile_instancing

            struct HoleOutlineAttributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct HoleOutlineVaryings
            {
                float4 positionHCS : SV_POSITION;
                float outerMask : TEXCOORD0;
            };

            HoleOutlineVaryings HoleOutlineVert(HoleOutlineAttributes input)
            {
                HoleOutlineVaryings output;
                UNITY_SETUP_INSTANCE_ID(input);
                // SM_HoleRing có tâm tiết diện tại r = 0.365: chỉ đẩy viền cho nửa ngoài (r >= 0.37) và clip bỏ nửa trong ở fragment.
                // Lưu ý: chỉ dồn về (2,2,2,1) theo uniform _SelectOutline (không theo mask từng đỉnh, tránh kéo tam giác ngang màn hình).
                float outerMask = step(0.37, length(input.positionOS.xz));
                float width = _SelectOutline * outerMask;
                float3 normalWS = normalize(TransformObjectToWorldNormal(input.normalOS));
                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz) + normalWS * width;
                output.positionHCS = _SelectOutline > 0.0 ? TransformWorldToHClip(positionWS) : float4(2.0, 2.0, 2.0, 1.0);
                output.outerMask = outerMask;
                return output;
            }

            half4 HoleOutlineFrag(HoleOutlineVaryings input) : SV_Target
            {
                clip(input.outerMask - 0.99);
                return _SelectOutlineColor;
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
            #pragma vertex ShadowVert
            #pragma fragment ShadowFrag
            #pragma multi_compile_instancing
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW

            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/CommonMaterial.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            float3 _LightDirection;
            float3 _LightPosition;

            struct ShadowAttributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct ShadowVaryings
            {
                float4 positionCS : SV_POSITION;
            };

            ShadowVaryings ShadowVert(ShadowAttributes input)
            {
                ShadowVaryings output;
                UNITY_SETUP_INSTANCE_ID(input);

                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                float3 normalWS = TransformObjectToWorldNormal(input.normalOS);

                #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                    float3 lightDirectionWS = normalize(_LightPosition - positionWS);
                #else
                    float3 lightDirectionWS = _LightDirection;
                #endif

                float4 positionCS = TransformWorldToHClip(ApplyShadowBias(positionWS, normalWS, lightDirectionWS));
                #if UNITY_REVERSED_Z
                    positionCS.z = min(positionCS.z, UNITY_NEAR_CLIP_VALUE);
                #else
                    positionCS.z = max(positionCS.z, UNITY_NEAR_CLIP_VALUE);
                #endif

                output.positionCS = positionCS;
                return output;
            }

            half4 ShadowFrag(ShadowVaryings input) : SV_TARGET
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
            ColorMask 0
            Cull Back

            HLSLPROGRAM
            #pragma vertex DepthVert
            #pragma fragment DepthFrag
            #pragma multi_compile_instancing

            struct DepthAttributes
            {
                float4 positionOS : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct DepthVaryings
            {
                float4 positionCS : SV_POSITION;
            };

            DepthVaryings DepthVert(DepthAttributes input)
            {
                DepthVaryings output;
                UNITY_SETUP_INSTANCE_ID(input);
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                return output;
            }

            half4 DepthFrag(DepthVaryings input) : SV_TARGET
            {
                return 0;
            }
            ENDHLSL
        }
    }
}
