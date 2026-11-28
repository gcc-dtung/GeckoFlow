// Shader da tắc kè theo bản gốc Gecko Out: mặt nạ đốm gốc (T_GeckoPattern, kênh R: 0 = da, 0..0.75 = đốm có viền tối +
// điểm sáng, 1 = bụng). Màu da từ _BaseColor (MaterialPropertyBlock) và tùy chọn nhân màu đỉnh (_UseVertexColor)
// cho tắc kè dính nối đuôi nhiều đoạn, màu đốm suy ra từ màu da (tối hơn ở viền, sáng hơn ở giữa).
// Ánh sáng kiểu toon mềm như shader gốc (_StepPosition): phần khuất tối đậm màu, không ngả xám.
// Không có texture (chân, mũi tên) thì chỉ tô màu da.
Shader "GeckoGo/GeckoSkin"
{
    Properties
    {
        [MainColor] _BaseColor ("Base Color", Color) = (1, 1, 1, 1)
        [MainTexture] _BaseMap ("Pattern (R)", 2D) = "black" {}
        [Toggle] _UseVertexColor ("Use Vertex Color", Float) = 0
        _SpotDark ("Spot Rim Darken", Range(0, 1)) = 0.2
        _SpotLight ("Spot Center Lighten", Range(0, 1)) = 0.2
        _BellyDarken ("Belly Darken", Range(0, 1)) = 0.06
        _StepPosition ("Shadow Step", Range(0, 1)) = 0.35
        _StepSoftness ("Shadow Step Softness", Range(0.01, 1)) = 0.45
        _ShadowDarken ("Shadow Darken", Range(0, 1)) = 0.35
        _ShadowSaturate ("Shadow Saturate", Range(1, 3)) = 1.5
        _EdgeDarken ("Edge Darken", Range(0, 1)) = 0.12
        _TopHighlight ("Top Highlight", Range(0, 1)) = 0.05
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

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4 _BaseColor;
                half _UseVertexColor;
                half _SpotDark;
                half _SpotLight;
                half _BellyDarken;
                half _StepPosition;
                half _StepSoftness;
                half _ShadowDarken;
                half _ShadowSaturate;
                half _EdgeDarken;
                half _TopHighlight;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
                half4 color : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                half3 normalWS : TEXCOORD1;
                float3 positionWS : TEXCOORD2;
                half4 color : COLOR;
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
                output.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                output.color = input.color;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                half r = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv).r;
                half3 vertexMul = lerp(half3(1.0h, 1.0h, 1.0h), input.color.rgb, saturate(_UseVertexColor));
                half3 baseCol = _BaseColor.rgb * vertexMul;

                // Vùng đốm (0 < r ≤ 0.75): viền tối → giữa sáng hơn màu da; vùng bụng (r ≈ 1) hơi tối.
                half spotMask = smoothstep(0.03h, 0.1h, r) * (1.0h - smoothstep(0.85h, 0.95h, r));
                half g = saturate(r / 0.75h);
                half3 spotDark = baseCol * (1.0h - _SpotDark);
                half3 spotLight = lerp(baseCol, half3(1.0h, 1.0h, 1.0h), _SpotLight);
                half3 spotCol = lerp(spotDark, spotLight, smoothstep(0.25h, 0.6h, g));
                spotCol = lerp(spotCol, lerp(spotLight, half3(1.0h, 1.0h, 1.0h), 0.25h), smoothstep(0.8h, 1.0h, g));
                half belly = smoothstep(0.85h, 0.95h, r);

                half3 albedo = lerp(baseCol, spotCol, spotMask);
                albedo = lerp(albedo, baseCol * (1.0h - _BellyDarken), belly);

                half3 col = GeckoToonShade(albedo, normalize(input.normalWS), input.positionWS,
                    _StepPosition, _StepSoftness, _ShadowDarken, _ShadowSaturate, _EdgeDarken, _TopHighlight);
                return half4(col, 1.0h);
            }
            ENDHLSL
        }
    }
}
