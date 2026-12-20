Shader "Hidden/ABQ/CastBlur"
{
    Properties { _MainTex ("Source", 2D) = "white" {} }
    SubShader
    {
        Cull Off ZWrite Off ZTest Always

        CGINCLUDE
        #include "UnityCG.cginc"
        sampler2D _MainTex;
        float _AspectScale;

        // A 15-tap separable Gaussian. Sampling distances track the output height.
        half3 Gaussian(float2 uv, float2 stepUV)
        {
            half3 sum = tex2D(_MainTex, uv).rgb * .13460;
            const float weights[7] = { .12732, .10778, .08164, .05534, .03356, .01820, .00885 };
            [unroll] for (int i = 0; i < 7; ++i)
            {
                float2 delta = stepUV * (i + 1);
                sum += weights[i] * (tex2D(_MainTex, uv + delta).rgb + tex2D(_MainTex, uv - delta).rgb);
            }
            return sum;
        }

        half4 Horizontal(v2f_img data) : SV_Target
        {
            // ScreenCapture's D3D texture starts in the upper-left corner.
                float2 uv = data.uv;
                #if UNITY_UV_STARTS_AT_TOP
                uv.y = 1 - uv.y;
                #endif
                return half4(Gaussian(uv, float2(.004 * _AspectScale, 0)), 1);
        }

        half4 Vertical(v2f_img data) : SV_Target
        {
            float2 uv = data.uv;
            float2 offset = float2(.007 * _AspectScale, 0);
            float2 vertical = float2(0, .004);
            half3 color = Gaussian(uv - offset, vertical);
            color.r = Gaussian(uv + offset, vertical).r;
            half luma = dot(color, half3(.2126, .7152, .0722));
            color = lerp(luma.xxx, color, .86);
            float2 centre = uv - .5;
            half vignette = 1 - .86 * dot(centre, centre);
            color = color * half3(.84,.80,.69) + half3(.018,.021,.017);
            return half4(color * vignette, 1);
        }
        ENDCG

        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment Horizontal
            #pragma target 3.5
            ENDCG
        }
        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment Vertical
            #pragma target 3.5
            ENDCG
        }
    }
}
