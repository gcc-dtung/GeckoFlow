// Shader đầu tắc kè (mesh gốc Gecko Out, có rig): atlas đổi màu T_GeckoHeadAtlas – pixel A = 1 giữ màu gốc (mắt, lưỡi…),
// pixel A = 0 là màu thân: tô _BaseColor theo độ đậm nhạt lưu trong R (0.5 = đúng màu, < 0.5 tối hơn, > 0.5 sáng hơn).
// Ánh sáng dùng chung GeckoToonLighting với thân để đầu và thân liền màu.
Shader "GeckoGo/GeckoHead"
{
    Properties
    {
        [MainColor] _BaseColor ("Base Color", Color) = (1, 0.3, 0.3, 1)
        [HideInInspector] _MysteryAmount ("Mystery Cover", Range(0, 1)) = 0
        [HideInInspector] _MysteryCellSize ("Mystery Cell Size", Float) = 1
        [MainTexture] [NoScaleOffset] _BaseMap ("Recolor Atlas", 2D) = "white" {}
        _StepPosition ("Shadow Step", Range(0, 1)) = 0.28
        _StepSoftness ("Shadow Step Softness", Range(0.01, 1)) = 0.48
        _ShadowDarken ("Shadow Darken", Range(0, 1)) = 0.24
        [HideInInspector] _ShadowTint ("Shadow Tint", Color) = (0, 0, 0, 0)
        [HideInInspector] _HighlightTint ("Highlight Tint", Color) = (0, 0, 0, 0)
        _ShadowSaturate ("Shadow Saturate", Range(1, 3)) = 1.24
        _EdgeDarken ("Edge Darken", Range(0, 1)) = 0.07
        _TopHighlight ("Top Highlight", Range(0, 1)) = 0.17
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Opaque"
            "RenderPipeline" = "UniversalPipeline"
            "Queue" = "Geometry"
        }

        Pass
        {
            Name "UniversalForward"
            Tags { "LightMode" = "UniversalForward" }

            Cull Back
            ZWrite On

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing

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
                half _EdgeDarken;
                half _TopHighlight;
            CBUFFER_END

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
                half4 atlas = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv);

                // Atlas nhập dạng sRGB: đưa R về giá trị đã lưu (≈ gamma 2.2) rồi nhân 2 ra độ đậm nhạt.
                half shade = pow(max(atlas.r, 0.0h), 0.4545h) * 2.0h;
                half3 baseCol = _BaseColor.rgb;
                half3 tinted = shade <= 1.0h
                    ? baseCol * shade
                    : lerp(baseCol, half3(1.0h, 1.0h, 1.0h), saturate((shade - 1.0h) * 0.7h));

                half3 albedo = atlas.a > 0.5h ? atlas.rgb : tinted;
                albedo = lerp(albedo, GeckoMysteryCover(input.positionWS, _MysteryCellSize), _MysteryAmount * step(atlas.a, 0.5h));
                half3 col = GeckoToonShade(albedo, normalize(input.normalWS), input.positionWS,
                    _StepPosition, _StepSoftness, _ShadowDarken, _ShadowSaturate, _EdgeDarken, _TopHighlight, _ShadowTint * step(atlas.a, 0.5h), _HighlightTint * step(atlas.a, 0.5h));
                return half4(col, 1.0h);
            }
            ENDHLSL
        }
    }
}
