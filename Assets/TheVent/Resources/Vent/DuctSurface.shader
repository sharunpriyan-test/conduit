Shader "The Vent/Duct Surface"
{
    Properties
    {
        _MainTex ("Albedo", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        _Metallic ("Metallic", Range(0,1)) = 0.3
        _Glossiness ("Smoothness", Range(0,1)) = 0.28
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" }
        CGPROGRAM
        #pragma surface surf Standard fullforwardshadows addshadow
        #pragma target 3.0
        #pragma multi_compile_local __ DUCT_FIXTURE_SPILL
        sampler2D _MainTex;
        fixed4 _Color;
        half _Metallic;
        half _Glossiness;
        #if defined(DUCT_FIXTURE_SPILL)
        #define MAX_FIXTURE_SPILL 12
        float4 _FixtureOrigins[MAX_FIXTURE_SPILL];
        half4 _FixtureEnergy[MAX_FIXTURE_SPILL];
        float _FixtureCount;
        #endif

        struct Input
        {
            float2 uv_MainTex;
            #if defined(DUCT_FIXTURE_SPILL)
            float3 worldPos;
            float3 worldNormal;
            #endif
        };

        void surf(Input IN, inout SurfaceOutputStandard o)
        {
            fixed4 albedo = tex2D(_MainTex, IN.uv_MainTex) * _Color;
            o.Albedo = albedo.rgb;
            o.Alpha = 1;
            o.Metallic = _Metallic;
            o.Smoothness = _Glossiness;
            #if defined(DUCT_FIXTURE_SPILL)
            half3 spill = 0;
            float3 normal = normalize(IN.worldNormal);
            // Evaluate the same light field at every point, regardless of which kit section owns it.
            int count = min(MAX_FIXTURE_SPILL, (int)_FixtureCount);
            [loop] for (int i = 0; i < count; i++)
            {
                float3 offset = _FixtureOrigins[i].xyz - IN.worldPos;
                float distanceSquared = dot(offset, offset);
                float edge = saturate(1 - distanceSquared * _FixtureOrigins[i].w);
                half facing = saturate(dot(normal, offset) * rsqrt(max(0.018, distanceSquared)));
                half amount = edge * edge * (0.23 + 0.77 * facing) / (0.50 + 1.85 * distanceSquared);
                spill += _FixtureEnergy[i].rgb * amount;
            }
            o.Emission = albedo.rgb * spill;
            #endif
        }
        ENDCG
    }
    FallBack "Diffuse"
}
