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
                float2 q=(uv-.5)*float2(_Aspect,1);
                float t=_Passage.x;
                float2 drift=float2(.39*t,-.26*t);
                float n=tex2D(_MainTex,q*float2(.58,1.04)+drift).r*.68
                       +tex2D(_MainTex,q*float2(1.75,2.1)-drift*.55).r*.32;
                float w=smoothstep(.15,.83,n+q.x*.11);
                float edge=saturate(dot(q,q)*.8);
                float vapor=(.025+.075*w+.055*edge)*_Passage.y;
                float plume=smoothstep(.03,1,_Passage.z+(.38*w-.16)*4*_Passage.z*(1-_Passage.z));
                // No uniform white flash: density passes diagonally across the
                // tracking shot, and the centre remains open outside the cut.
                float fog=saturate(vapor+.935*plume);
                float3 color=_SkyTint.rgb*(.82+.30*w);
                float shutter=saturate(_Passage.w+(edge-.18)*.9*_Passage.w*(1-_Passage.w));
                float bars=(1-smoothstep(.028*_Passage.y,.028*_Passage.y+.003,min(uv.y,1-uv.y)))*_Passage.y;
                float ink=saturate(max(shutter,bars*.93));
                float a=fog+ink*(1-fog);
                float3 premul=color*fog*(1-ink)+float3(.025,.027,.030)*ink;
                return half4(premul/max(a,.0001),a);
            }
            ENDCG
        }
    }
}
