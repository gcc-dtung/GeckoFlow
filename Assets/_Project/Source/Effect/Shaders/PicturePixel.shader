// Shader chuyên dụng cho khối pixel nhân vật chibi của phần tranh (URP 14).
// Mặt trên: hiệu ứng đệm nhựa bóng nhẹ, viền rãnh màu mềm giữa các ô pixel.
// Mặt trước (-Z): hai mắt tròn dễ thương có đốm sáng trắng + đổ bóng chân mềm.
Shader "GeckoGo/PicturePixel"
{
    Properties
    {
        [MainColor] _BaseColor ("Base Color", Color) = (1, 1, 1, 1)
        _TopBrightness ("Top Brightness", Range(0.5, 1.5)) = 1.06
        _SideShade ("Side Shade", Range(0.25, 1.0)) = 0.62
        _Saturation ("Color Saturation", Range(0.5, 2.0)) = 1.14
        _ColorDepth ("Color Richness (Gamma)", Range(0.7, 1.8)) = 1.05
        _GridSeamStrength ("Grid Seam Strength", Range(0, 0.5)) = 0.14
        _GridSeamWidth ("Grid Seam Width", Range(0.01, 0.15)) = 0.055
        _SpecColor ("Specular Color", Color) = (1, 1, 1, 0.42)
        _Gloss ("Gloss", Range(1, 128)) = 36
        _TopSheen ("Top Pillow Sheen", Range(0, 0.4)) = 0.14
        _RimColor ("Rim Color", Color) = (1, 1, 1, 0.12)
        _RimPower ("Rim Power", Range(0.5, 8)) = 3.0
        _EyeColor ("Eye Color", Color) = (0.10, 0.08, 0.16, 1)
        _EyeHighlight ("Eye Highlight", Color) = (1, 1, 1, 0.92)
        _ShowFace ("Show Cute Face", Range(0, 1)) = 1.0
        _BottomAO ("Bottom AO", Range(0, 0.7)) = 0.32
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
            half4 _SpecColor;
            half4 _RimColor;
            half4 _EyeColor;
            half4 _EyeHighlight;
            half _TopBrightness;
            half _SideShade;
            half _Saturation;
            half _ColorDepth;
            half _GridSeamStrength;
            half _GridSeamWidth;
            half _Gloss;
            half _TopSheen;
            half _RimPower;
            half _ShowFace;
            half _BottomAO;
        CBUFFER_END
        ENDHLSL

        Pass
        {
            Name "UniversalForward"
            Tags { "LightMode" = "UniversalForward" }

            Cull Back
            ZWrite On
            ZTest LEqual

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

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
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half3 normalWS : TEXCOORD1;
                half3 normalOS : TEXCOORD2;
                float2 uv : TEXCOORD3;
                half4 color : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_TRANSFER_INSTANCE_ID(IN, OUT);

                VertexPositionInputs posInputs = GetVertexPositionInputs(IN.positionOS.xyz);
                VertexNormalInputs normInputs = GetVertexNormalInputs(IN.normalOS);

                OUT.positionCS = posInputs.positionCS;
                OUT.positionWS = posInputs.positionWS;
                OUT.normalWS = normInputs.normalWS;
                OUT.normalOS = IN.normalOS;
                OUT.uv = IN.uv;
                OUT.color = IN.color;
                return OUT;
            }

            half4 frag(Varyings IN) : SV_TARGET
            {
                UNITY_SETUP_INSTANCE_ID(IN);

                half3 N = SafeNormalize(IN.normalWS);
                half3 nOS = SafeNormalize(IN.normalOS);
                Light mainLight = GetMainLight();
                half3 L = SafeNormalize(mainLight.direction);
                half3 V = SafeNormalize(GetWorldSpaceNormalizeViewDir(IN.positionWS));

                half3 baseCol = saturate(IN.color.rgb * _BaseColor.rgb);

                // Tăng độ tươi (saturation) và độ đậm (gamma richness) mà vẫn giữ trắng tinh khiết không đổi.
                half luma = dot(baseCol, half3(0.299h, 0.587h, 0.114h));
                baseCol = saturate(lerp(half3(luma, luma, luma), baseCol, _Saturation));
                baseCol = pow(max(baseCol, half3(0.0001h, 0.0001h, 0.0001h)), _ColorDepth);

                // Phân tách mặt trên (+Y) và mép bo/cạnh bên để khối nổi 3D đậm đà, viền khối sắc nét kiểu kẹo bóng.
                half topMask = smoothstep(0.42h, 0.90h, nOS.y);
                half frontMask = smoothstep(0.45h, 0.80h, -nOS.z) * (1.0h - topMask);

                // Làm đậm nhẹ sắc độ ở phần mép vát để cạnh bo giữ độ tươi mà vẫn tách khối rõ.
                half3 deepEdgeCol = pow(max(baseCol, half3(0.0001h, 0.0001h, 0.0001h)), 1.14h);
                half3 shadedBase = lerp(deepEdgeCol, baseCol, topMask);

                // Chiếu sáng gọn, không tẩy bạc mặt trên.
                half NdotL = dot(N, L);
                half wrap = saturate((NdotL + 0.55h) / 1.55h);
                half shade = lerp(_SideShade, _TopBrightness, topMask);
                half3 lit = shadedBase * shade * lerp(0.84h, 1.06h, wrap);

                // Mặt trên: đường rãnh ô pixel mềm + ánh bóng đệm nhẹ ở mép trên-trước.
                float edgeDist = min(min(IN.uv.x, 1.0 - IN.uv.x), min(IN.uv.y, 1.0 - IN.uv.y));
                float seamAA = max(fwidth(edgeDist), 0.012);
                half seam = 1.0h - smoothstep(_GridSeamWidth - seamAA, _GridSeamWidth + seamAA, edgeDist);
                lit *= 1.0h - (seam * _GridSeamStrength * topMask);

                // Ánh bóng mềm kiểu gối nhựa trên mặt trên.
                float2 sheenPos = (IN.uv - float2(0.5, 0.34)) / float2(0.42, 0.28);
                half pillowSheen = saturate(1.0h - dot(sheenPos, sheenPos)) * _TopSheen * topMask;

                // Phản chiếu bóng gọn có pha màu gốc để không bị phủ sương trắng bạc lên toàn mặt khối.
                half3 H = SafeNormalize(L + V);
                half NdotH = saturate(dot(N, H));
                half specFactor = NdotH > 0.0h ? pow(NdotH, _Gloss) : 0.0h;
                half3 specTint = lerp(_SpecColor.rgb, baseCol * 1.25h, 0.35h);
                half3 spec = specFactor * specTint * _SpecColor.a;

                // Viền sáng rim nhẹ (nếu bật trên material).
                half oneMinusNdotV = 1.0h - saturate(dot(N, V));
                half rimFactor = oneMinusNdotV > 0.0h ? pow(oneMinusNdotV, _RimPower) : 0.0h;
                half3 rim = rimFactor * _RimColor.rgb * _RimColor.a;

                // Đổ bóng chân (AO) dọc đáy mặt trước/bên (UV.y = 0 ở chân, 1 ở đỉnh mặt trước).
                half bottomDarken = (1.0h - smoothstep(0.0h, 0.34h, IN.uv.y)) * (1.0h - topMask);
                lit *= 1.0h - (bottomDarken * _BottomAO);

                half3 finalCol = lit + pillowSheen + spec + rim;

                // Mắt dễ thương trên mặt trước (-Z), tự động ẩn ở các hàng trong do hàng trước che khuất.
                if (_ShowFace > 0.01h && frontMask > 0.01h)
                {
                    // Đối xứng 2 mắt tròn rõ nét ở X = 0.31 và 0.69, Y = 0.52 trên mặt trước.
                    float2 eyeCoord = float2(abs(IN.uv.x - 0.5) - 0.19, IN.uv.y - 0.52);
                    float eyeDist = length(eyeCoord / float2(0.115, 0.145));
                    float eyeAA = max(fwidth(eyeDist), 0.08);
                    half eyeMask = (1.0h - smoothstep(1.0 - eyeAA, 1.0 + eyeAA, eyeDist)) * frontMask * _ShowFace;

                    // Đốm sáng trắng nhỏ góc trên-trái mỗi mắt.
                    float2 glintCoord = float2(abs(IN.uv.x - 0.5) - 0.165, IN.uv.y - 0.57);
                    float glintDist = length(glintCoord / float2(0.048, 0.058));
                    float glintAA = max(fwidth(glintDist), 0.12);
                    half glintMask = (1.0h - smoothstep(1.0 - glintAA, 1.0 + glintAA, glintDist)) * eyeMask;

                    // Tắt specular trên tròng mắt đen và pha màu mắt + đốm sáng.
                    finalCol = lerp(finalCol, _EyeColor.rgb, eyeMask * 0.96h);
                    finalCol = lerp(finalCol, _EyeHighlight.rgb, glintMask * _EyeHighlight.a);
                }

                return half4(finalCol, 1.0h);
            }
            ENDHLSL
        }
    }
}
