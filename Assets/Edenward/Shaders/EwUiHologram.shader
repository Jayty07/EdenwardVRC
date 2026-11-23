// Edenward - the tablet as a hologram, after Borderlands 2's menus: blue glass panels the world
// shows through, lit text and selections, hard scan lines, and a bright band that climbs the board.
//
// It is Unity's interface shader with one change to what comes out: anything drawn dark (the
// tablet's ink panels) becomes see-through glass in _Glass's colour, and anything drawn light
// (text, icons, the chosen tab) stays solid and lit. So every page keeps its layout and its
// colours and only the material changes. Text uses a second material with _Solid at 1, so dark
// text on a light chip is never turned to glass.
//
// The lines are measured in the board's own units, so they sit still on the board and do not swim
// as the head moves, in either eye. Hard bands and no soft gradient, as the rest of the interface.
// With the photosensitivity setting on, EwTablet sets _Motion to 0 and nothing on it moves.
// Single-pass stereo safe.
Shader "Edenward/UI Hologram"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1, 1, 1, 1)
        _Glass ("Glass colour, and how solid in alpha", Color) = (0.1, 0.36, 0.56, 0.7)
        _Solid ("1 for text: nothing turns to glass", Float) = 0
        _Lines ("Scan lines: one every x units, strength y", Vector) = (6, 0.22, 0, 0)
        _Sweep ("Climbing band: one every x units, speed y, width z, strength w", Vector) = (700, 0.12, 0.012, 0.35)
        _Motion ("1 moves, 0 still", Float) = 1
        _StencilComp ("Stencil Comparison", Float) = 8
        _Stencil ("Stencil ID", Float) = 0
        _StencilOp ("Stencil Operation", Float) = 0
        _StencilWriteMask ("Stencil Write Mask", Float) = 255
        _StencilReadMask ("Stencil Read Mask", Float) = 255
        _ColorMask ("Color Mask", Float) = 15
        [Toggle(UNITY_UI_ALPHACLIP)] _UseUIAlphaClip ("Use Alpha Clip", Float) = 0
    }

    SubShader
    {
        Tags
        {
            "Queue" = "Transparent"
            "IgnoreProjector" = "True"
            "RenderType" = "Transparent"
            "PreviewType" = "Plane"
            "CanUseSpriteAtlas" = "True"
        }

        Stencil
        {
            Ref [_Stencil]
            Comp [_StencilComp]
            Pass [_StencilOp]
            ReadMask [_StencilReadMask]
            WriteMask [_StencilWriteMask]
        }

        Cull Off
        Lighting Off
        ZWrite Off
        ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha
        ColorMask [_ColorMask]

        Pass
        {
            Name "Default"
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 2.0
            #include "UnityCG.cginc"
            #include "UnityUI.cginc"
            #pragma multi_compile_local _ UNITY_UI_CLIP_RECT
            #pragma multi_compile_local _ UNITY_UI_ALPHACLIP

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
                float4 worldPosition : TEXCOORD1;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            sampler2D _MainTex;
            fixed4 _Color;
            fixed4 _TextureSampleAdd;
            float4 _ClipRect;
            float4 _MainTex_ST;
            fixed4 _Glass;
            float _Solid;
            float4 _Lines;
            float4 _Sweep;
            float _Motion;

            v2f vert(appdata_t v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.worldPosition = v.vertex;
                o.vertex = UnityObjectToClipPos(o.worldPosition);
                o.texcoord = TRANSFORM_TEX(v.texcoord, _MainTex);
                o.color = v.color * _Color;
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                half4 colour = (tex2D(_MainTex, i.texcoord) + _TextureSampleAdd) * i.color;
                #ifdef UNITY_UI_CLIP_RECT
                colour.a *= UnityGet2DClipping(i.worldPosition.xy, _ClipRect);
                #endif

                // dark ink turns to glass; anything light stays as it was drawn
                half light = dot(colour.rgb, half3(0.299, 0.587, 0.114));
                half glass = saturate((0.4 - light) / 0.28) * (1.0 - _Solid);
                colour.rgb = lerp(colour.rgb, _Glass.rgb * 0.55 + colour.rgb * 0.6, glass);
                colour.a *= lerp(1.0, _Glass.a, glass);

                // scan lines across the board, darker on the glass than on what is lit
                float y = i.worldPosition.y;
                half band = step(0.5, frac(y / max(_Lines.x, 0.001)));
                colour.rgb *= 1.0 - _Lines.y * band * (0.35 + 0.65 * glass);

                // a thin bright band that climbs the board
                float climb = frac(y / max(_Sweep.x, 1.0) - _Time.y * _Sweep.y * _Motion);
                colour.rgb += _Glass.rgb * step(climb, _Sweep.z) * _Sweep.w * _Motion;

                #ifdef UNITY_UI_ALPHACLIP
                clip(colour.a - 0.001);
                #endif
                return colour;
            }
            ENDCG
        }
    }
}
