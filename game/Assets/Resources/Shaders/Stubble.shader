// A day-old beard: the hair colour shows through the skin as a soft, grainy shadow (a cut-out can only make a hard patch).
// uv2.x is how far inside its own edge each point is, in metres.
Shader "Pugnora/Stubble"
{
    Properties
    {
        _Color ("Hair", Color) = (0.1,0.06,0.04,1)
        _MainTex ("(uv)", 2D) = "white" {}
        _EmissionColor ("Flash", Color) = (0,0,0,0)
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent-10" }
        CGPROGRAM
        #pragma surface surf Lambert alpha:fade
        #pragma target 3.0

        sampler2D _MainTex;
        fixed4 _Color;
        half4 _EmissionColor;

        struct Input { float2 uv_MainTex; float2 uv2_MainTex; };

        float hash(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }
        float grain(float2 p)
        {
            float2 i = floor(p), f = frac(p);
            f = f * f * (3 - 2 * f);
            return lerp(lerp(hash(i), hash(i + float2(1, 0)), f.x), lerp(hash(i + float2(0, 1)), hash(i + 1), f.x), f.y);
        }

        void surf(Input IN, inout SurfaceOutput o)
        {
            float2 p = IN.uv_MainTex * 1100;
            float n = lerp(grain(p), 0.5, saturate(length(fwidth(p)) - 0.6));    // smaller than a pixel: an even tone
            o.Albedo = _Color.rgb;
            o.Alpha = smoothstep(0, 0.014, IN.uv2_MainTex.x) * (0.14 + 0.8 * n);
            o.Emission = _EmissionColor.rgb;
        }
        ENDCG
    }
}
