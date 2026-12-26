Shader "Hidden/ABQ/SwitchAtmosphere"
{
    Properties { _MainTex ("Drifting dust", 2D) = "white" {} }
    SubShader
    {
        Cull Off ZWrite Off ZTest Always Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment Fragment
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            float4 _Passage; // progress, altitude mix, long tracking cut, roof shutter
            float4 _SkyTint;
            float _Aspect;
            half4 Fragment(v2f_img i):SV_Target
            {
                float2 uv=i.uv;
                float2 screen=(uv-.5)*float2(_Aspect,1);
                float t=_Passage.x;
                // The wind direction and texture scales are independent of
                // resolution. A broad slow bank and a faster near sheet of
                // airborne dust provide direction and visible parallax.
                float2 wind=float2(screen.x*.89+screen.y*.46,screen.y*.89-screen.x*.46);
                float2 broadUV=wind*float2(.34,.79)+float2(1.05*t,-.26*t);
                float2 nearUV=wind*float2(.63,2.52)+float2(2.42*t,-.81*t)+.21;
                float broad=tex2D(_MainTex,broadUV).r;
                float rim=tex2D(_MainTex,broadUV+float2(-.041,.035)).r;
                float nearDust=tex2D(_MainTex,nearUV).r;
                float wisps=tex2D(_MainTex,wind*float2(1.7,5.8)+float2(3.13*t,-1.11*t)).r;
                float density=saturate(broad*.72+nearDust*.20+wisps*.08);
                // Directional relief from the lit edge of the large bank,
                // without a uniform white flash or flat marble texture.
                float billow=smoothstep(.22,.80,density);
                float shade=saturate(.46+(broad-rim)*2.6+billow*.44);
                float3 shadow=_SkyTint.rgb*float3(.54,.65,.79);
                float3 light=_SkyTint.rgb*float3(1.11,1.10,1.06);
                float3 color=lerp(shadow,light,shade)*(.87+.22*nearDust);
                float diagonal=.68*uv.x+.32*(1-uv.y)+(density-.5)*.24;
                float frontIn=lerp(-.36,1.36,_Passage.z);
                float frontOut=lerp(1.36,-.36,_Passage.z);
                float entering=smoothstep(diagonal-.14,diagonal+.14,frontIn);
                float leaving=1-smoothstep(diagonal-.14,diagonal+.14,frontOut);
                float bank=t<.5?entering:leaving;
                // Guaranteed fully covered at the match cut; the bank moves
                // across the real world on both sides of that short instant.
                float edge=saturate(dot(screen,screen)*.70);
                float vapor=(.012+.036*billow+.026*edge)*_Passage.y;
                float fog=bank+vapor*(1-bank);
                float shutter=saturate(_Passage.w+(edge-.18)*.9*_Passage.w*(1-_Passage.w));
                float bars=(1-smoothstep(.017*_Passage.y,.017*_Passage.y+.003,min(uv.y,1-uv.y)))*_Passage.y;
                float ink=saturate(max(shutter,bars*.93));
                float a=fog+ink*(1-fog);
                float3 premul=color*fog*(1-ink)+float3(.025,.027,.030)*ink;
                return half4(premul/max(a,.0001),a);
            }
            ENDCG
        }
    }
}
