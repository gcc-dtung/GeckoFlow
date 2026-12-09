// Shader lớp phủ băng cho tắc kè đóng băng và lỗ đóng băng (KH-001, URP 14, Transparent).
// Màu băng xanh nhạt trong suốt, viền sáng Fresnel + viền mép UV (rõ cả trên đĩa phẳng và camera ortho nhìn thẳng xuống),
// dải sáng chéo giả lập bề mặt băng bóng, và mạng vết nứt sinh bằng hàm Voronoi theo _CrackAmount (0 = nguyên, 1 = nứt hết)
// hoặc texture vết nứt tùy chọn (_CrackTex). Hỗ trợ đổi thuộc tính qua MaterialPropertyBlock.
Shader "SnackyGo/IceOverlay"
{
    Properties
    {
        [MainColor] _BaseColor ("Base Color", Color) = (0.72, 0.90, 1.0, 0.55)
        _RimColor ("Fresnel Rim Color", Color) = (0.90, 0.98, 1.0, 0.85)
        _RimPower ("Fresnel Power", Range(0.5, 8.0)) = 2.5
        [HideInInspector] _BreakProgress ("Break Progress", Range(0, 1)) = 0
        _SheenColor ("Diagonal Sheen Color", Color) = (1.0, 1.0, 1.0, 0.45)
        _SheenWidth ("Sheen Width", Range(0.02, 0.5)) = 0.14
        _SheenSpeed ("Sheen Speed", Range(0.0, 2.0)) = 0.18
        _CrackAmount ("Crack Amount", Range(0.0, 1.0)) = 0.0
        _CrackColor ("Crack Color", Color) = (0.96, 0.99, 1.0, 0.95)
        _CrackScale ("Crack Scale", Range(1.0, 12.0)) = 4.2
        _CrackWidth ("Crack Width", Range(0.005, 0.15)) = 0.045
        _CrackSeed ("Crack Seed", Float) = 0.0
        _CrackTex ("Optional Crack Texture (R)", 2D) = "black" {}
        _UseCrackTex ("Use Crack Texture", Range(0.0, 1.0)) = 0.0
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent"
            "RenderPipeline" = "UniversalPipeline"
            "Queue" = "Transparent"
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Name "UniversalForward"
            Tags { "LightMode" = "UniversalForward" }

            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            ZTest LEqual
            Cull Back

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_CrackTex);
            SAMPLER(sampler_CrackTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _CrackTex_ST;
                half4 _BaseColor;
                half4 _RimColor;
                half4 _SheenColor;
                half4 _CrackColor;
                half _RimPower;
                half _BreakProgress;
                half _SheenWidth;
                half _SheenSpeed;
                half _CrackAmount;
                half _CrackScale;
                half _CrackWidth;
                float _CrackSeed;
                half _UseCrackTex;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
                float2 outward : TEXCOORD1;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half3 normalWS : TEXCOORD1;
                float2 uv : TEXCOORD2;
                half rim : TEXCOORD3;
                half2 edge : TEXCOORD4;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            float2 IceHash2(float2 p)
            {
                float3 p3 = frac(float3(p.xyx) * float3(0.1031, 0.1030, 0.0973));
                p3 += dot(p3, p3.yzx + 33.33);
                return frac((p3.xx + p3.yz) * p3.zy);
            }

            float IceHash1(float2 p)
            {
                return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453123);
            }

            // Tính mạng vết nứt kiểu Voronoi (khoảng cách biên F2 - F1 + ngưỡng đối xứng theo cặp ô để nứt lan dần theo _CrackAmount).
            // Trả về x = mặt nạ nét nứt sáng, y = mặt nạ viền tối khúc xạ quanh vết nứt.
            // Nhận aa (tính bằng fwidth ngoài nhánh) để tránh cảnh báo gradient trong flow control trên FXC/GLES3.
            half2 EvaluateProceduralCrack(float2 uv, half amount, float aa)
            {
                if (amount <= 0.001h)
                {
                    return half2(0.0h, 0.0h);
                }

                float2 p = uv * _CrackScale + float2(_CrackSeed * 1.37, _CrackSeed * 2.19);
                // Bẻ gãy nhẹ tọa độ để đường nứt gấp khúc tự nhiên như băng thật.
                p += 0.11 * float2(sin(p.y * 5.7 + 1.3), cos(p.x * 5.3 + 2.1));

                float2 cellBase = floor(p);
                float2 localPos = frac(p);

                float d1 = 8.0;
                float d2 = 8.0;
                float2 id1 = float2(0.0, 0.0);
                float2 id2 = float2(0.0, 0.0);

                [unroll]
                for (int y = -1; y <= 1; y++)
                {
                    [unroll]
                    for (int x = -1; x <= 1; x++)
                    {
                        float2 neighbor = float2((float)x, (float)y);
                        float2 cellId = cellBase + neighbor;
                        float2 jitter = IceHash2(cellId);
                        float2 diff = neighbor + (0.15 + 0.70 * jitter) - localPos;
                        float distSq = dot(diff, diff);

                        if (distSq < d1)
                        {
                            d2 = d1;
                            id2 = id1;
                            d1 = distSq;
                            id1 = cellId;
                        }
                        else if (distSq < d2)
                        {
                            d2 = distSq;
                            id2 = cellId;
                        }
                    }
                }

                float edgeDist = sqrt(max(d2, 0.0)) - sqrt(max(d1, 0.0));
                // Tổng id1 + id2 giống hệt nhau ở hai bên đường biên nên ngưỡng hiện nứt không bị gãy giữa hai ô.
                float edgeThreshold = IceHash1(id1 + id2) * 1.16;
                float fadeIn = saturate(amount * 18.0h);
                float branchMask = smoothstep(edgeThreshold, edgeThreshold + 0.16, (float)amount) * fadeIn;

                float width = _CrackWidth * lerp(0.55, 1.25, (float)amount);
                float lineMask = (1.0 - smoothstep(width - aa, width + aa, edgeDist)) * branchMask;
                float shadowMask = (1.0 - smoothstep(width * 1.4, width * 2.8 + aa, edgeDist)) * branchMask;

                return half2((half)lineMask, (half)shadowMask);
            }

            Varyings Vert(Attributes IN)
            {
                Varyings OUT;
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_TRANSFER_INSTANCE_ID(IN, OUT);

                float3 position = IN.positionOS.xyz;
                float expansion = saturate(_BreakProgress * 4.0) * 0.23;
                position.xz += IN.outward * expansion;
                position.y += expansion * 0.5;
                VertexPositionInputs posInputs = GetVertexPositionInputs(position);
                VertexNormalInputs normInputs = GetVertexNormalInputs(IN.normalOS);

                OUT.positionCS = posInputs.positionCS;
                OUT.positionWS = posInputs.positionWS;
                OUT.normalWS = half3(normInputs.normalWS);
                OUT.uv = IN.uv;
                OUT.rim = 1.0h - abs(IN.normalOS.y);
                OUT.edge = IN.outward;
                return OUT;
            }

            half4 Frag(Varyings IN) : SV_TARGET
            {
                UNITY_SETUP_INSTANCE_ID(IN);

                half3 N = SafeNormalize(IN.normalWS);
                half3 V = SafeNormalize(half3(GetWorldSpaceNormalizeViewDir(IN.positionWS)));
                Light mainLight = GetMainLight();
                half3 L = SafeNormalize(half3(mainLight.direction));

                // Chiếu sáng wrap dịu để khối băng bo tròn có chiều sâu mà vẫn sáng trong.
                half wrapDiffuse = saturate((dot(N, L) + 0.65h) / 1.65h);
                half3 iceBody = _BaseColor.rgb * lerp(0.84h, 1.08h, wrapDiffuse);

                // Viền theo thành vỏ và vạch rất nhẹ tại lưới ô đi qua mái băng.
                half fresnel = pow(saturate(1.0h - dot(N, V)), _RimPower);
                half edgeWeight = max(abs(IN.edge.x), abs(IN.edge.y));
                half innerRim = smoothstep(0.82h, 1.0h, edgeWeight) * (1.0h - IN.rim);
                half rimFactor = saturate(smoothstep(0.02h, 0.7h, IN.rim) * 0.74h + innerRim * 0.36h + fresnel * 0.40h);
                half3 rim = rimFactor * _RimColor.rgb * _RimColor.a;
                float2 gridDistance = abs(frac(IN.uv) - 0.5);
                float seam = 1.0 - smoothstep(0.008, 0.047, min(gridDistance.x, gridDistance.y));

                // Vệt trắng chéo và các tia sương nhỏ dùng tọa độ liên tục theo bàn.
                float diag = frac(dot(IN.uv, float2(0.62, 0.43)) + _Time.y * _SheenSpeed * 0.13);
                float sheenWidth = max((float)_SheenWidth, 0.01);
                float band = 1.0 - smoothstep(0.0, sheenWidth * 0.48, abs(diag - 0.45));
                float reflection = 1.0 - smoothstep(0.0, sheenWidth * 0.18, abs(diag - 0.56));
                float2 frostGrid = IN.uv * 5.0;
                float2 frostId = floor(frostGrid);
                float2 frostPos = abs(frac(frostGrid) - (0.18 + 0.64 * IceHash2(frostId)));
                float glint = (1.0 - smoothstep(0.025, 0.15, frostPos.x + frostPos.y))
                    * smoothstep(0.51, 0.97, IceHash1(frostId))
                    * (0.7 + 0.3 * sin(_Time.y * 2.6 + IceHash1(frostId + 7.0) * 18.0));
                half sheenFactor = saturate(band * 0.50 + reflection * 0.29 + glint);
                half3 sheen = sheenFactor * _SheenColor.rgb * _SheenColor.a;

                if (_BreakProgress > 0.0h)
                {
                    float2 center = frac(IN.uv + 0.5) - 0.5;
                    float envelope = smoothstep(0.01, 0.20, _BreakProgress)
                        * (1.0 - smoothstep(0.22, 1.0, _BreakProgress));
                    float halo = 1.0 - smoothstep(0.13, 0.49, length(center));
                    return half4(half3(1.38h, 1.49h, 1.58h), envelope * halo);
                }

                // Vết nứt: tính độ rộng khử răng cưa ngoài nhánh, rồi dùng Voronoi hàm thuần hoặc texture _CrackTex tùy chọn.
                float2 crackUvScaled = IN.uv * _CrackScale;
                float crackAa = max(max(fwidth(crackUvScaled.x), fwidth(crackUvScaled.y)) * 1.25, 0.008);
                half crackAmt = saturate(_CrackAmount);
                half2 procCrack = EvaluateProceduralCrack(IN.uv, crackAmt, crackAa);
                half crackMask = procCrack.x;
                half crackShadow = procCrack.y;

                if (_UseCrackTex > 0.001h)
                {
                    half texSample = SAMPLE_TEXTURE2D_LOD(_CrackTex, sampler_CrackTex, TRANSFORM_TEX(IN.uv, _CrackTex), 0).r;
                    half texMask = smoothstep(1.0h - crackAmt, 1.0h - crackAmt + 0.18h, texSample) * saturate(crackAmt * 18.0h);
                    crackMask = lerp(crackMask, texMask, saturate(_UseCrackTex));
                    crackShadow = lerp(crackShadow, texMask * 0.5h, saturate(_UseCrackTex));
                }

                // Viền tối khúc xạ rất nhẹ quanh đường nứt giúp đường nứt trắng nổi rõ trên nền băng sáng.
                half3 col = iceBody * (1.0h - crackShadow * 0.28h) + rim + sheen + seam * (1.0h - IN.rim) * half3(0.018h, 0.09h, 0.14h);
                col = lerp(col, _CrackColor.rgb, saturate(crackMask * _CrackColor.a));

                // Độ đục tăng nhẹ ở viền, vệt bóng và đường nứt để băng nổi bật trên cả nền sáng lẫn lỗ tối.
                half alpha = saturate(_BaseColor.a + rimFactor * 0.50h + sheenFactor * 0.17h + crackMask * 0.22h + seam * 0.06h);
                return half4(col, alpha);
            }
            ENDHLSL
        }
    }
}
