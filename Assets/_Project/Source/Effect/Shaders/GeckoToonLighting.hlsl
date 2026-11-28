// Ánh sáng chung cho da / đầu tắc kè (GeckoSkin.shader, GeckoHead.shader): toon mềm theo bậc như shader gốc Gecko Out.
// Phần khuất: tối và đậm màu hơn (lũy thừa giữ sắc độ) thay vì pha xám; mép hơi tối; vệt sáng rất nhẹ ở đỉnh.
#ifndef GECKO_TOON_LIGHTING_INCLUDED
#define GECKO_TOON_LIGHTING_INCLUDED

half3 GeckoToonShade(half3 albedo, half3 normalWS, float3 positionWS, half stepPosition, half stepSoftness,
    half shadowDarken, half shadowSaturate, half edgeDarken, half topHighlight)
{
    half3 v = half3(GetWorldSpaceNormalizeViewDir(positionWS));
    Light mainLight = GetMainLight();
    half3 l = half3(mainLight.direction);

    half ndl = dot(normalWS, l) * 0.5h + 0.5h;
    half lit = smoothstep(stepPosition - stepSoftness * 0.5h, stepPosition + stepSoftness * 0.5h, ndl);

    half3 shadowCol = pow(max(albedo, 0.0001h), shadowSaturate) * (1.0h - shadowDarken);
    half3 col = lerp(shadowCol, albedo, lit);

    half ndv = saturate(dot(normalWS, v));
    col *= lerp(1.0h - edgeDarken, 1.0h, ndv);

    half3 h = normalize(l + v);
    col += topHighlight * pow(saturate(dot(normalWS, h)), 16.0h);
    return col;
}

#endif
