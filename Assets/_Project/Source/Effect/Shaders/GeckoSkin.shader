// Shader da tắc kè theo bản gốc Gecko Out: mặt nạ đốm gốc (T_GeckoPattern, kênh R: 0 = da, 0..0.75 = đốm có viền tối +
// điểm sáng, 1 = bụng). Màu da từ _BaseColor (MaterialPropertyBlock) và tùy chọn nhân màu đỉnh (_UseVertexColor)
// cho tắc kè dính nối đuôi nhiều đoạn, màu đốm suy ra từ màu da (tối hơn ở viền, sáng hơn ở giữa).
// Ánh sáng kiểu toon mềm như shader gốc (_StepPosition): phần khuất tối đậm màu, không ngả xám.
// Không có texture (chân, mũi tên) thì chỉ tô màu da.
Shader "SnackyGo/GeckoSkin"
{
    Properties
    {
        [MainColor] _BaseColor ("Base Color", Color) = (1, 1, 1, 1)
        [MainTexture] _BaseMap ("Pattern (R)", 2D) = "black" {}
        [Toggle] _UseVertexColor ("Use Vertex Color", Float) = 0
        [HideInInspector] _MysteryAmount ("Mystery Cover", Range(0, 1)) = 0
        [HideInInspector] _MysteryCellSize ("Mystery Cell Size", Float) = 1
        [NoScaleOffset] _MysteryTex ("Mystery Question Mark", 2D) = "black" {}
        [HideInInspector] _NestedColor ("Nested Color", Color) = (0, 0, 0, 0)
        [HideInInspector] _NestedColor2 ("Nested Color 2", Color) = (0, 0, 0, 0)
        [HideInInspector] _Reveal ("Reveal", Range(0, 1)) = 1
        _SpotDark ("Spot Rim Darken", Range(0, 1)) = 0.2
        _SpotLight ("Spot Center Lighten", Range(0, 1)) = 0.2
        _BellyDarken ("Belly Darken", Range(0, 1)) = 0.06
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
            "Queue" = "Geometry+1"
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
            float4 _BaseMap_ST;
            half4 _BaseColor;
            half _UseVertexColor;
            half _MysteryAmount;
            float _MysteryCellSize;
            half4 _NestedColor;
            half4 _NestedColor2;
            half _Reveal;
            half _SpotDark;
            half _SpotLight;
            half _BellyDarken;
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
                float3 arc : TEXCOORD1;
                half4 color : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                half3 normalWS : TEXCOORD1;
                float3 positionWS : TEXCOORD2;
                float3 arc : TEXCOORD3;
                float across : TEXCOORD4;
                half4 color : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            // 0,25 trên vòng UV là đỉnh lưng. Thu hai đầu để dải kết thúc bằng cung tròn.
            float DorsalDistance(float around, float along, float stripLength)
            {
                // Thân ngắn (2 ô): mở rộng dải màu lồng cả chiều dài lẫn bề ngang để tạo mảng lớn bao quanh con số trên lưng.
                float shortFactor = saturate((1.4 - stripLength) / 0.4);
                float headMargin = lerp(min(0.28, stripLength * 0.3), min(0.14, stripLength * 0.14), shortFactor);
                float tailMargin = lerp(min(0.33, stripLength * 0.3), min(0.14, stripLength * 0.14), shortFactor);
                float capLength = max(tailMargin, 0.12);
                float end = max(headMargin - along, along - (stripLength - tailMargin));
                float width = abs(sin((around - 0.25) * 6.283185)) / lerp(1.0, 1.38, shortFactor);
                width += step(0.25, abs(around - 0.25));
                return stripLength < 0.2 ? 2.0 : length(float2(width, max(0.0, end) / capLength));
            }

            // Tắc kè ≥ 3 màu: dải nhỏ của lớp sau nữa nằm trong dải lưng, ở phía đuôi (từ ~78% chiều dài, tối thiểu dài 0,4 ô, tới gần mép đuôi dải),
            // hẹp hơn dải lưng – theo video Gecko Out (dải xanh có đốm hồng ở đuôi).
            float InnerDorsalDistance(float around, float along, float stripLength)
            {
                float tailMargin = min(0.33, stripLength * 0.3) + 0.06;
                float start = max(0.3, min(stripLength * 0.78, stripLength - tailMargin - 0.4));
                float capLength = max(min(0.3, (stripLength - tailMargin - start) * 0.5), 0.08);
                float end = max(start - along, along - (stripLength - tailMargin));
                float width = abs(sin((around - 0.25) * 6.283185));
                width += step(0.25, abs(around - 0.25));
                return stripLength < 0.9 ? 2.0 : length(float2(width * 1.3, max(0.0, end) / capLength));
            }

            Varyings Vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);
                float strip = DorsalDistance(input.uv.x, input.arc.y, input.arc.z);
                float3 positionOS = input.positionOS.xyz;
                positionOS.y += _NestedColor.a * 0.009 * saturate(1.0 - strip * 1.65);
                VertexPositionInputs pos = GetVertexPositionInputs(positionOS);
                output.positionHCS = pos.positionCS;
                output.positionWS = pos.positionWS;
                output.normalWS = half3(TransformObjectToWorldNormal(input.normalOS));
                output.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                output.arc = input.arc;
                output.across = input.uv.x;
                output.color = input.color;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                half r = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv).r;
                half3 vertexMul = lerp(half3(1.0h, 1.0h, 1.0h), input.color.rgb, saturate(_UseVertexColor));
                half3 baseCol = _BaseColor.rgb * vertexMul;
                float strip = DorsalDistance(input.across, input.arc.y, input.arc.z);
                float aa = max(fwidth(strip), 0.018);
                half dorsal = (1.0 - smoothstep(0.56 - aa, 0.56 + aa, strip)) * _NestedColor.a;
                baseCol = lerp(baseCol, _NestedColor.rgb, dorsal);
                float strip2 = InnerDorsalDistance(input.across, input.arc.y, input.arc.z);
                float aa2 = max(fwidth(strip2), 0.018);
                half dorsal2 = (1.0 - smoothstep(0.56 - aa2, 0.56 + aa2, strip2)) * _NestedColor2.a * _NestedColor.a;
                baseCol = lerp(baseCol, _NestedColor2.rgb, dorsal2);
                baseCol = SnackyNearWhite(baseCol, _WhiteCap);
                float lateral = sin((input.across - 0.25) * 6.283185);
                float revealEdge = input.arc.x - (1.0 - _Reveal) - lateral * lateral * 0.055;
                if (_Reveal < 0.999h)
                    clip(revealEdge - 0.0001);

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
                albedo = lerp(albedo, GeckoMysteryCoverBody(input.across, input.arc.y), _MysteryAmount);

                half3 col = GeckoToonShade(albedo, normalize(input.normalWS), input.positionWS,
                    _StepPosition, _StepSoftness, _ShadowDarken, _ShadowSaturate, _EdgeDarken, _TopHighlight, _ShadowTint, _HighlightTint);
                col = SnackyMuteColor(col, _ColorSaturation);
                col += dorsal * 0.08h * (1.0h - saturate(strip / 0.56h));
                if (_Reveal < 0.999h)
                    col += half3(0.22h, 0.21h, 0.12h) * (1.0h - smoothstep(0.0h, 0.055h, revealEdge));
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
            #pragma vertex OutlineVert
            #pragma fragment OutlineFrag
            #pragma multi_compile_instancing
            #include "GeckoSelectOutline.hlsl"
            ENDHLSL
        }
    }
}
