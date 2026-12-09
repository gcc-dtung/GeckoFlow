// Shader lòng khung tranh tối có bóng đổ trong mềm dọc 4 mép (tạo cảm giác khung lõm sâu như ảnh mẫu).
Shader "SnackyGo/PictureBacking"
{
    Properties
    {
        [MainColor] _BaseColor ("Interior Color", Color) = (0.11, 0.08, 0.27, 1)
        _EdgeShadowColor ("Inner Shadow Color", Color) = (0.04, 0.02, 0.12, 1)
        _ShadowWidthX ("Inner Shadow Width X", Range(0.01, 0.3)) = 0.08
        _ShadowWidthZ ("Inner Shadow Width Z", Range(0.01, 0.3)) = 0.11
        _TopShadowBoost ("Top Shadow Boost", Range(0, 1)) = 0.45
        _BottomShadowScale ("Bottom Shadow Scale", Range(0, 1)) = 0.75
        _CenterGlow ("Center Subtle Lift", Range(0, 0.2)) = 0.04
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
            half4 _EdgeShadowColor;
            half _ShadowWidthX;
            half _ShadowWidthZ;
            half _TopShadowBoost;
            half _BottomShadowScale;
            half _CenterGlow;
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

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_TRANSFER_INSTANCE_ID(IN, OUT);
                OUT.positionCS = TransformObjectToHClip(IN.positionOS.xyz);
                OUT.uv = IN.uv;
                return OUT;
            }

            half4 frag(Varyings IN) : SV_TARGET
            {
                UNITY_SETUP_INSTANCE_ID(IN);

                float dx = min(IN.uv.x, 1.0 - IN.uv.x);
                float dyBottom = IN.uv.y;
                float dyTop = 1.0 - IN.uv.y;

                half sx = smoothstep(0.0, _ShadowWidthX, dx);
                half syB = _BottomShadowScale > 0.001h ? smoothstep(0.0, _ShadowWidthZ * _BottomShadowScale, dyBottom) : 1.0h;
                half syT = smoothstep(0.0, _ShadowWidthZ * (1.0 + _TopShadowBoost), dyTop);

                half innerMask = sx * syB * syT;

                // Làm sáng nhẹ phần tâm để nền tím đậm có chiều sâu.
                float2 centered = (IN.uv - 0.5) * 2.0;
                half radial = saturate(1.0 - dot(centered, centered) * 0.55);

                half3 col = lerp(_EdgeShadowColor.rgb, _BaseColor.rgb + _CenterGlow * radial, innerMask);
                return half4(col, 1.0h);
            }
            ENDHLSL
        }
    }
}
