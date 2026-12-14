Shader "The Vent/ASCII Display"
{
    Properties
    {
        _MainTex ("Scene", 2D) = "black" {}
        _GlyphAtlas ("ASCII glyphs", 2D) = "black" {}
    }
    SubShader
    {
        Cull Off ZWrite Off ZTest Always
        CGINCLUDE
            #include "UnityCG.cginc"
            sampler2D _MainTex, _GlyphAtlas;
            float4 _Cells, _MainTex_TexelSize;
            float _Clock, _Stress, _Fidelity, _Damage, _Cold, _Mist;
            static const half3 LUMA = half3(0.2126, 0.7152, 0.0722);
            static const float TONE_GLYPHS = 48.0;

            float2 cameraSample(float2 cell, out float radius)
            {
                float2 sampleUV = (cell + .5) * _Cells.zw;
                float2 p = sampleUV * 2 - 1;
                radius = dot(p, p);
                // Keep the undistorted FOV. Phase out shake before it can drag an edge texel inward.
                float freeSpace = min(sampleUV.x, 1 - sampleUV.x);
                sampleUV.x += sin(cell.y * 1.15 + _Clock * 11.0) *
                    (.004 * saturate(_Stress * _Fidelity) * smoothstep(.006, .042, freeSpace));
                return sampleUV;
            }

            half4 encodeCell(float2 cell, half3 scene, float radius, half2 slope)
            {
                half vignette = smoothstep(0.24, 1.55, radius);
                half luma = dot(scene, LUMA);
                half level = saturate((sqrt(max(0, luma)) - .012) * 1.34);
                level *= 1 - vignette * .24;
                float2 glass = cell * float2(.28,.33);
                float2 drop = frac(glass) - .5;
                float seed = frac(dot(floor(glass),float2(.61803,.3871)));
                float beads = saturate(1 - dot(drop,drop) * 9) * step(.69,seed);
                level += _Mist * vignette * (.052 + beads * .12) * _Fidelity;

                half3 sourceTint = sqrt(saturate(scene));
                half warm = saturate((sourceTint.r - sourceTint.g) * 3.4);
                half green = smoothstep(.055, .21, sourceTint.g - max(sourceTint.r, sourceTint.b));
                half signal = saturate(max(warm, max(green, (sourceTint.g - sourceTint.r) * 1.9)));
                level = saturate(level + signal * .12);
                // Shift the ink, preserving the difference between lit surfaces and shadows.
                half chill = saturate(_Cold) * (1 - signal * .92);
                half hit = saturate(_Damage);
                level = saturate(level + chill * .10 * vignette + hit * (.055 + .095 * vignette));
                half3 phosphor = lerp(half3(.49,.72,.60), sourceTint, .65);
                phosphor = lerp(phosphor, half3(1,.25,.12), warm * .88);
                phosphor = lerp(phosphor, half3(.09,1,.22), green);
                phosphor = lerp(phosphor, phosphor * half3(.66,.90,1.13) + half3(.01,.055,.18), chill);
                phosphor = lerp(phosphor, phosphor * half3(.91,.45,.40) + half3(.42,.025,.025), hit);

                // Dither the tone once per character, using its screen cell as the stable seed.
                float2 bit = frac(cell * 0.5) * 2;
                float threshold = (bit.x * 2 + bit.y * 3 - bit.x * bit.y * 4) * 0.25;
                float glyph = min(TONE_GLYPHS - 1, floor(level * (TONE_GLYPHS - 1) + threshold));

                if (luma > .0004) glyph = max(1.0, glyph);
                half2 direction = abs(slope);
                half contrast = max(direction.x, direction.y);
                if (contrast > .008 + luma * .28 && level > .042 && level < .92)
                {
                    // ASCII strokes follow the tangent of the strongest luminance change.
                    float contour = slope.x * slope.y < 0 ? 2.0 : 3.0;
                    if (direction.x > direction.y * 1.75) contour = 1.0;
                    if (direction.y > direction.x * 1.75) contour = 0.0;
                    glyph = TONE_GLYPHS + contour;
                    level = max(.36, saturate(level + min(.23, contrast * .75)));
                }

                half strength = .12 + 1.65 * sqrt(level);
                // A red floodlight can otherwise flatten all six moving vanes to the same ink.
                strength *= lerp(1, .18 + 1.18 * level, warm);
                return half4(phosphor * strength, glyph * (1.0 / 255.0));
            }

            half4 drawGlyph(float2 glyphUV, half4 cellColor)
            {
                float index = floor(cellColor.a * 255.0 + 0.5);
                float row = floor(index * 0.125);
                float2 tile = float2(index - row * 8.0, row);
                float2 atlasUV = (tile * float2(12, 18) + 0.5 + glyphUV * float2(11, 17)) / float2(96, 144);
                half ink = tex2Dlod(_GlyphAtlas, float4(atlasUV, 0, 0)).r;
                return half4(half3(.0018, .0032, .0024) + cellColor.rgb * ink, 1);
            }

            half4 sampleCell(float2 cell)
            {
                float radius;
                float2 uv = cameraSample(cell, radius);
                float2 margin = abs(_MainTex_TexelSize.xy) * .5;
                uv = clamp(uv, margin, 1 - margin);
                // Shrink the triangle at the boundary, including at the lowest scene resolution.
                float2 spread = min(_Cells.zw * .46, max(0, min(uv, 1 - uv) - margin));
                half3 top = tex2D(_MainTex, uv + float2(0, spread.y)).rgb;
                half3 left = tex2D(_MainTex, uv + float2(-spread.x, -spread.y * 0.5)).rgb;
                half3 right = tex2D(_MainTex, uv + float2(spread.x, -spread.y * 0.5)).rgb;
                half3 scene = (top + left + right) * (1.0 / 3.0);
                half2 slope = half2(dot(right - left, LUMA), dot(top - (left + right) * 0.5, LUMA) * 1.33);
                return encodeCell(cell, scene, radius, slope);
            }

            half4 fragCells(v2f_img i) : SV_Target
            {
                return sampleCell(floor(i.uv * _Cells.xy));
            }

            half4 fragGlyphs(v2f_img i) : SV_Target
            {
                float2 grid = i.uv * _Cells.xy;
                float2 cell = floor(grid);
                half4 data = tex2D(_MainTex, (cell + 0.5) * _Cells.zw);
                return drawGlyph(grid - cell, data);
            }

            half4 fragDirect(v2f_img i) : SV_Target
            {
                float2 grid = i.uv * _Cells.xy;
                float2 cell = floor(grid);
                return drawGlyph(grid - cell, sampleCell(cell));
            }
        ENDCG
        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment fragCells
            #pragma target 3.0
            ENDCG
        }
        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment fragGlyphs
            #pragma target 3.0
            ENDCG
        }
        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment fragDirect
            #pragma target 3.0
            ENDCG
        }
    }
}
