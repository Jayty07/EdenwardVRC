// Edenward - the telegraph's picture (design document, sections 6 and 10).
//
// Given a point on the map, in metres in the telegraph's own space, this returns the colour the
// telegraph has there and whether it has a texel there at all. It knows nothing about how the
// point was found, so the same code can serve a projector today and a decal or the world shader
// later. EwTelegraph.shader is the projector that uses it.
//
// The look is the PlayStation-era style of section 6:
//   - square texels on the ground, 16 to the metre, so every outline is stair-stepped;
//   - small tiles with few colours, repeated across the shape;
//   - stipple in place of blended transparency: a texel is there or it is not;
//   - an ordered 4 by 4 dither when the telegraph clears.
// Vertex jitter and affine warping are left out, as section 6 rules.
//
// Nothing stretches with the size of an attack. The tiles are laid out in metres on the map, and
// the edge band, the outline and the fill front have fixed widths in texels. A larger attack shows
// more of the pattern at the same size; it is never the same picture scaled up.
//
// The tiles are sampled at texel centres, with one screen pixel of blend where two texels meet,
// which is the "anti-aliased point sampling" of section 6. Far away, where texels are smaller than
// pixels, the tiles' mipmaps take over and the stipple becomes an even partial coverage through
// alpha-to-coverage, which needs multisample anti-aliasing to be on.
//
// Tools/telegraph/tele.py is this file in Python, for previews. Keep the two in step.
#ifndef EW_TELEGRAPH_CORE_INCLUDED
#define EW_TELEGRAPH_CORE_INCLUDED

sampler2D _EdgeTex;      // the band along the outline, which carries the meaning for colour-blind players
sampler2D _GroundTex;    // the part the fill has not reached
sampler2D _FillTex;      // the part the fill has swept
float _Texels;           // texels per metre
float _TileTexels;       // texels along a tile's side
float _EdgeWidth;        // texels
float _LineWidth;        // texels of solid line on the outline itself; 0 for none
float _FrontWidth;       // texels
fixed4 _LineColor;
fixed4 _FrontColor;
fixed4 _FlashColor;
float _FlashMix;
float4 _EwShape;         // x: 0 circle, 1 cone, 2 rectangle, 3 ring.  y, z: the shape's a and b, as in EwGeo
float4 _EwState;         // x: fill, 0 to 1.  y: flash, 1 as it lands and falling to 0.  z: strength, 1 whole and 0 gone

// x: signed distance to the outline in metres, negative inside.
// y: the fill coordinate, 0 at the origin and 1 at the far edge.
// z: 1 where the edge tile is mirrored.
//
// The edge tile's stripes run diagonally. Where the outline runs the same way, the stripes would
// lie along it and read as a plain band, so the tile is mirrored on those stretches. Every stretch
// of outline is then crossed by its stripes, and the two directions meet in a chevron.
float3 EwShapeAt (float2 q)
{
    float a = _EwShape.y;
    float b = _EwShape.z;
    float r = length(q);
    float radial = (q.x * q.y > 0.0) ? 1.0 : 0.0;
    if (_EwShape.x < 0.5)
    {
        return float3(r - a, r / a, radial);
    }
    if (_EwShape.x < 1.5)
    {
        float halfAngle = radians(b * 0.5);
        float ang = atan2(abs(q.x), q.y + 0.000001);
        float side = r * sin(clamp(ang - halfAngle, -1.5707963, 1.5707963));
        float onSide = (side > r - a) ? 1.0 : 0.0;
        float leftSide = (q.x < 0.0) ? 1.0 : 0.0;
        float sideMirror = (b < 180.0) ? leftSide : 1.0 - leftSide;
        return float3(max(r - a, side), r / a, lerp(radial, sideMirror, onSide));
    }
    if (_EwShape.x < 2.5)
    {
        float d = max(abs(q.x) - b * 0.5, max(-q.y, q.y - a));
        return float3(d, q.y / a, 0.0);
    }
    return float3(max(a - r, r - b), (r - a) / max(b - a, 0.0001), radial);
}

// 1 where x is below zero, with one screen pixel of blend at the crossing
float EwBelow (float x)
{
    return saturate(0.5 - x / max(fwidth(x), 0.00001));
}

// the 4 by 4 ordered dither, 0 to 1, for a texel
float EwBayer (float2 cell)
{
    static const float pattern[16] = { 0.0, 8.0, 2.0, 10.0, 12.0, 4.0, 14.0, 6.0, 3.0, 11.0, 1.0, 9.0, 15.0, 7.0, 13.0, 5.0 };
    float2 m = cell - 4.0 * floor(cell / 4.0);
    int index = (int)(m.x + 0.5) + (int)(m.y + 0.5) * 4;
    return (pattern[index] + 0.5) / 16.0;
}

// p: metres in the telegraph's own space, x to the right and y forward from its origin.
// Returns the colour, with alpha as coverage: 1 where there is a texel, 0 where there is none.
fixed4 EwTelegraphColour (float2 p)
{
    // the texel this pixel belongs to: its centre, sliding to the next centre over one pixel at the seam
    float2 t = p * _Texels;
    float2 texelStep = max(fwidth(t), 0.00001);
    float2 seam = floor(t + 0.5);
    float2 ts = seam + clamp((t - seam) / texelStep, -0.5, 0.5);
    float2 q = ts / _Texels;

    float3 s = EwShapeAt(q);
    float inside = EwBelow(s.x);
    float interior = EwBelow(s.x + _EdgeWidth / _Texels);
    float offLine = EwBelow(s.x + _LineWidth / _Texels);
    float extent = (_EwShape.x > 2.5) ? max(_EwShape.z - _EwShape.y, 0.0001) : max(_EwShape.y, 0.0001);
    float filled = EwBelow(s.y - _EwState.x);
    float behind = EwBelow(s.y - _EwState.x + _FrontWidth / (_Texels * extent));
    float front = filled * (1.0 - behind);

    // the tiles repeat in metres on the map, so their texels never change size
    float2 uv = ts / _TileTexels;
    float2 gx = ddx(t) / _TileTexels;
    float2 gy = ddy(t) / _TileTexels;
    float2 uvEdge = float2((s.z > 0.5) ? -uv.x : uv.x, uv.y);
    fixed4 ground = tex2Dgrad(_GroundTex, uv, gx, gy);
    fixed4 fill = tex2Dgrad(_FillTex, uv, gx, gy);
    fixed4 edge = tex2Dgrad(_EdgeTex, uvEdge, gx, gy);

    fixed4 c = lerp(ground, fill, filled);
    c = lerp(c, fixed4(_FrontColor.rgb, 1.0), front * _FrontColor.a);
    c = lerp(c, edge, 1.0 - interior);
    c = lerp(c, fixed4(_LineColor.rgb, 1.0), (1.0 - offLine) * step(0.5, _LineWidth));

    // landing: every texel lights up, and the pattern still shows through
    c.rgb = lerp(c.rgb, _FlashColor.rgb, _EwState.y * _FlashMix);
    c.a = max(c.a, step(0.5, _EwState.y));

    // clearing: texels drop out in the order of the dither
    c.a *= step(EwBayer(floor(ts)), _EwState.z);
    c.a *= inside;
    return c;
}

#endif
