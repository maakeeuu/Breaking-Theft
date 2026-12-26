Shader "Hidden/ABQ/VehicleGrime"
{
    Properties { _MainTex ("Coverage", 2D) = "white" {} }
    SubShader
    {
        Cull Off ZWrite Off ZTest Always
        Pass
        {
            CGPROGRAM
            #pragma target 4.5
            #pragma vertex vert_img
            #pragma fragment Coverage
            #include "UnityCG.cginc"
            float _Axle;

            float hash(float2 p)
            {
                float3 q = frac(p.xyx * float3(.1031,.1030,.0973));
                q += dot(q,q.yzx+33.33);
                return frac((q.x+q.y)*q.z);
            }
            float noise(float2 p)
            {
                float2 i=floor(p), f=frac(p);
                f=f*f*(3-2*f);
                return lerp(lerp(hash(i),hash(i+float2(1,0)),f.x),
                            lerp(hash(i+float2(0,1)),hash(i+1),f.x),f.y);
            }
            float4 Coverage(v2f_img i):SV_Target
            {
                float2 p=(i.uv-float2(.5,0))*float2(9.6,1.8);
                float grit=noise(p*93);
                float clumps=noise(p*29);
                float sweep=noise(float2(p.x+p.y*.76,p.y)*float2(5,16));
                float mottling=noise(p*3.4);
                float y=p.y+.15*(mottling-.5)+.07*(clumps-.5);
                float axle=abs(p.x)-_Axle;
                float ring=length(float2(axle,y-.35));
                float arch=1-smoothstep(.39,.66,ring);
                float wake=1-smoothstep(.05,.46,abs(abs(p.x+y*.56)-_Axle));
                float ends=smoothstep(1.86,2.24,abs(p.x));
                float sill=1-smoothstep(.28,.92+.16*ends,y);
                float film=max(sill,max(arch,.75*wake*(1-smoothstep(.42,.98,y))));
                float spray=smoothstep(.66,.84,.61*grit+.39*clumps);
                float flecks=spray*(.35+.65*sweep)*(1-smoothstep(.65,1.16,y));
                float density=saturate(film*(.31+.46*sweep+.25*clumps+.29*grit)
                    +.93*flecks+.16*mottling*(1-smoothstep(.6,1.24,y)));
                // R/A attenuate HDRP metal and gloss. Keep ambient occlusion
                // neutral. B encodes the colour variation from mud to dry dust.
                return float4(1-density,1,saturate(.38*mottling+.4*grit+.35*sweep-.09*film),1-density);
            }
            ENDCG
        }
        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment Finish
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            float3 _Paint;
            float _Amount;
            float4 Finish(v2f_img i):SV_Target
            {
                float4 mask=tex2D(_MainTex,i.uv);
                float3 dirt=lerp(float3(.060,.033,.016),float3(.46,.314,.175),mask.b);
                return float4(lerp(_Paint,dirt,(1-mask.r)*_Amount),1);
            }
            ENDCG
        }
    }
}
