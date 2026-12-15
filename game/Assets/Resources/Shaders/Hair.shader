// Cropped hair and beards: grain along the head instead of a painted helmet, and an edge that frays into the skin.
// uv2.x is how far inside its own edge each point is, in metres.
Shader "Pugnora/Hair"
{
    Properties
    {
        _Color ("Hair", Color) = (0.1,0.06,0.04,1)
        _MainTex ("(uv)", 2D) = "white" {}
        _Fill ("How solid", Range(0,1)) = 1
        _Curl ("Tight curls", Range(0,1)) = 0
        _Fray ("Width of the frayed edge (m)", Float) = 0.011
        _Skin ("Scalp", Color) = (0.6,0.45,0.35,1)
        _Through ("Scalp showing through", Range(0,1)) = 0
        _EmissionColor ("Flash", Color) = (0,0,0,0)
    }
    SubShader
    {
        Tags { "RenderType" = "TransparentCutout" "Queue" = "AlphaTest" }
        CGPROGRAM
        #pragma surface surf Lambert fullforwardshadows addshadow vertex:passDepth   // no mirror sheen: it greys thin hair at the edges
        #pragma target 3.0
        #include "PassDepth.cginc"

        sampler2D _MainTex;
        fixed4 _Color;
        half _Fill, _Curl, _Through;
        fixed4 _Skin;
        float _Fray;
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
            float2 p = IN.uv_MainTex * 620;
            float far = saturate(length(fwidth(p)) - 0.6);          // smaller than a pixel: settle to an even tone
            float n = lerp(grain(p), 0.5, far);
            clip(saturate(IN.uv2_MainTex.x / _Fray) * _Fill - n * 0.9 - 0.02);
            float strand = lerp(grain(IN.uv_MainTex * float2(900, 240)), 0.5, far);
            float curl = lerp(grain(IN.uv_MainTex * 330) * grain(IN.uv_MainTex * 760 + 7) * 2, 0.5, far);
            half3 hair = _Color.rgb * lerp(0.65 + 0.7 * strand, 0.35 + 1.4 * curl, _Curl) + _Curl * max(0, curl - 0.45) * 0.12;   // glints, or black curls read as a cap
            // a crop this short lets the scalp through, most at its edge so it has no rim (or it reads as a swim cap)
            half speckle = grain(IN.uv_MainTex * 300) + grain(IN.uv_MainTex * 170 + 3) - 1;      // coarse enough to show in a portrait
            half through = saturate(_Through + (0.5 - strand) * 0.6 - speckle * 0.55 + (1 - saturate(IN.uv2_MainTex.x / _Fray)) * 0.7) * step(0.001, _Through);
            o.Albedo = lerp(hair, _Skin.rgb, through);
            o.Emission = _EmissionColor.rgb;
        }
        ENDCG
    }
}
