// Edenward - a screen effect: a frame of colour round the edge of the view that says an important
// buff or debuff is on (design document, section 19). It is drawn on a large quad that follows the
// head, and it works out its shape from where each pixel is on the screen, so it fits any field of
// view and both eyes in VR. Hard bands and a drifting hatch, never a soft gradient: the interface
// has none. Drawn just before the transparent queue, so the display and combat text stay clean
// on top of it. Single-pass stereo safe.
Shader "Edenward/Screen Effect"
{
    Properties
    {
        _Color ("Colour, and strength in alpha", Color) = (0.91, 0.22, 0.18, 0.5)
        _Shape ("Inner edge 0-1, bands, hatch 0-1, hatch drift", Vector) = (0.6, 3, 0, 0)
    }

    SubShader
    {
        Tags
        {
            "Queue" = "Transparent-10"
            "IgnoreProjector" = "True"
            "RenderType" = "Transparent"
            "PreviewType" = "Plane"
        }

        Cull Off
        Lighting Off
        ZWrite Off
        ZTest Always
        Blend SrcAlpha OneMinusSrcAlpha

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 2.0
            #include "UnityCG.cginc"

            struct appdata_t
            {
                float4 vertex : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct v2f
            {
                float4 vertex : SV_POSITION;
                float4 screen : TEXCOORD0;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            fixed4 _Color;
            float4 _Shape;

            v2f vert(appdata_t v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.vertex = UnityObjectToClipPos(v.vertex);
                // 0 to 1 across this eye's own view, in every stereo mode
                o.screen = ComputeNonStereoScreenPos(o.vertex);
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float2 uv = i.screen.xy / i.screen.w;
                float2 c = uv * 2.0 - 1.0;
                // how far toward the edge of the view: between a square and a circle, 1 in the corners
                float d = max(abs(c.x), abs(c.y)) * 0.6 + length(c) * 0.2828;
                float e = saturate((d - _Shape.x) / max(1.0 - _Shape.x, 0.001));
                float bands = max(_Shape.y, 1.0);
                e = ceil(e * bands) / bands;
                float lines = step(0.5, frac((uv.x + uv.y) * 60.0 + _Time.y * _Shape.w));
                e *= lerp(1.0, 0.5 + 0.5 * lines, saturate(_Shape.z));
                return fixed4(_Color.rgb, _Color.a * e);
            }
            ENDCG
        }
    }
}
