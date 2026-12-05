// Ánh sáng chung cho da / đầu tắc kè (GeckoSkin.shader, GeckoHead.shader): toon mềm theo bậc như shader gốc Gecko Out.
// Phần khuất: tối và đậm màu hơn (lũy thừa giữ sắc độ) thay vì pha xám; mép hơi tối; vệt sáng rất nhẹ ở đỉnh.
#ifndef GECKO_TOON_LIGHTING_INCLUDED
#define GECKO_TOON_LIGHTING_INCLUDED

half3 GeckoToonShade(half3 albedo, half3 normalWS, float3 positionWS, half stepPosition, half stepSoftness,
    half shadowDarken, half shadowSaturate, half edgeDarken, half topHighlight, half4 shadowTint, half4 highlightTint)
{
    half3 v = half3(GetWorldSpaceNormalizeViewDir(positionWS));
    Light mainLight = GetMainLight();
    half3 l = half3(mainLight.direction);

    half ndl = dot(normalWS, l) * 0.5h + 0.5h;
    half lit = smoothstep(stepPosition - stepSoftness * 0.5h, stepPosition + stepSoftness * 0.5h, ndl);

    half3 shadowCol = pow(max(albedo, 0.0001h), shadowSaturate) * (1.0h - shadowDarken);
    // Màu vùng tối riêng của bảng màu (Shooter Shadow), giữ 25% sắc độ cũ để đốm da vẫn hiện.
    shadowCol = lerp(shadowCol, shadowTint.rgb, shadowTint.a * 0.75h);
    half3 litCol = albedo * (1.0h + 0.04h * saturate(normalWS.y));
    half3 col = lerp(shadowCol, litCol, lit);

    half ndv = saturate(dot(normalWS, v));
    col *= lerp(1.0h - edgeDarken, 1.0h, ndv);

    half rim = pow(1.0h - ndv, 3.0h) * saturate(normalWS.y * 0.5h + 0.65h);
    // Viền sáng + ánh bóng nhuộm màu Vạch sáng của bảng màu (alpha 0 = trắng như cũ).
    half3 rimCol = lerp(lerp(albedo, half3(1.0h, 1.0h, 1.0h), 0.55h), highlightTint.rgb, highlightTint.a);
    col += rimCol * (rim * lerp(0.10h, 0.22h, highlightTint.a));

    half3 h = normalize(l + v);
    half ndh = saturate(dot(normalWS, h));
    half spec = pow(ndh, 18.0h) * 0.65h + pow(ndh, 56.0h) * 0.55h;
    col += topHighlight * spec * lerp(half3(1.0h, 1.0h, 1.0h), highlightTint.rgb, highlightTint.a);
    return col;
}

#endif
