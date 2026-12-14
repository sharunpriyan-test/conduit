Shader "The Vent/Mimic Contact Shadow"
{
    Properties { _Opacity ("Opacity", Range(0, 1)) = .4 }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" }
        ZWrite Off Cull Off Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            #include "UnityCG.cginc"
            half _Opacity;
            half4 frag(v2f_img input) : SV_Target
            {
                float2 offset = input.uv * 2 - 1;
                half falloff = saturate(1 - dot(offset, offset));
                return half4(.006, .007, .010, _Opacity * falloff * falloff);
            }
            ENDCG
        }
    }
}
