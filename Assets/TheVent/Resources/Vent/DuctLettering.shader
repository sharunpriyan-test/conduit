Shader "The Vent/Duct Lettering"
{
    Properties { _MainTex ("Font Atlas", 2D) = "white" {} }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" }
        Cull Off
        ZWrite Off
        ZTest LEqual
        Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            float4 _MainTex_TexelSize;
            struct glyph { float4 vertex : POSITION; float2 uv : TEXCOORD0; fixed4 color : COLOR; };
            struct drawing { float4 vertex : SV_POSITION; float2 uv : TEXCOORD0; fixed4 color : COLOR; };
            drawing vert(glyph input)
            {
                drawing output;
                output.vertex = UnityObjectToClipPos(input.vertex);
                output.uv = input.uv;
                output.color = input.color;
                return output;
            }
            fixed4 frag(drawing input) : SV_Target
            {
                // Small scene buffers can miss an entire stroke with a single sample.
                // Estimate area coverage inside the glyph before the pixel palette is applied.
                float2 uv = input.uv;
                float2 limit = abs(_MainTex_TexelSize.xy) * 3;
                float2 dx = clamp(ddx(uv) * .24, -limit, limit);
                float2 dy = clamp(ddy(uv) * .24, -limit, limit);
                half alpha;
                if (_ScreenParams.y <= 336)
                    alpha = .25 * (tex2D(_MainTex,uv-dx-dy).a + tex2D(_MainTex,uv+dx-dy).a +
                                   tex2D(_MainTex,uv-dx+dy).a + tex2D(_MainTex,uv+dx+dy).a);
                else alpha = tex2D(_MainTex, uv).a;
                return fixed4(input.color.rgb, input.color.a * alpha);
            }
            ENDCG
        }
    }
}
