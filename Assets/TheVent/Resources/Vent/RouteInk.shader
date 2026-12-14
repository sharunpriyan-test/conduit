Shader "The Vent/Route Ink"
{
    Properties { _MainTex ("Font", 2D) = "white" {} }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" }
        Cull Back ZWrite Off ZTest Always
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
            UNITY_DECLARE_DEPTH_TEXTURE(_DuctDepth);
            float4 _DuctViewport;
            struct glyph { float4 vertex : POSITION; float2 uv : TEXCOORD0; fixed4 color : COLOR; };
            struct drawing { float4 vertex : SV_POSITION; float2 uv : TEXCOORD0; float4 screen : TEXCOORD1; fixed4 color : COLOR; };
            drawing vert(glyph v)
            {
                drawing o;
                o.vertex = UnityObjectToClipPos(v.vertex);
                o.screen = ComputeScreenPos(o.vertex);
                o.uv = v.uv;
                o.color = v.color;
                return o;
            }
            fixed4 frag(drawing i) : SV_Target
            {
                // Test the real scene depth, including actors, shutters and plate rims.
                // The overlay camera has the same projection and clipping planes as the world.
                float2 uv = i.screen.xy / i.screen.w * _DuctViewport.xy;
                float wall = LinearEyeDepth(SAMPLE_DEPTH_TEXTURE(_DuctDepth, uv));
                float z = i.screen.w;
                float epsilon = min(.018, .002 + .65 * (abs(ddx(z)) + abs(ddy(z))) * _DuctViewport.z);
                clip(wall - z + epsilon);
                float2 off = abs(_MainTex_TexelSize.xy) * .68;
                half ink = tex2D(_MainTex, i.uv).a;
                half rim = max(max(tex2D(_MainTex,i.uv+off).a,tex2D(_MainTex,i.uv-off).a),
                               max(tex2D(_MainTex,i.uv+float2(off.x,-off.y)).a,tex2D(_MainTex,i.uv+float2(-off.x,off.y)).a));
                ink = saturate(ink * 1.32 + rim * .17);
                half fade = 1 - smoothstep(3.2, 5.5, z);
                return fixed4(lerp(.004, i.color.rgb, smoothstep(.07,.68,ink)), saturate(ink + rim * .55) * fade * i.color.a);
            }
            ENDCG
        }
    }
}
