// Edenward - the light that throws the tablet into the air: a fan from the emitter under the board
// up to the board's lower edge. Borderlands 3's interface artists explained the projected look of
// the Borderlands menus with a device that projects them; this is that light. It is drawn on a
// plain interface picture and shaped here: narrow at the bottom, the board's width at the top,
// in hard bands that climb. Added to what is behind it, so it is light and never a solid thing.
// With the photosensitivity setting on, EwTablet sets _Motion to 0 and the bands stand still.
// Single-pass stereo safe.
Shader "Edenward/UI Holo Beam"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (0.3, 0.75, 1, 0.5)
        _Shape ("Half width at the bottom x and the top y, bands z, band speed w", Vector) = (0.05, 0.5, 9, 0.5)
        _Motion ("1 moves, 0 still", Float) = 1
    }

    SubShader
    {
        Tags
        {
            "Queue" = "Transparent"
            "IgnoreProjector" = "True"
            "RenderType" = "Transparent"
            "PreviewType" = "Plane"
        }

        Cull Off
        Lighting Off
        ZWrite Off
        Blend SrcAlpha One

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
                float4 color : COLOR;
                float2 texcoord : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct v2f
            {
                float4 vertex : SV_POSITION;
                fixed4 color : COLOR;
                float2 texcoord : TEXCOORD0;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            fixed4 _Color;
            float4 _Shape;
            float _Motion;

            v2f vert(appdata_t v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.vertex = UnityObjectToClipPos(v.vertex);
                o.texcoord = v.texcoord;
                o.color = v.color * _Color;
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float up = i.texcoord.y;
                float half_width = lerp(_Shape.x, _Shape.y, up);
                float inside = step(abs(i.texcoord.x - 0.5), half_width);
                // bands that climb from the emitter, stronger near it
                float band = step(0.5, frac(up * _Shape.z - _Time.y * _Shape.w * _Motion));
                float edge = step(half_width - 0.006, abs(i.texcoord.x - 0.5));
                float strength = inside * (0.25 + 0.3 * band + 0.6 * edge) * (1.0 - 0.75 * up);
                return fixed4(i.color.rgb, i.color.a * strength);
            }
            ENDCG
        }
    }
}
