// Shader bề mặt đá cho cơ chế đá có số (KH-004 đợt 3, URP 14, Opaque).
// Phân 2 tông màu mặt trên xám sáng (_TopColor) và thành vát xám đậm hơn (_SideColor) theo pháp tuyến thế giới,
// pha vân đá nhẹ bằng noise đa tần không cần texture ngoài, giữ đổ bóng mềm và hỗ trợ MaterialPropertyBlock (_BaseColor, _NoiseSeed).
Shader "SnackyGo/RockSurface"
{
    Properties
    {
        [MainColor] _BaseColor ("Base Tint", Color) = (1, 1, 1, 1)
        _TopColor ("Top Color", Color) = (0.725, 0.741, 0.765, 1)
        _SideColor ("Side Color", Color) = (0.545, 0.565, 0.592, 1)
        _BevelStart ("Bevel Start (Normal Y)", Range(0.0, 1.0)) = 0.35
        _BevelEnd ("Bevel End (Normal Y)", Range(0.0, 1.0)) = 0.86
        _NoiseScale ("Noise Scale", Float) = 3.6
        _NoiseStrength ("Noise Strength", Range(0.0, 0.35)) = 0.085
        _NoiseSeed ("Noise Seed", Float) = 0.0
        _EdgeHighlight ("Edge Highlight", Range(0.0, 0.35)) = 0.09
        _BottomAO ("Bottom AO Strength", Range(0.0, 0.5)) = 0.16
        _BottomHeight ("Bottom AO Height", Float) = 1.2
        _Ambient ("Ambient Color", Color) = (0.62, 0.65, 0.70, 1)
        _ShadowTint ("Shadow Tint", Color) = (0.72, 0.75, 0.82, 1)
        _Wrap ("Diffuse Wrap", Range(0.0, 1.0)) = 0.58
        _LightInfluence ("Light Influence", Range(0.0, 1.0)) = 1.0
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
            half4 _TopColor;
            half4 _SideColor;
            half4 _Ambient;
            half4 _ShadowTint;
            half _BevelStart;
            half _BevelEnd;
            float _NoiseScale;
            half _NoiseStrength;
            float _NoiseSeed;
            half _EdgeHighlight;
            half _BottomAO;
            float _BottomHeight;
            half _Wrap;
            half _LightInfluence;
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
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionOS : TEXCOORD0;
                half3 normalWS : TEXCOORD1;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            float RockHash(float2 p)
            {
                float3 p3 = frac(float3(p.xyx) * 0.1031);
                p3 += dot(p3, p3.yzx + 33.33);
                return frac((p3.x + p3.y) * p3.z);
            }

            float RockValueNoise(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                float2 u = f * f * (3.0 - 2.0 * f);

                float a = RockHash(i);
                float b = RockHash(i + float2(1.0, 0.0));
                float c = RockHash(i + float2(0.0, 1.0));
                float d = RockHash(i + float2(1.0, 1.0));
                return lerp(lerp(a, b, u.x), lerp(c, d, u.x), u.y);
            }

            Varyings Vert(Attributes IN)
            {
                Varyings OUT;
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_TRANSFER_INSTANCE_ID(IN, OUT);

                VertexPositionInputs posInputs = GetVertexPositionInputs(IN.positionOS.xyz);
                VertexNormalInputs normInputs = GetVertexNormalInputs(IN.normalOS);

                OUT.positionCS = posInputs.positionCS;
                OUT.positionOS = IN.positionOS.xyz;
                OUT.normalWS = half3(normInputs.normalWS);
                return OUT;
            }

            half4 Frag(Varyings IN) : SV_TARGET
            {
                UNITY_SETUP_INSTANCE_ID(IN);

                half3 N = SafeNormalize(IN.normalWS);

                // Phân tách mặt trên xám sáng và thành vát / cạnh xám đậm hơn theo độ hướng lên của pháp tuyến.
                half topFactor = smoothstep(_BevelStart, max(_BevelEnd, _BevelStart + 0.01h), saturate(N.y));
                half3 stoneColor = lerp(_SideColor.rgb, _TopColor.rgb, topFactor);

                // Vân đá 2 tầng trong không gian local để bề mặt có gợn đá tự nhiên mà không cần texture riêng.
                float2 seedOffset = float2(_NoiseSeed * 1.73, _NoiseSeed * 2.41);
                float2 p = (IN.positionOS.xz + float2(IN.positionOS.y * 0.35, -IN.positionOS.y * 0.28)) * _NoiseScale + seedOffset;
                float nCoarse = RockValueNoise(p);
                float nFine = RockValueNoise(p * 2.7 + float2(5.2, 1.3));
                half grain = (half)((nCoarse * 0.65 + nFine * 0.35) * 2.0 - 1.0);
                stoneColor *= 1.0h + grain * _NoiseStrength;

                // Sáng nhẹ dọc mép vát giữa mặt trên và thành bên để khối đá đọc rõ hình vát từ camera nhìn thẳng xuống.
                half bevelBand = smoothstep(0.42h, 0.78h, saturate(N.y)) * (1.0h - smoothstep(0.84h, 0.98h, saturate(N.y)));
                stoneColor += bevelBand * _EdgeHighlight;

                // Tối nhẹ phần chân đá để khối nổi khối trên mặt ô sàn.
                half aoHeight = (half)saturate(IN.positionOS.y / max(_BottomHeight, 0.001));
                stoneColor *= lerp(1.0h - _BottomAO, 1.0h, aoHeight);

                stoneColor *= _BaseColor.rgb;

                // Chiếu sáng kiểu đá mờ (Half-Lambert wrap diffuse + ambient dịu), có thể tắt bằng _LightInfluence = 0 cho viền.
                Light mainLight = GetMainLight();
                half3 L = SafeNormalize(half3(mainLight.direction));
                half ndotl = dot(N, L);
                half wrap = saturate((ndotl + _Wrap) / (1.0h + _Wrap));
                // Chỉ lấy hướng đèn, không nhân màu đèn: đèn scene ám màu trời làm đá thành cyan.
                half3 diffuse = lerp(_ShadowTint.rgb, half3(1.0h, 1.0h, 1.0h), wrap);
                half3 lit = stoneColor * (diffuse * 0.8h + _Ambient.rgb * 0.3h);
                half3 finalColor = lerp(stoneColor, lit, _LightInfluence);

                return half4(finalColor, 1.0h);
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
