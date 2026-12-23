// Edenward - Inkbound Retro, for the ground, buildings and props (the art style guide's "environment outlines:
// mostly painted into textures"). It is Edenward/Inked's surface pass without the outline, so scenery can be
// batched: one small hand-inked texture with crisp square texels, times the shadow painted into the vertex
// colours, times a restrained three-step light. The texture's alpha marks what glows.
//
// It receives the sun's shadows, so avatars still stand on the ground, and takes small lamps by the vertex.
// Single-pass stereo safe, so it works in VR.
Shader "Edenward/Scenery"
{
    Properties
    {
        _MainTex ("Texture, alpha glows", 2D) = "white" {}
        _GlowTint ("Glow tint, alpha how much", Color) = (1, 1, 1, 0)
        _Glow ("Glow strength", Range(0, 3)) = 1.1
        _Floor ("Darkest a lit face gets", Range(0, 1)) = 0.42
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" }

        Pass
        {
            Name "SURFACE"
            Tags { "LightMode" = "ForwardBase" }

            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #pragma multi_compile_instancing
            #pragma multi_compile_fwdbase nolightmap nodirlightmap nodynlightmap
            #include "UnityCG.cginc"
            #include "Lighting.cginc"
            #include "AutoLight.cginc"

            sampler2D _MainTex;
            float4 _MainTex_ST;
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
                half3 around : TEXCOORD2;
                half3 sun : TEXCOORD3;
                SHADOW_COORDS(4)
                UNITY_VERTEX_OUTPUT_STEREO
            };

            v2f vert(appdata v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_OUTPUT(v2f, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = TRANSFORM_TEX(v.uv, _MainTex);
                o.paint = v.colour.rgb;
                // every corner of a facet has the facet's normal, so this is one flat light a facet
                half3 n = normalize(UnityObjectToWorldNormal(v.normal));
                half facing = dot(n, normalize(_WorldSpaceLightPos0.xyz + float3(0, 0.0001, 0))) * 0.5 + 0.5;
                half band = facing > 0.62 ? 1.0 : (facing > 0.34 ? 0.84 : 0.68);
                o.around = max(0, ShadeSH9(half4(n, 1)));
                #ifdef VERTEXLIGHT_ON
                    float3 world = mul(unity_ObjectToWorld, v.vertex).xyz;
                    o.around += Shade4PointLights(unity_4LightPosX0, unity_4LightPosY0, unity_4LightPosZ0,
                        unity_LightColor[0].rgb, unity_LightColor[1].rgb, unity_LightColor[2].rgb, unity_LightColor[3].rgb,
                        unity_4LightAtten0, world, n);
                #endif
                o.sun = _LightColor0.rgb * band;
                TRANSFER_SHADOW(o);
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
                half shadow = SHADOW_ATTENUATION(i);
                half3 light = clamp(i.around + i.sun * lerp(0.55, 1, shadow), _Floor, 1.15);
                half3 surface = t.rgb * i.paint * light;
                half3 tinted = lerp(t.rgb, dot(t.rgb, half3(0.3, 0.59, 0.11)) * 1.3 * _GlowTint.rgb, _GlowTint.a);
                return fixed4(lerp(surface, tinted * _Glow, t.a), 1);
            }
            ENDCG
        }

        // what the shadow map and the depth texture are drawn with
        UsePass "Legacy Shaders/VertexLit/SHADOWCASTER"
    }
    FallBack Off
}
