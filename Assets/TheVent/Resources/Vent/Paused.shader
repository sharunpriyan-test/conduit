Shader "The Vent/Paused"
{
    Properties { _MainTex ("Frame", 2D) = "black" {} }
    SubShader {
        Pass {
            ZWrite Off ZTest Always Cull Off
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            #include "UnityCG.cginc"
            float _Confirm, _Home;
            sampler2D _MainTex;
            fixed4 frag(v2f_img i) : SV_Target
            {
                float2 p = i.uv;
                float2 uv = lerp((p-.5-float2(.142,.024))/1.32+.5, p, _Home);
                float2 d = lerp(lerp(.00215,.008,_Confirm),.00053,_Home)*float2(1,1.78);
                half3 c = 0;
                for (int y = -1; y <= 1; ++y)
                    for (int x = -1; x <= 1; ++x)
                        c += tex2D(_MainTex,uv+d*float2(x,y)).rgb;
                c /= 9;
                #ifndef UNITY_COLORSPACE_GAMMA
                c = LinearToGammaSpace(c);
                #endif
                c = float3(dot(c,float3(1.05,-.40,.04)),dot(c,float3(.12,.76,.07)),dot(c,float3(.12,.39,.84)))*1.4+float3(.014,.037,.077);
                c = lerp(c, c * float3(.92,.93,.96), _Home);
                float2 delta=(p-float2(.63,.55))/float2(.78,.84);
                c=lerp(c,float3(.01,.023,.04),smoothstep(.32,1.02,length(delta))*.83);
                c=lerp(c,float3(.01,.026,.054),1-smoothstep(-.16,.747,p.x));
                c=lerp(c,float3(.011,.022,.045),.77*(1-smoothstep(-.09,.30,p.y)));
                c=lerp(c,float3(.016,.035,.064),_Confirm*.65);
                c+=frac(52.982*frac(dot(floor(p*float2(1920,1080)),float2(.06711,.005837))))*.035;
                #ifndef UNITY_COLORSPACE_GAMMA
                c = GammaToLinearSpace(c);
                #endif
                return half4(c,1);
            }
            ENDCG
        }
    }
}
