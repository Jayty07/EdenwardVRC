// Edenward - the telegraph shader, first version (design document, sections 6 and 10).
//
// This is a projector shader. A Unity Projector above the telegraph looks straight down and draws
// this material onto the ground under it, so the telegraph lies exactly on whatever is there: flat
// ground, rolling ground or a slope. The picture is laid out on the map, as a hit test is, so a
// telegraph covers the same ground whatever the ground's height. On a slope its texels are longer
// down the slope: 1.41 times at 45 degrees. Ground steeper than Steepest Ground is left clear, so
// a wall beside a telegraph is not smeared.
//
// The projector's Ignore Layers decide what receives it. EwProvingGroundBuilder sets it to the
// Default and Environment layers only, so players, avatars and enemies are never painted.
//
// A material holds one telegraph in play: EwTelegraphs sets the tiles and widths of its source
// (enemy, your own, ally or heal), and _EwShape, _EwBox and _EwState, on the material of the
// projector it uses. The picture itself is in EwTelegraphCore.cginc.
//
// Projectors exist only in Unity's Built-in render pipeline. If VRChat moves to another pipeline,
// this file is what changes, and the picture in EwTelegraphCore.cginc carries over.
Shader "Edenward/Telegraph"
{
    Properties
    {
        [NoScaleOffset] _EdgeTex ("Edge tile", 2D) = "white" {}
        [NoScaleOffset] _GroundTex ("Ground tile", 2D) = "white" {}
        [NoScaleOffset] _FillTex ("Fill tile", 2D) = "white" {}
        _Texels ("Texels per metre", Float) = 16
        _TileTexels ("Texels along a tile's side", Float) = 32
        _EdgeWidth ("Edge width in texels", Float) = 2
        _LineWidth ("Outline width in texels (0 for none)", Float) = 0
        _FrontWidth ("Fill front width in texels", Float) = 1
        _LineColor ("Outline colour", Color) = (1, 1, 1, 1)
        _FrontColor ("Fill front colour", Color) = (1, 1, 1, 1)
        _FlashColor ("Flash colour", Color) = (1, 1, 1, 1)
        _FlashMix ("Flash strength", Range(0, 1)) = 0.8
        _SteepLimit ("Steepest ground (upward part of its normal)", Range(0, 1)) = 0.35
        _Bias ("Depth bias (further below zero draws on top)", Float) = -1
        // Per telegraph. The values here are what a bare material shows: a 2 m circle, 60% filled.
        [HideInInspector] _EwShape ("shape, a, b", Vector) = (0, 2, 0, 0)
        [HideInInspector] _EwBox ("projector width, length, forward offset", Vector) = (12, 12, 0, 0)
        [HideInInspector] _EwState ("fill, flash, strength", Vector) = (0.6, 0, 1, 0)
    }
    SubShader
    {
        Tags { "Queue" = "Transparent" "IgnoreProjector" = "True" }

        Pass
        {
            ZWrite On
            ZTest LEqual
            Offset [_Bias], [_Bias]
            AlphaToMask On

            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"
            #include "EwTelegraphCore.cginc"

            float4x4 unity_Projector;        // object space to the projector's picture: 0 to 1 across its frustum
            float4x4 unity_ProjectorClip;    // object space to the projector's depth: 0 at its near plane, 1 at its far plane
            float4 _EwBox;                   // x, y: the frustum's width and length in metres.  z: how far forward of the telegraph's origin its centre is
            float _SteepLimit;

            struct appdata
            {
                float4 vertex : POSITION;
                float3 normal : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float2 p : TEXCOORD0;        // metres in the telegraph's own space: x to the right, y forward from the origin
                float2 side : TEXCOORD1;     // x: depth in the projector, 0 to 1.  y: the upward part of the ground's normal
                UNITY_VERTEX_OUTPUT_STEREO
            };

            v2f vert (appdata v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_OUTPUT(v2f, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.pos = UnityObjectToClipPos(v.vertex);
                // The projector is orthographic, so w is constant and the division can stay here.
                float4 picture = mul(unity_Projector, v.vertex);
                float4 along = mul(unity_ProjectorClip, v.vertex);
                o.p = (picture.xy / picture.w - 0.5) * _EwBox.xy + float2(0.0, _EwBox.z);
                o.side = float2(along.x / along.w, UnityObjectToWorldNormal(v.normal).y);
                return o;
            }

            fixed4 frag (v2f i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                fixed4 c = EwTelegraphColour(i.p);
                // only between the projector's planes, and only on ground that faces up enough
                float keep = min(min(i.side.x, 1.0 - i.side.x), i.side.y - _SteepLimit);
                clip(min(keep, c.a - 0.02));
                return c;
            }
            ENDCG
        }
    }
    FallBack Off
}
