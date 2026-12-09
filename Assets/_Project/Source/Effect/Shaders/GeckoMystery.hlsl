#ifndef GECKO_MYSTERY_INCLUDED
#define GECKO_MYSTERY_INCLUDED

// Ảnh dấu hỏi trắng (lấy từ ColorBlast), đọc kênh alpha.
TEXTURE2D(_MysteryTex);
SAMPLER(sampler_MysteryTex);

// Số dấu hỏi trên 1 cạnh ô bảng, và tỉ lệ dấu hỏi chiếm trong ô lặp (phần còn lại là khoảng hở).
#define GECKO_MYSTERY_MARKS_PER_CELL 2.0
#define GECKO_MYSTERY_MARK_FILL 0.78

// Lớp phủ ẩn màu: nền xám tối + dấu hỏi xám sáng lặp (hàng so le), không phụ thuộc màu bị ẩn.
// p tính theo đơn vị ô bảng, gắn với chính thân / đầu (không theo thế giới) để họa tiết chạy theo rắn khi kéo.
half3 GeckoMysteryCoverAt(float2 p)
{
    p *= GECKO_MYSTERY_MARKS_PER_CELL;
    p.x += frac(floor(p.y) * 0.5);
    float2 uv = (frac(p) - 0.5) / GECKO_MYSTERY_MARK_FILL + 0.5;
    half inside = step(0.0, uv.x) * step(uv.x, 1.0) * step(0.0, uv.y) * step(uv.y, 1.0);
    // Đạo hàm lấy từ tọa độ liền (không qua frac) để không bị viền mip ở mép ô lặp.
    float2 dx = ddx(p) / GECKO_MYSTERY_MARK_FILL;
    float2 dy = ddy(p) / GECKO_MYSTERY_MARK_FILL;
    half mark = SAMPLE_TEXTURE2D_GRAD(_MysteryTex, sampler_MysteryTex, uv, dx, dy).a * inside;
    return lerp(half3(0.12h, 0.12h, 0.12h), half3(0.42h, 0.42h, 0.42h), mark);
}

// Thân procedural: around = vòng quanh ống (0..1), along = quãng dọc thân (ô). Chu vi tính là 2 ô
// để 4 dấu quanh vòng khép kín không lộ đường nối.
half3 GeckoMysteryCoverBody(float around, float along)
{
    return GeckoMysteryCoverAt(float2(around * 2.0, along));
}

// Đầu / chân rig: theo tọa độ object (đi cùng xương), đổi ra ô bảng bằng tỉ lệ object → thế giới.
half3 GeckoMysteryCoverObject(float3 positionOS, float cellSize)
{
    float scale = length(float3(UNITY_MATRIX_M[0].x, UNITY_MATRIX_M[1].x, UNITY_MATRIX_M[2].x));
    return GeckoMysteryCoverAt(positionOS.xz * scale / max(cellSize, 0.0001));
}

#endif
