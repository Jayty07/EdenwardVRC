// Edenward - Inkbound Retro, for weapons and other things that carry silhouette ink (the art style guide's
// "strong outlines on characters, weapons, enemies and important interactable objects").
//
// The first pass draws the surface: a small hand-inked texture with crisp square texels, times the shadow
// painted into the vertex colours, times a restrained three-step light. The texture's alpha marks what glows.
// The second pass draws the outline: the model again, pushed outward and seen from the inside, in ink.
//
// The push needs a normal that is shared by every face at a corner, or a hard-edged model's outline splits
// open there. EwWeaponBuilder works that out and stores it in the fourth texture coordinate.
// Single-pass stereo safe, so it works in VR.
Shader "Edenward/Inked"
{
    Properties
    {
        _MainTex ("Texture, alpha glows", 2D) = "white" {}
        _GlowTint ("Glow tint, alpha how much", Color) = (1, 1, 1, 0)
        _Glow ("Glow strength", Range(0, 3)) = 1.25
        _Floor ("Darkest a lit face gets", Range(0, 1)) = 0.42
        _InkColour ("Ink", Color) = (0.102, 0.071, 0.125, 1)
        _InkWide ("Ink width for each metre away", Range(0, 0.02)) = 0.0034
        _InkMin ("Thinnest ink, metres", Range(0, 0.01)) = 0.0011
        _InkMax ("Thickest ink, metres", Range(0, 0.05)) = 0.014
    }

    SubShader
    {
        // the outline's normals are in the model's own space, so batching must not move the corners
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" "DisableBatching" = "True" }

        Pass
        {
            Name "SURFACE"
            Tags { "LightMode" = "ForwardBase" }
            // cuffs and straps are open tubes, and their insides show
            Cull Off

            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #pragma multi_compile_instancing
            #include "UnityCG.cginc"
            #include "Lighting.cginc"

            sampler2D _MainTex;
            float4 _MainTex_TexelSize;
            half4 _GlowTint;
            half _Glow;
            half _Floor;

            struct appdata
            {
                float4 vertex : POSITION;
                float3 normal : NORMAL;
                float2 uv : TEXCOORD0;
                half4 colour : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
                half3 paint : TEXCOORD1;
                half3 light : TEXCOORD2;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            v2f vert(appdata v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_OUTPUT(v2f, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                o.paint = v.colour.rgb;
                // every corner of a facet has the facet's normal, so this is one flat light a facet
                half3 n = normalize(UnityObjectToWorldNormal(v.normal));
                half facing = dot(n, normalize(_WorldSpaceLightPos0.xyz + float3(0, 0.0001, 0))) * 0.5 + 0.5;
                half band = facing > 0.62 ? 1.0 : (facing > 0.34 ? 0.84 : 0.68);
                half3 around = max(0, ShadeSH9(half4(n, 1)));
                o.light = clamp(around + _LightColor0.rgb * band, _Floor, 1.15);
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                // section 6's anti-aliased point sampling: square texels, one screen pixel of blend between them
                float2 texel = i.uv * _MainTex_TexelSize.zw;
                float2 wide = clamp(fwidth(texel), 1e-5, 1);
                float2 at = texel - 0.5 * wide;
                float2 uv = (floor(at) + 0.5 + smoothstep(1 - wide, 1, frac(at))) * _MainTex_TexelSize.xy;
                half4 t = tex2Dgrad(_MainTex, uv, ddx(i.uv), ddy(i.uv));
                half3 surface = t.rgb * i.paint * i.light;
                half3 tinted = lerp(t.rgb, dot(t.rgb, half3(0.3, 0.59, 0.11)) * 1.3 * _GlowTint.rgb, _GlowTint.a);
                return fixed4(lerp(surface, tinted * _Glow, t.a), 1);
            }
            ENDCG
        }

        Pass
        {
            Name "INK"
            Cull Front

            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #pragma multi_compile_instancing
            #include "UnityCG.cginc"

            fixed4 _InkColour;
            float _InkWide;
            float _InkMin;
            float _InkMax;

            struct appdata
            {
                float4 vertex : POSITION;
                float3 outward : TEXCOORD3;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            v2f vert(appdata v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_OUTPUT(v2f, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                float3 world = mul(unity_ObjectToWorld, float4(v.vertex.xyz, 1)).xyz;
                float3 n = UnityObjectToWorldNormal(v.outward);
                // the line keeps about the same width on screen near the hand, and thins out far away
                float width = clamp(distance(world, _WorldSpaceCameraPos) * _InkWide, _InkMin, _InkMax);
                o.pos = UnityWorldToClipPos(world + n * width);
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                return _InkColour;
            }
            ENDCG
        }
    }
    FallBack Off
}
