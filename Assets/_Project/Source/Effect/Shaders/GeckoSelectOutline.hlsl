// Viền khi chọn (inverted hull): pass phụ Cull Front, đẩy đỉnh theo pháp tuyến _SelectOutline đơn vị thế giới.
// _SelectOutline = 0 (mặc định) thì dồn mọi đỉnh về 1 điểm → tam giác suy biến, không vẽ gì.
// Cần _SelectOutline, _SelectOutlineColor trong CBUFFER UnityPerMaterial của shader include file này.
#ifndef GECKO_SELECT_OUTLINE_INCLUDED
#define GECKO_SELECT_OUTLINE_INCLUDED

struct OutlineAttributes
{
    float4 positionOS : POSITION;
    float3 normalOS : NORMAL;
    UNITY_VERTEX_INPUT_INSTANCE_ID
};

struct OutlineVaryings
{
    float4 positionHCS : SV_POSITION;
};

OutlineVaryings OutlineVert(OutlineAttributes input)
{
    OutlineVaryings output;
    UNITY_SETUP_INSTANCE_ID(input);
    float3 normalWS = normalize(TransformObjectToWorldNormal(input.normalOS));
    float3 positionWS = TransformObjectToWorld(input.positionOS.xyz) + normalWS * _SelectOutline;
    output.positionHCS = _SelectOutline > 0.0 ? TransformWorldToHClip(positionWS) : float4(2.0, 2.0, 2.0, 1.0);
    return output;
}

half4 OutlineFrag(OutlineVaryings input) : SV_Target
{
    return _SelectOutlineColor;
}

#endif
