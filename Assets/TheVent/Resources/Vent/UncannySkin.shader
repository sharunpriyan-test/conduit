Shader "The Vent/Uncanny Skin"
{
    Properties
    {
        _Color ("Skin tint", Color) = (.41,.43,.46,1)
        _MainTex ("Skin detail", 2D) = "white" {}
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" }
        CGPROGRAM
        #pragma target 3.0
        #pragma surface surf Lambert
        sampler2D _MainTex;
        fixed4 _Color;
        struct Input
        {
            float2 uv_MainTex;
            fixed4 color : COLOR;
        };
        void surf(Input input, inout SurfaceOutput output)
        {
            output.Albedo = tex2D(_MainTex, input.uv_MainTex * 1.7).rgb * _Color.rgb * input.color.rgb;
            output.Alpha = 1;
        }
        ENDCG
    }
    Fallback "Diffuse"
}
