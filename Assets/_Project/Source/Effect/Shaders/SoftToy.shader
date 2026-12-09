// Shader kiểu đồ chơi nhựa bóng nhẹ cho mobile trên URP 14 (unlit tự tính chiếu sáng).
// Hỗ trợ màu đỉnh (tùy chọn qua _UseVertexColor), Half-Lambert wrap diffuse có nhuộm bóng,
// specular Blinn-Phong đúng với cả camera orthographic và viền rim nhẹ.
Shader "SnackyGo/SoftToy"
{
    Properties
    {
        [MainColor] _BaseColor ("Base Color", Color) = (1, 1, 1, 1)
        [MainTexture] _BaseMap ("Base Map", 2D) = "white" {}
        [Toggle] _UseVertexColor ("Use Vertex Color", Float) = 0
        _Ambient ("Ambient", Color) = (0.55, 0.58, 0.68, 1)
        _Wrap ("Wrap", Range(0, 1)) = 0.5
        _ShadowTint ("Shadow Tint", Color) = (0.72, 0.74, 0.9, 1)
        _SpecColor ("Specular Color", Color) = (1, 1, 1, 0.55)
        _Gloss ("Gloss", Range(1, 128)) = 40
        _RimColor ("Rim Color", Color) = (1, 1, 1, 0.25)
        _RimPower ("Rim Power", Range(0.5, 8)) = 3
        _RingBands ("Ring Bands", Range(0, 1)) = 0
        _RingSpinSpeed ("Ring Spin Speed", Float) = 0
        [Toggle] _GeckoFace ("Gecko Face Details", Float) = 0
        _ToyShadowStrength ("Shadow Strength", Range(0, 1)) = 0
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
            float4 _BaseMap_ST;
            half4 _BaseColor;
            half4 _Ambient;
            half4 _ShadowTint;
            half4 _SpecColor;
            half4 _RimColor;
            half _UseVertexColor;
            half _Wrap;
            half _Gloss;
            half _RimPower;
            half _RingBands;
            float _RingSpinSpeed;
            half _GeckoFace;
            half _ToyShadowStrength;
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
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);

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
                float2 uv : TEXCOORD2;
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
                OUT.uv = IN.uv;
                OUT.color = IN.color;
                return OUT;
            }

            half4 frag(Varyings IN) : SV_TARGET
            {
                UNITY_SETUP_INSTANCE_ID(IN);

                half4 texColor = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, TRANSFORM_TEX(IN.uv, _BaseMap));
                half4 vertexMul = lerp(half4(1.0h, 1.0h, 1.0h, 1.0h), IN.color, saturate(_UseVertexColor));
                half4 albedo = texColor * _BaseColor * vertexMul;

                if (_RingBands > 0.001h)
                {
                    // Viền lỗ kiểu Gecko Out (đo từ video): 8 vệt sáng cong nhẹ chạy ngang thân vòng, quay chậm theo chiều kim đồng hồ.
                    // ProceduralMeshes.Ring: uv.x tăng ngược chiều kim đồng hồ quanh +Y; uv.y đi vòng quanh tiết diện thân vòng
                    // (cos(uv.y * TWO_PI) = +1 ở mép ngoài, -1 ở mép trong).
                    // Cộng _Time vào uv.x làm vệt trôi về phía uv.x nhỏ hơn = theo chiều kim đồng hồ khi nhìn từ trên xuống.
                    // Vệt cong hình vòng cung: lệch nhiều nhất ở đỉnh thân vòng (sin = 1), hai mép trong / ngoài thì không lệch.
                    float tubeTop = sin(IN.uv.y * TWO_PI);
                    float stripePhase = (IN.uv.x + _Time.y * _RingSpinSpeed) * 8.0 + 0.14 * tubeTop;
                    float stripeDist = abs(frac(stripePhase) - 0.5);           // 0 ở tâm vệt, 0.5 ở giữa hai vệt
                    float stripeAA = max(fwidth(stripePhase), 0.02);
                    half stripe = 1.0h - (half)smoothstep(0.18 - stripeAA, 0.18 + stripeAA, stripeDist);
                    // Mép vệt hơi tối (gờ nổi), nhìn rõ hơn trên nền cùng màu.
                    half stripeEdge = (half)(smoothstep(0.13, 0.18, stripeDist) * (1.0 - smoothstep(0.18, 0.25, stripeDist)));

                    // Vệt cùng tông màu vòng, chỉ sáng hơn (video: V nền ~215, vệt ~250), không trắng hẳn.
                    // Màu rất sáng (trắng, băng) làm sáng thêm không thấy gì → vệt tối hơn nền thay vì sáng hơn.
                    half minChannel = min(albedo.r, min(albedo.g, albedo.b));
                    half3 stripeColor = lerp(saturate(albedo.rgb * 1.3h + 0.1h), albedo.rgb * 0.72h, (half)smoothstep(0.55, 0.75, minChannel));
                    albedo.rgb = lerp(albedo.rgb, stripeColor, stripe * _RingBands);
                    albedo.rgb *= 1.0h - 0.08h * stripeEdge * _RingBands;
                }

                float2 nostrilUV = float2(abs(IN.uv.x - 0.25) - 0.043, IN.uv.y + 0.291);
                float nostrilDistance = length(nostrilUV / float2(0.014, 0.016));
                float nostrilAA = max(fwidth(nostrilDistance), 0.08);
                half nostril = 1.0h - smoothstep(1.0 - nostrilAA, 1.0 + nostrilAA, nostrilDistance);
                half faceDetail = nostril * _GeckoFace;
                albedo.rgb = lerp(albedo.rgb, albedo.rgb * 0.22h, faceDetail);

                Light mainLight = GetMainLight();
                half3 N = SafeNormalize(IN.normalWS);
                half3 L = SafeNormalize(mainLight.direction);
                half3 V = SafeNormalize(GetWorldSpaceNormalizeViewDir(IN.positionWS));

                // Half-Lambert wrap diffuse, nhuộm bóng bằng _ShadowTint và nhân 0.88 để cân bằng độ sáng tươi không bị cháy trắng.
                half NdotL = dot(N, L);
                half wrapNdotL = saturate((NdotL + _Wrap) / (1.0h + _Wrap));
                half3 diffuse = lerp(_ShadowTint.rgb, mainLight.color, wrapNdotL);
                half3 color = albedo.rgb * (diffuse + _Ambient.rgb) * 0.88h;

                // Phản chiếu bóng Blinn-Phong.
                half3 H = SafeNormalize(L + V);
                half NdotH = saturate(dot(N, H));
                half specFactor = NdotH > 0.0h ? pow(NdotH, _Gloss) : 0.0h;
                half3 spec = specFactor * _SpecColor.rgb * _SpecColor.a;

                // Viền sáng rim.
                half oneMinusNdotV = 1.0h - saturate(dot(N, V));
                half rimFactor = oneMinusNdotV > 0.0h ? pow(oneMinusNdotV, _RimPower) : 0.0h;
                half3 rim = rimFactor * _RimColor.rgb * _RimColor.a;

                half shadow = 1.0h;
                #if defined(MAIN_LIGHT_CALCULATE_SHADOWS)
                    if (_ToyShadowStrength > 0.0h)
                    {
                        half attenuation = MainLightRealtimeShadow(TransformWorldToShadowCoord(IN.positionWS));
                        shadow = lerp(1.0h, attenuation, _ToyShadowStrength);
                    }
                #endif
                return half4((color + spec * (1.0h - faceDetail) + rim) * shadow, albedo.a);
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

            ShadowVaryings ShadowVert(ShadowAttributes IN)
            {
                ShadowVaryings OUT;
                UNITY_SETUP_INSTANCE_ID(IN);

                float3 positionWS = TransformObjectToWorld(IN.positionOS.xyz);
                float3 normalWS = TransformObjectToWorldNormal(IN.normalOS);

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

                OUT.positionCS = positionCS;
                return OUT;
            }

            half4 ShadowFrag(ShadowVaryings IN) : SV_TARGET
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

            DepthVaryings DepthVert(DepthAttributes IN)
            {
                DepthVaryings OUT;
                UNITY_SETUP_INSTANCE_ID(IN);
                OUT.positionCS = TransformObjectToHClip(IN.positionOS.xyz);
                return OUT;
            }

            half4 DepthFrag(DepthVaryings IN) : SV_TARGET
            {
                return 0;
            }
            ENDHLSL
        }
    }
}
