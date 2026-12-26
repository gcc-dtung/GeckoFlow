// Shader đầu tắc kè (mesh gốc Gecko Out, có rig): atlas đổi màu T_GeckoHeadAtlas – pixel A = 1 giữ màu gốc (mắt, lưỡi…),
// pixel A = 0 là màu thân: tô _BaseColor theo độ đậm nhạt lưu trong R (0.5 = đúng màu, < 0.5 tối hơn, > 0.5 sáng hơn).
// Ánh sáng dùng chung GeckoToonLighting với thân để đầu và thân liền màu.
Shader "SnackyGo/GeckoHead"
{
    Properties
    {
        [MainColor] _BaseColor ("Base Color", Color) = (1, 0.3, 0.3, 1)
        [HideInInspector] _MysteryAmount ("Mystery Cover", Range(0, 1)) = 0
        [HideInInspector] _MysteryCellSize ("Mystery Cell Size", Float) = 1
        [NoScaleOffset] _MysteryTex ("Mystery Question Mark", 2D) = "black" {}
        [MainTexture] [NoScaleOffset] _BaseMap ("Recolor Atlas", 2D) = "white" {}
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
        [HideInInspector] _SelectOutline ("Select Outline Width", Float) = 0
        _SelectOutlineColor ("Select Outline Color", Color) = (1, 1, 1, 1)
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Opaque"
            "RenderPipeline" = "UniversalPipeline"
            "Queue" = "Geometry+2"
        }

        // Khai báo dùng chung cho mọi pass (CBUFFER giống nhau để tương thích SRP Batcher).
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
        #include "GeckoToonLighting.hlsl"
        #include "GeckoMystery.hlsl"

        TEXTURE2D(_BaseMap);
        SAMPLER(sampler_BaseMap);

        CBUFFER_START(UnityPerMaterial)
            half4 _BaseColor;
            half _MysteryAmount;
            float _MysteryCellSize;
            half _StepPosition;
            half _StepSoftness;
            half _ShadowDarken;
            half4 _ShadowTint;
            half4 _HighlightTint;
            half _ShadowSaturate;
            half _ColorSaturation;
            half _WhiteCap;
            half _EdgeDarken;
            half _TopHighlight;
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
            // Đánh dấu bit 128 vùng thân / đầu để pass viền không vẽ đè vào trong (chỉ viền hình bóng ngoài).
            Stencil { Ref 128 WriteMask 128 Comp Always Pass Replace }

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
                float3 positionOS : TEXCOORD3;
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
                output.positionOS = input.positionOS.xyz;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                half4 atlas = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv);

                // Atlas nhập dạng sRGB: đưa R về giá trị đã lưu (≈ gamma 2.2) rồi nhân 2 ra độ đậm nhạt.
                half shade = pow(max(atlas.r, 0.0h), 0.4545h) * 2.0h;
                half3 baseCol = _BaseColor.rgb;
                baseCol = SnackyNearWhite(baseCol, _WhiteCap);
                half3 tinted = shade <= 1.0h
                    ? baseCol * shade
                    : lerp(baseCol, half3(1.0h, 1.0h, 1.0h), saturate((shade - 1.0h) * 0.7h));

                half3 albedo = atlas.a > 0.5h ? atlas.rgb : tinted;
                albedo = lerp(albedo, GeckoMysteryCoverObject(input.positionOS, _MysteryCellSize), _MysteryAmount * step(atlas.a, 0.5h));
                half3 col = GeckoToonShade(albedo, normalize(input.normalWS), input.positionWS,
                    _StepPosition, _StepSoftness, _ShadowDarken, _ShadowSaturate, _EdgeDarken, _TopHighlight, _ShadowTint * step(atlas.a, 0.5h), _HighlightTint * step(atlas.a, 0.5h));
                col = SnackyMuteColor(col, _ColorSaturation);
                return half4(col, 1.0h);
            }
            ENDHLSL
        }

        Pass
        {
            Name "SelectOutline"
            Tags { "LightMode" = "SRPDefaultUnlit" }

            Cull Front
            // Không ghi depth: phần tắc kè vẽ sau vẫn phủ lên viền thừa của phần vẽ trước; queue Geometry+1 để sàn vẽ trước.
            ZWrite Off
            Stencil { Ref 128 ReadMask 128 Comp NotEqual }

            HLSLPROGRAM
            #pragma vertex HeadOutlineVert
            #pragma fragment HeadOutlineFrag
            #pragma multi_compile_instancing

            struct HeadOutlineAttributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct HeadOutlineVaryings
            {
                float4 positionHCS : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            HeadOutlineVaryings HeadOutlineVert(HeadOutlineAttributes input)
            {
                HeadOutlineVaryings output;
                UNITY_SETUP_INSTANCE_ID(input);
                // Atlas A > 0.5 là mắt / lưỡi / khoang trong miệng: không đẩy viền để khi há miệng không lộ vệt trắng trong miệng.
                half atlasA = SAMPLE_TEXTURE2D_LOD(_BaseMap, sampler_BaseMap, input.uv, 0).a;
                float skinMask = step(atlasA, 0.5h);
                float3 normalWS = normalize(TransformObjectToWorldNormal(input.normalOS));
                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz) + normalWS * (_SelectOutline * skinMask);
                output.positionHCS = _SelectOutline > 0.0 ? TransformWorldToHClip(positionWS) : float4(2.0, 2.0, 2.0, 1.0);
                output.uv = input.uv;
                return output;
            }

            half4 HeadOutlineFrag(HeadOutlineVaryings input) : SV_Target
            {
                half atlasA = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv).a;
                clip(0.5h - atlasA);
                return _SelectOutlineColor;
            }
            ENDHLSL
        }
    }
}
