Shader "Conduit/Flood surface"
{
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            struct v2f { float4 pos : SV_POSITION; float3 world : TEXCOORD0; float2 uv : TEXCOORD1; };
            v2f vert(appdata_base v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.world = mul(unity_ObjectToWorld, v.vertex).xyz;
                o.uv = v.texcoord.xy;
                return o;
            }
            half4 frag(v2f i) : SV_Target
            {
                float2 p = i.world.xz;
                float t = _Time.y;
                float drift = p.x * 19 + sin(p.y * 21 - t * 2) * .9 - t * 3;
                float ripples = sin(drift + sin(p.x * 8 + p.y * 12 + t)) + .53 * sin(p.x * 42 + p.y * 31 + t * 4.2);
                float glints = pow(saturate(.64 + .33 * ripples), 5);
                float edge = 1 - smoothstep(.0,.065,min(i.uv.x, 1 - i.uv.x));
                half3 c = half3(.075,.169,.17) + half3(.22,.35,.37) * (glints + .32 * edge);
                float light = pow(saturate(cos(p.x * 1.32 + .1 * ripples)), 14);
                c += half3(.42,.15,.068) * light * (.27 + glints);
                return half4(c * saturate(1 - distance(i.world, _WorldSpaceCameraPos) / 23), .83);
            }
            ENDCG
        }
    }
}
