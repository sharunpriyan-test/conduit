Shader "The Vent/Covered Strip Surface"
{
    Properties
    {
        _MainTex ("Albedo and diffuser mask", 2D) = "white" {}
        _GlowColor ("Diffuser glow", Color) = (0.71, 0.88, 0.78, 1)
        _GlowStrength ("Diffuser glow strength", Range(0, 1)) = 0.56
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" }
        CGPROGRAM
        #pragma surface surf Lambert noforwardadd noshadow
        #pragma target 3.0
        sampler2D _MainTex;
        fixed4 _GlowColor;
        half _GlowStrength;
        struct Input { float2 uv_MainTex; };

        void surf(Input input, inout SurfaceOutput output)
        {
            fixed4 surface = tex2D(_MainTex, input.uv_MainTex);
            output.Albedo = surface.rgb * lerp(0.68, 0.24, surface.a);
            output.Emission = _GlowColor.rgb * surface.a * _GlowStrength;
            output.Alpha = 1;
        }
        ENDCG
    }
    FallBack "Diffuse"
}
