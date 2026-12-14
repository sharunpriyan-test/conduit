Shader "The Vent/Survey Map"
{
    Properties
    {
        [HideInInspector] _GridPaper ("Grid paper", Vector) = (0, 0, 0, 1)
        [HideInInspector] _GridMinor ("Minor lines", Vector) = (0, 0, 0, 1)
        [HideInInspector] _GridMajor ("Major lines", Vector) = (0, 0, 0, 1)
        [HideInInspector] _GridStep ("Grid spacing", Float) = 16
        [HideInInspector] _SurveyDuctTex ("Duct atlas", 2D) = "white" {}
        [HideInInspector] _SurveyDuctTint ("Duct tint", Color) = (1, 1, 1, 1)
        [HideInInspector] _SurveyDuctCut ("Cutaway profile", Vector) = (0, 1, 1000, 0)
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" }
        Cull Off ZWrite On ZTest LEqual
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            struct input { float4 vertex : POSITION; fixed4 color : COLOR; float3 normal : NORMAL; };
            struct output { float4 position : SV_POSITION; fixed3 color : COLOR; float3 normal : TEXCOORD0; };
            output vert(input v)
            {
                output o;
                o.position = UnityObjectToClipPos(v.vertex);
                o.color = v.color.rgb;
                o.normal = v.normal;
                return o;
            }
            fixed4 frag(output i) : SV_Target
            {
                float3 normal = normalize(i.normal);
                float diffuse = saturate(dot(normal, float3(-0.38, 0.83, -0.41)));
                return fixed4(i.color * (0.76 + 0.29 * diffuse), 1);
            }
            ENDCG
        }
        Pass
        {
            ZWrite Off
            CGPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            float4 _GridPaper, _GridMinor, _GridMajor;
            float _GridStep;

            struct Input { float4 vertex : POSITION; float2 uv : TEXCOORD0; };
            struct Output { float4 position : SV_POSITION; float2 world : TEXCOORD0; float2 uv : TEXCOORD1; };

            Output vert(Input v)
            {
                Output o;
                o.position = UnityObjectToClipPos(v.vertex);
                o.world = v.vertex.xz;
                o.uv = v.uv;
                return o;
            }

            float grid(float2 worldXZ, float spacing)
            {
                float2 coordinate = worldXZ / spacing;
                float2 distanceToLine = abs(frac(coordinate + 0.5) - 0.5);
                float2 pixels = distanceToLine / max(fwidth(coordinate), 0.0001);
                return 1 - smoothstep(0.05, 1.05, min(pixels.x, pixels.y));
            }

            fixed4 frag(Output i) : SV_Target
            {
                float2 edge = min(i.uv, 1 - i.uv);
                float fade = smoothstep(0, 0.09, min(edge.x, edge.y));
                float minor = grid(i.world, _GridStep * 0.5) * fade;
                float major = grid(i.world, _GridStep) * fade;
                float3 paper = lerp(_GridPaper.rgb, _GridMinor.rgb, minor);
                return fixed4(lerp(paper, _GridMajor.rgb, major), 1);
            }
            ENDCG
        }
        Pass
        {
            CGPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            sampler2D _SurveyDuctTex;
            half4 _SurveyDuctTint;
            float4 _SurveyDuctCut;

            struct Input
            {
                float4 vertex : POSITION;
                float3 normal : NORMAL;
                float2 uv : TEXCOORD0;
            };

            struct Output
            {
                float4 position : SV_POSITION;
                float3 model : TEXCOORD0;
                float3 normal : TEXCOORD1;
                float2 uv : TEXCOORD2;
            };

            Output vert(Input v)
            {
                Output o;
                o.position = UnityObjectToClipPos(v.vertex);
                o.model = v.vertex.xyz;
                o.normal = UnityObjectToWorldNormal(v.normal);
                o.uv = v.uv;
                return o;
            }

            fixed4 frag(Output i) : SV_Target
            {
                float radius = _SurveyDuctCut.x;
                float height = radius > 0 ? length(i.model.xz + float2(radius, 0)) - radius : i.model.y;
                clip(_SurveyDuctCut.z - height * _SurveyDuctCut.y);
                half3 albedo = tex2D(_SurveyDuctTex, i.uv).rgb * _SurveyDuctTint.rgb;
                half light = 0.64 + 0.36 * abs(dot(normalize(i.normal), float3(-0.38, 0.83, -0.41)));
                half brightness = dot(albedo, half3(.24, .66, .10));
                return half4((brightness * half3(1.12,1.52,2.02) + half3(.055,.12,.225)) * light, 1);
            }
            ENDCG
        }
    }
}

