// Edenward - the additive particle shader (design document, section 6's shader set: "Particles:
// dithered and additive variants"). It adds light: flashes, glows, sparks, beams and rings.
//
// The texture is four masks, not a picture (Tools/fx/make_textures.py):
//   red the core, green the body, blue an ink line this shader does not draw, alpha how solid.
// The body takes _Tint and the core burns toward _Core while the particle is young: the particle's
// own colour carries its heat in red, 1 when it is born and falling as it ages, and its fade in
// alpha. EwFx sets _Tint and _Core on each renderer, so one texture serves every class.
//
// Drawn after the telegraphs so a spark in the air is never painted over by the shape on the
// ground behind it. Ground sprites use a copy of the material with an earlier queue, so the
// telegraph always draws on top of them (section 10: telegraphs draw above ground effects).
// Single-pass stereo safe.
Shader "Edenward/Particle Additive"
{
    Properties
    {
        _MainTex ("Masks: core, body, ink, alpha", 2D) = "white" {}
        _Tint ("Colour", Color) = (1, 0.77, 0.18, 1)
        _Core ("Core colour", Color) = (1, 1, 1, 1)
    }

    SubShader
    {
        Tags
        {
            "Queue" = "Transparent+10"
            "IgnoreProjector" = "True"
            "RenderType" = "Transparent"
            "PreviewType" = "Plane"
        }

        Cull Off
        Lighting Off
        ZWrite Off
        Blend One One

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 2.0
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

            fixed4 frag(v2f i) : SV_Target
            {
                fixed4 masks = tex2D(_MainTex, i.texcoord);
                fixed heat = i.color.r;
                fixed3 colour = lerp(_Tint.rgb, _Core.rgb, saturate(masks.r * (0.35 + heat)));
                fixed strength = masks.a * max(masks.g, masks.r) * i.color.a;
                return fixed4(colour * strength, 1);
            }
            ENDCG
        }
    }
}
