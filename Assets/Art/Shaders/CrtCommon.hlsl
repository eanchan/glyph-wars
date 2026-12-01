// Milestone 23: the retro TV screen's shape, shared by the picture pass (CrtScreen.shader) and the glass over the UI
// (CrtGlass.shader) so the two cut the same rounded edge. The numbers come from Core/CrtRules via Feel/CrtScreen (globals).
// Plain HLSL: included from an SRP HLSLPROGRAM and from a UI CGPROGRAM.
#ifndef GLYPH_CRT_COMMON_INCLUDED
#define GLYPH_CRT_COMMON_INCLUDED

float4 _GlyphCrtParams; // x strength (0.1..1), y time (s, unscaled), z scanline spacing (px), w on (0 = pass through)
float4 _GlyphCrtShape;  // x WarpX, y WarpY, z corner radius (of the height), w edge softness (of the height)
float4 _GlyphCrtScreen; // xy screen size (px), zw 1 / size

// Centred coordinates (-1..1): the screen point c shows the picture at CrtWarp(c) (CrtRules.Warp).
float2 CrtWarp(float2 c)
{
    return float2(c.x * (1.0 + _GlyphCrtShape.x * c.y * c.y), c.y * (1.0 + _GlyphCrtShape.y * c.x * c.x));
}

// Pixels inside the picture's rounded edge for a warped centred point (negative on the bezel): CrtRules.InsideBy.
float CrtEdgeDistance(float2 p)
{
    float2 size = _GlyphCrtScreen.xy;
    float2 px = abs(p) * 0.5 * size;
    float r = _GlyphCrtShape.z * size.y;
    float2 q = px - (size * 0.5 - r);
    float outside = length(max(q, 0.0)) + min(max(q.x, q.y), 0.0) - r;
    return -outside;
}

// 1 inside the picture, 0 on the bezel, a soft step of a pixel or two between.
float CrtInside(float d)
{
    float soft = max(_GlyphCrtShape.w * _GlyphCrtScreen.y, 0.75);
    return saturate(d / soft);
}

// A cheap hash (Dave Hoskins' hash12): 0..1.
float CrtHash(float2 p)
{
    float3 p3 = frac(float3(p.x, p.y, p.x) * 0.1031);
    p3 += dot(p3, p3.yzx + 33.33);
    return frac((p3.x + p3.y) * p3.z);
}

#endif
