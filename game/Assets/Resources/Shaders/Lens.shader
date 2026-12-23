Shader "Hidden/Pugnora/Lens"
{
    Properties { _MainTex ("Frame", 2D) = "white" {} }
    SubShader
    {
        Cull Off ZWrite Off ZTest Always
        CGINCLUDE
        #include "UnityCG.cginc"
        sampler2D _MainTex, _Soft;
        float4 _MainTex_TexelSize;
        UNITY_DECLARE_DEPTH_TEXTURE(_CameraDepthTexture);
        float _Focus, _Strength;
        float blur(float2 uv)
        {
            #if UNITY_UV_STARTS_AT_TOP
            if (_MainTex_TexelSize.y < 0) uv.y = 1 - uv.y;
            #endif
            float z = LinearEyeDepth(SAMPLE_DEPTH_TEXTURE(_CameraDepthTexture,uv));
            return smoothstep(_Focus + .36, _Focus + 2.75, z);
        }
        half4 tap(float2 uv)
        {
            half w = blur(uv);
            return half4(tex2D(_MainTex,uv).rgb * w, w);
        }
        half4 down(v2f_img i) : SV_Target
        {
            float2 d = abs(_MainTex_TexelSize.xy);
            return (tap(i.uv+d) + tap(i.uv-d) + tap(i.uv+d*float2(1,-1)) + tap(i.uv+d*float2(-1,1))) * .25;
        }
        half4 spread(v2f_img i) : SV_Target
        {
            float2 d = abs(_MainTex_TexelSize.xy)*.62;
            return (tex2D(_MainTex,i.uv+d) + tex2D(_MainTex,i.uv-d) + tex2D(_MainTex,i.uv+d*float2(1,-1)) + tex2D(_MainTex,i.uv+d*float2(-1,1))) * .25;
        }
        half4 finish(v2f_img i) : SV_Target
        {
            half3 c = tex2D(_MainTex,i.uv).rgb;
            half4 soft = tex2D(_Soft,i.uv);
            half w = blur(i.uv) * _Strength * saturate(soft.a * 4);
            c = lerp(c, soft.rgb / max(.01, soft.a), w);
            float2 p = i.uv - .5;
            c *= 1.02 - .91 * dot(p,p);
            // Cool shadows, neutral mids and a shoulder to retain detail in the white tape.
            c = max(0, c - .003);
            c = c * (1.03 + .09*c) / (1 + .42*c);
            c += half3(.001,.003,.007) * saturate(1 - c * 6);
            return half4(c,1);
        }
        ENDCG
        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment down
            #pragma target 3.0
            ENDCG
        }
        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment spread
            #pragma target 3.0
            ENDCG
        }
        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment finish
            #pragma target 3.0
            ENDCG
        }
    }
}
