#ifndef GECKO_MYSTERY_INCLUDED
#define GECKO_MYSTERY_INCLUDED

// Neutral woven cover, independent of the hidden palette color. World-space sizing
// keeps the pattern consistent across the procedural body and the rigged head/feet.
half3 GeckoMysteryCover(float3 positionWS, float cellSize)
{
    float2 p = positionWS.xz / max(cellSize, 0.0001);
    float stripe = abs(frac((p.x + p.y) * 4.0) - 0.5);
    float aa = max(fwidth(stripe), 0.025);
    half weave = 1.0 - smoothstep(0.12 - aa, 0.12 + aa, stripe);
    return lerp(half3(0.12h, 0.12h, 0.12h), half3(0.27h, 0.27h, 0.27h), weave);
}

#endif
