// Milestone 23: the CRT picture. URP's FullScreenPassRendererFeature (Feel/CrtScreenFeature) runs it on the Renderer2D after
// post-processing: the game's image is bent like a tube's and cut into a rounded box with a black bezel, bright glyphs bleed a
// little sideways along their scanline, and a touch of static plays over the dark court. The scanlines, the grille, the glass
// falloff, the rolling band and the flicker are the glass's (CrtGlass.shader), laid over this picture and the UI alike.
Shader "GlyphWar/CrtScreen"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" }
        ZWrite Off ZTest Always Cull Off Blend Off

        Pass
        {
            Name "CrtPicture"

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"
            #include "CrtCommon.hlsl"

            // How much a bright glyph lifts the darker pixels beside it (x strength), and their reach in pixels.
            #define BLEED 0.5
            #define BLEED_NEAR 1.5
            #define BLEED_FAR 3.5
            // The static's size in linear light (x strength): a few 1/255 steps on the near-black court, nothing on a glyph.
            #define STATIC 0.0045

            float3 Fetch(float2 uv)
            {
                return SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, uv).rgb;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float2 uv = input.texcoord;
                if (_GlyphCrtParams.w < 0.5) return half4(Fetch(uv), 1.0);

                float s = _GlyphCrtParams.x;
                float2 p = CrtWarp(uv * 2.0 - 1.0);
                float inside = CrtInside(CrtEdgeDistance(p));
                if (inside <= 0.0) return half4(0.0, 0.0, 0.0, 1.0);

                float2 puv = p * 0.5 + 0.5;
                float tx = _GlyphCrtScreen.z;
                float3 col = Fetch(puv);
                float3 nearPair = Fetch(puv + float2(tx * BLEED_NEAR, 0.0)) + Fetch(puv - float2(tx * BLEED_NEAR, 0.0));
                float3 farPair = Fetch(puv + float2(tx * BLEED_FAR, 0.0)) + Fetch(puv - float2(tx * BLEED_FAR, 0.0));
                float3 spill = nearPair * 0.3 + farPair * 0.12;
                col += max(spill - col, 0.0) * (BLEED * s);

                float n = CrtHash(floor(input.positionCS.xy) + frac(_GlyphCrtParams.y * 3.17) * 917.0) - 0.5;
                col = max(col + n * (STATIC * s), 0.0);
                return half4(col * inside, 1.0);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
