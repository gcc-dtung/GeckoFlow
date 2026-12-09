Shader "SnackyGo/LockSoftGlow"
{
    Properties
    {
        _BaseColor ("Base Color", Color) = (1, 1, 1, 1)
        _CorePower ("Core Power", Float) = 3.2
        _HaloPower ("Halo Power", Float) = 2.0
        _Intensity ("Intensity", Float) = 1.35
        _TrailMode ("Trail Mode (0=Radial, 1=Ribbon)", Float) = 0
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent"
            "RenderPipeline" = "UniversalPipeline"
            "Queue" = "Transparent+50"
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Name "ForwardUnlit"
            Tags
            {
                "LightMode" = "UniversalForward"
            }

            Cull Off
            ZWrite Off
            Blend SrcAlpha One

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                half _CorePower;
                half _HaloPower;
                half _Intensity;
                half _TrailMode;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
                half4 color : COLOR;
            };

            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                half4 color : COLOR;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionHCS = TransformObjectToHClip(input.positionOS.xyz);
                output.uv = input.uv;
                output.color = input.color;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                half shape;
                if (_TrailMode > 0.5h)
                {
                    half distV = abs((half)input.uv.y * 2.0h - 1.0h);
                    half edge = saturate(1.0h - distV);
                    half safeEdge = max(edge, 1e-4h);
                    half fade = saturate(edge * 20.0h);
                    half halo = pow(safeEdge, 1.6h) * fade;
                    half core = pow(safeEdge, 4.0h) * fade;
                    shape = saturate(halo * 0.65h + core * 0.75h);
                }
                else
                {
                    half2 centered = (half2)input.uv * 2.0h - 1.0h;
                    half dist = length(centered);
                    half radial = saturate(1.0h - dist);
                    half halo = pow(max(radial, 1e-4h), _HaloPower) * saturate(radial * 20.0h);
                    half coreArg = saturate(1.0h - dist * 1.55h);
                    half core = pow(max(coreArg, 1e-4h), _CorePower) * saturate(coreArg * 20.0h);
                    shape = saturate(halo * 0.72h + core * 0.88h);
                }

                half4 tint = input.color * _BaseColor;
                half3 rgb = tint.rgb * _Intensity;
                half alpha = saturate(shape * tint.a);
                return half4(rgb, alpha);
            }
            ENDHLSL
        }
    }
}
