// Milestone 23: the CRT's glass, drawn by one full-screen RawImage on a canvas above every other (Feel/CrtScreen). A 2x
// multiply (the colour it returns, doubled, scales what's under it), so it lays the same screen over the bent picture and the
// flat UI: fine scanlines, an RGB aperture grille, a falloff into the rounded black bezel (the same edge the picture is cut
// to), a gentle vignette, a faint rolling band and a flicker. URP draws Screen Space Overlay canvases after its last
// full-screen pass, so the UI can only get its share of the TV this way; it isn't bent, so it stays crisp and clicks land
// where it's drawn.
Shader "GlyphWar/CrtGlass"
{
    Properties
    {
        [PerRendererData] _MainTex ("Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1, 1, 1, 1)
        // The glass: a 2x multiply (DstColor, SrcColor). The bezel's lip (_Lip 1): added light (One, One).
        [Enum(UnityEngine.Rendering.BlendMode)] _SrcBlend ("Source blend", Float) = 2
        [Enum(UnityEngine.Rendering.BlendMode)] _DstBlend ("Destination blend", Float) = 3
        _Lip ("The bezel's lip (0 = the glass)", Float) = 0
    }

    SubShader
    {
        Tags { "Queue" = "Overlay" "IgnoreProjector" = "True" "RenderType" = "Transparent" "PreviewType" = "Plane" }
        Cull Off
        Lighting Off
        ZWrite Off
        ZTest [unity_GUIZTestMode]
        Blend [_SrcBlend] [_DstBlend], Zero One

        Pass
        {
            Name "CrtGlass"

            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0

            #include "UnityCG.cginc"
            #include "CrtCommon.hlsl"

            // Scanline depth, grille strength, the vignette, the band and the flicker (x strength); the rim's falloff into
            // the bezel (of the height) and how dark it gets right at the edge (the bezel's shape doesn't change with strength).
            #define SCAN_DEPTH 0.7
            #define GRILLE 0.2
            #define VIGNETTE 0.15
            #define BAND 0.05
            #define BAND_SECONDS 7.5
            #define FLICKER 0.016
            #define RIM_WIDTH 0.035
            #define RIM_DARK 0.55
            // The lip: a faint line of light on the bezel just outside the picture's edge, so the screen's shape reads.
            #define LIP_COLOR float3(0.016, 0.018, 0.026)
            #define LIP_PX 2.4

            float _Lip;

            struct appdata_t
            {
                float4 vertex : POSITION;
                float2 texcoord : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct v2f
            {
                float4 vertex : SV_POSITION;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            v2f vert(appdata_t v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.vertex = UnityObjectToClipPos(v.vertex);
                o.uv = v.texcoord;
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                if (_Lip > 0.5)
                {
                    if (_GlyphCrtParams.w < 0.5) return fixed4(0.0, 0.0, 0.0, 0.0); // adds nothing
                    float px1 = _GlyphCrtScreen.y / 720.0;
                    float out1 = -CrtEdgeDistance(CrtWarp(i.uv * 2.0 - 1.0)) / (LIP_PX * px1) - 1.0;
                    float lip = out1 > -1.0 ? exp(-out1 * out1) : 0.0;
                    return fixed4(LIP_COLOR * lip, 0.0);
                }
                if (_GlyphCrtParams.w < 0.5) return fixed4(0.5, 0.5, 0.5, 1.0); // x1: nothing changes

                float s = _GlyphCrtParams.x;
                float2 p = CrtWarp(i.uv * 2.0 - 1.0);
                float d = CrtEdgeDistance(p);
                float inside = CrtInside(d);

                // The glass: dark right at the rounded edge, clear a few percent in; a gentle round vignette.
                float rim = smoothstep(0.0, RIM_WIDTH * _GlyphCrtScreen.y, d);
                float shade = lerp(1.0 - RIM_DARK, 1.0, rim);
                float vignette = 1.0 - VIGNETTE * s * saturate(dot(p, p) * 0.5);

                // Scanlines: a whole number of pixels apart (no moiré), the average brightness kept.
                float period = max(_GlyphCrtParams.z, 2.0);
                float2 px = floor(i.vertex.xy);
                float phase = frac((px.y + 0.5) / period);
                float depth = SCAN_DEPTH * s;
                float scan = (1.0 - depth * (0.5 - 0.5 * cos(6.2831853 * phase))) / (1.0 - 0.5 * depth);

                // Aperture grille: vertical red / green / blue stripes, a third of a scanline wide (at least a pixel).
                float stripe = max(1.0, floor(period / 3.0 + 0.5));
                float k = fmod(floor(px.x / stripe), 3.0);
                float3 m = float3(k < 0.5, abs(k - 1.0) < 0.5, k > 1.5);
                float a = GRILLE * s;
                float3 grille = (1.0 - a) + 3.0 * a * m;

                // A faint brighter band rolling up the screen, and a flicker.
                float t = _GlyphCrtParams.y;
                float b = frac(i.uv.y - t / BAND_SECONDS) - 0.5;
                float roll = 1.0 + BAND * s * exp(-b * b * 80.0);
                float flicker = 1.0 + FLICKER * s * (CrtHash(float2(floor(t * 30.0), 7.0)) - 0.5);

                float3 mult = scan * grille * (shade * vignette * roll * flicker * inside);
                return fixed4(saturate(mult * 0.5), 1.0);
            }
            ENDCG
        }
    }
    Fallback Off
}
