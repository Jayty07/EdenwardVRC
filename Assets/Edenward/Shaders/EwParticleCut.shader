// Edenward - the dithered particle shader (design document, section 6: "Dithered alpha-to-coverage
// in place of blended transparency where possible"; art style guide, section 9: hand-drawn impact
// sprites, sharp graphic sword trails). It draws solid, inked sprites: impact stars, slashes,
// smoke, debris, plus signs.
//
// The texture is four masks (Tools/fx/make_textures.py): red the core, green the body, blue the
// ink line, alpha how solid. A sprite fades by a dither over the screen's pixels and never by
// blending, so it writes depth, needs no sorting and costs no overdraw beyond its own pixels.
// EwFx sets _Tint and _Core on each renderer. Single-pass stereo safe.
Shader "Edenward/Particle Dithered"
{
    Properties
    {
        _MainTex ("Masks: core, body, ink, alpha", 2D) = "white" {}
        _Tint ("Colour", Color) = (1, 0.77, 0.18, 1)
        _Core ("Core colour", Color) = (1, 1, 1, 1)
        _Ink ("Ink colour", Color) = (0.1, 0.08, 0.14, 1)
    }

    SubShader
    {
        Tags
        {
            "Queue" = "AlphaTest+20"
            "IgnoreProjector" = "True"
            "RenderType" = "TransparentCutout"
            "PreviewType" = "Plane"
        }

        Cull Off
        Lighting Off
        ZWrite On

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #pragma multi_compile_instancing
            #include "UnityCG.cginc"

            struct appdata_t
            {
                float4 vertex : POSITION;
                fixed4 color : COLOR;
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

            sampler2D _MainTex;
            float4 _MainTex_ST;
            fixed4 _Tint;
            fixed4 _Core;
            fixed4 _Ink;

            v2f vert(appdata_t v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.vertex = UnityObjectToClipPos(v.vertex);
                o.texcoord = TRANSFORM_TEX(v.texcoord, _MainTex);
                o.color = v.color;
                return o;
            }

            // a 4 by 4 ordered dither: sixteen even steps between gone and solid
            float Dither(float2 pixel)
            {
                float2 p = fmod(floor(pixel), 4.0);
                float2 q = fmod(p, 2.0);
                float fine = q.x * 2.0 + q.y * 3.0 - q.x * q.y * 4.0;      // 0 2 / 3 1
                float2 r = floor(p * 0.5);
                float coarse = r.x * 2.0 + r.y * 3.0 - r.x * r.y * 4.0;
                return (fine * 4.0 + coarse + 0.5) / 16.0;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                fixed4 masks = tex2D(_MainTex, i.texcoord);
                clip(masks.a - 0.5);
                clip(i.color.a - Dither(i.vertex.xy));
                fixed heat = i.color.r;
                fixed3 colour = lerp(_Tint.rgb, _Core.rgb, saturate(masks.r * (0.35 + heat)));
                colour = lerp(colour, _Ink.rgb, masks.b);
                return fixed4(colour, 1);
            }
            ENDCG
        }
    }
}
