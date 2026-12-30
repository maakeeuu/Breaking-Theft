Shader "Hidden/ABQ/TitleSmoke"
{
    Properties { _MainTex ("Noise", 2D) = "white" {} }
    SubShader
    {
        Cull Off ZWrite Off ZTest Always
        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment plume
            #pragma target 3.5
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            float4 _Flow; // mouse xy, elapsed real time, aspect ratio

            float2 noise(float2 p)
            {
                float2 f = frac(p);
                float2 samplePoint = floor(p) + f*f*(3-2*f) + .5;
                return tex2Dlod(_MainTex,float4(samplePoint / 256,0,0)).rg - .5;
            }

            // Inverse backtrace through broad eddies, then through their smaller wake.
            float2 curl(float2 p, float2 centre, float radius, float turns)
            {
                float2 d = p - centre;
                float angle = turns * exp2(-dot(d,d)*radius);
                float s,c;
                sincos(angle,s,c);
                return centre + float2(c*d.x-s*d.y,s*d.x+c*d.y);
            }

            float veil(float2 p, float t, float seed)
            {
                float2 q = p + float2(.076*t,seed);
                float2 gust = noise(q*3.1 + float2(0,t*.055));
                p += gust * .13;
                p = curl(p,float2(.32+.13*cos(.29*t+seed),.19*sin(.35*t+seed)),9, 3.6+sin(t*.28));
                p = curl(p,float2(.59+.14*sin(.37*t+seed),-.21*cos(.33*t+seed)),24,-3.3);
                p = curl(p,float2(.06+.12*cos(.31*t),-.21*sin(.28*t+seed)),31,-2.8);
                p += .043*noise(p*6+.14*t+seed) + .008*noise(p*17+q*.5);
                float x = p.x + t*.126 + seed;
                float height = p.y + .105*sin(5*x+gust.y*1.6) + .04*sin(x*11+t*.23);
                float width = .088 + .056*sin(3.2*x + p.y*3);
                float d = abs(height)-width;
                // Thin folds catch the strongest light. Widen subpixel edges to avoid sparkle.
                float aa = max(.0048, fwidth(d)*.8);
                float edge = exp2(-abs(d)/aa) * .0048/aa;
                float band = exp2(-abs(d)*35) + .32*exp2(-abs(d+.024)*90);
                float haze = exp2(-abs(height)*5);
                float density = .66 + .67*noise(float2(x*4,p.y*5+seed)).x;
                float fold = noise(float2(2.6*x, 7*height) + gust + seed).y;
                return density * ((.158*edge + .205*band)*(.8+fold) + .38*haze);
            }

            float4 plume(v2f_img i) : SV_Target
            {
                float t = _Flow.z;
                float2 uv = i.uv;
                float2 p = (uv-.5)*float2(_Flow.w,1) + _Flow.xy*.021;
                float2 q = p + float2(.033*t,-.017*t);
                float2 field = noise(q*3.6) + .44*noise(q*7.7) + .22*noise(q*15.3);
                float2 warped = q + field*.14;
                float cloud = noise(warped*4.7).x + .52*noise(warped*10.4).y
                    + .24*noise(warped*23).x + .14*noise(warped*45).x + .065*noise(warped*89).y;
                float x = uv.x + field.y*.12;
                float2 centre = uv - float2(.695,.58);
                float light = exp2(-dot(centre,centre)*5.8) * (1.05 + cloud*.71);
                float layerA = veil(p + float2(-.04,-.10),t,1.3);
                float layerB = veil(p*float2(1.08,-1.16)+float2(.055,-.14)+_Flow.xy*.016,t*.79,5.1);
                float layerC = veil(p*float2(.88,1.34)+float2(.03,-.21)+_Flow.xy*.029,t*.6,2.7);
                float flow = (layerA + .72*layerB + .48*layerC) * smoothstep(.13,.96,x);
                float3 base = lerp(float3(.073,.130,.081),float3(.094,.215,.126),smoothstep(.0,.48,x));
                base = lerp(base,float3(.25,.23,.078),smoothstep(.48,1,x));
                float3 lit = lerp(float3(.22,.435,.242),float3(.91,.814,.28),smoothstep(.39,.91,x));
                float3 col = base*(.58+light+cloud*.31) + lit*(flow*(.84+.37*cloud) + light*light*.23);
                col += float3(1,.96,.53)*flow*flow*.24;
                float2 v = uv - float2(.55,.53);
                col *= 1.0 - .78*smoothstep(.15,.55,dot(v,v));
                col *= lerp(.78,1,smoothstep(.12,.52,uv.x));
                float grain = frac(52.982*frac(dot(floor(i.pos.xy),float2(.06711056,.00583715)) + floor(t*18)*.028));
                col = saturate(col+(grain-.5)*.021);
                #ifndef UNITY_COLORSPACE_GAMMA
                    col = GammaToLinearSpace(col);
                #endif
                return float4(col,1);
            }
            ENDCG
        }
    }
}
