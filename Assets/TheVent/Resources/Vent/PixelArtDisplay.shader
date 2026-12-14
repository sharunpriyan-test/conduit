Shader "The Vent/Pixel Art Display"
{
    Properties { _MainTex ("Scene", 2D) = "black" {} }
    SubShader
    {
        Cull Off ZWrite Off ZTest Always
        Pass
        {
            CGPROGRAM
            #pragma target 3.0
            #pragma vertex vert_img
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            float4 _MainTex_TexelSize;
            float _Clock, _Stress, _Fidelity, _Damage, _Cold, _Mist;

            float luma(float3 c) { return dot(c, float3(.24, .65, .11)); }

            // A quiet 4x4 ordered pattern tied to the pixel grid, never to the frame clock.
            float threshold(float2 p)
            {
                float2 lo = frac(p * .5) * 2;
                float2 hi = frac(floor(p * .5) * .5) * 2;
                return (8 * abs(lo.x - lo.y) + 4 * lo.y + 2 * abs(hi.x - hi.y) + hi.y - 7.5) / 16;
            }

            float4 frag(v2f_img i) : SV_Target
            {
                float2 stepUV = abs(_MainTex_TexelSize.xy);
                float2 cell = floor(i.uv * _MainTex_TexelSize.zw);
                float2 uv = (cell + .5) * stepUV;
                float2 p = uv * 2 - 1;
                float rim = smoothstep(.28, 1.65, dot(p, p));
                float signal = saturate(_Stress) * _Fidelity;
                uv.x += round(sin(floor(cell.y / 5) * 2.31 + floor(_Clock * 14)) * 2 * signal * smoothstep(1, 6, min(cell.x, _MainTex_TexelSize.z - 1 - cell.x))) * stepUV.x;

                float3 source = tex2D(_MainTex, uv).rgb;
                float left = luma(tex2D(_MainTex, uv - float2(stepUV.x,0)).rgb);
                float right = luma(tex2D(_MainTex, uv + float2(stepUV.x,0)).rgb);
                float up = luma(tex2D(_MainTex, uv + float2(0,stepUV.y)).rgb);
                float down = luma(tex2D(_MainTex, uv - float2(0,stepUV.y)).rgb);
                float y = sqrt(luma(source));
                float hi = sqrt(max(max(left,right),max(up,down)));
                float lo = sqrt(min(min(left,right),min(up,down)));
                // Ink only the shaded side. The light-facing edge keeps its one-pixel glint.
                float ink = smoothstep(.043,.19,hi - y);
                float glint = smoothstep(.044,.22,y - lo) * (1 - ink);
                float3 c = LinearToGammaSpace(source);
                float lum = luma(c);
                float3 dye = c - lum;
                float warm = saturate((c.r - c.b) * 6);
                float pigment = saturate(max(abs(dye.r), max(abs(dye.g), abs(dye.b))) * 8);
                float tone = lum * (1.30 - .30 * lum);
                tone = tone * (1 - rim * (.40 + .18 * signal)) * (1 - .46 * ink) + .054 * glint;
                float pattern = threshold(cell);
                tone = floor(saturate(tone + pattern * .019) * 24 + .5) / 24;

                // Steel and plum in the shadows, warm porcelain on skin and lamp highlights.
                float3 dark = float3(.041,.039,.068);
                float3 middle = lerp(float3(.409,.452,.512),float3(.535,.405,.383),warm);
                float3 high = float3(1,.908,.818);
                float3 paint = lerp(dark,middle,saturate(tone * 2));
                paint = lerp(paint,high,saturate(tone * 2 - 1));
                float3 stain = dye * lerp(.25,1.06,pigment) * (1 - ink * .48) * (1 - rim * .32);
                // Keep warm midtones peach under the green fixtures. Leave strongly red signals alone.
                float peach = warm * smoothstep(.19,.54,tone) * (1 - smoothstep(.12,.30,c.r - c.g));
                float3 flesh = lerp(float3(.31,.168,.174),float3(1,.793,.686),saturate((tone - .25) * 1.5));
                paint = lerp(paint + round(stain * 24) / 24, flesh, .80 * peach);
                float warning = saturate(max(c.r - c.g, (c.g - c.r) * .56) * 3.4);
                float chill = saturate(_Cold) * (1 - .92 * warning);
                paint = lerp(paint,paint * float3(.66,.90,1.13) + rim * float3(.04,.08,.15),chill);
                float dew = step(.30,pattern) * .13 + .20;
                paint = lerp(paint,float3(.68,.72,.78),_Mist * rim * dew * _Fidelity);
                float3 impact = paint * float3(.91,.45,.40) + float3(.24 + .17 * rim,.025,.025);
                paint = lerp(paint,impact,saturate(_Damage));
                return float4(GammaToLinearSpace(saturate(paint)),1);
            }
            ENDCG
        }
    }
}
