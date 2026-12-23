// Fight gloves: grained leather with the thumb and knuckle seams, a badge on the back of the hand and laces
// inside the wrist, all drawn from where each point sits on the glove.
Shader "Pugnora/Glove"
{
    Properties
    {
        _Color ("Leather", Color) = (0.7,0.05,0.05,1)
        _Side ("Which way the back of the hand faces (x)", Float) = 1
        _Glossiness ("Shine", Range(0,1)) = 0.6
        _Detail ("Microstructure", 2D) = "gray" {}
        _EmissionColor ("Flash", Color) = (0,0,0,0)
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "DisableBatching" = "True" }
        CGPROGRAM
        #pragma surface surf Standard fullforwardshadows addshadow vertex:vert
        #pragma target 3.0
        #include "PassDepth.cginc"

        fixed4 _Color;
        float _Side;
        half _Glossiness;
        half4 _EmissionColor;
        sampler2D _Detail;

        struct Input { float3 at; };

        void vert(inout appdata_full v, out Input o) { UNITY_INITIALIZE_OUTPUT(Input, o); o.at = v.vertex.xyz; passDepth(v); }

        float hash(float3 p) { return frac(sin(dot(p, float3(127.1, 311.7, 74.7))) * 43758.5453); }
        // 1 within half a width of zero, with a soft pixel edge
        float near(float d, float half_) { float w = max(fwidth(d), 1e-5); return saturate((half_ - abs(d)) / w + 0.5); }
        float within(float d) { float w = max(fwidth(d), 1e-5); return saturate(0.5 - d / w); }

        void surf(Input IN, inout SurfaceOutputStandard o)
        {
            float3 p = IN.at;
            float out_ = p.x * _Side;                       // + on the back of the hand, - on the palm side
            float3 a = float3(-_Side * 0.050, -0.040, 0.034), b = float3(-_Side * 0.064, -0.102, 0.060);   // the thumb
            float t = saturate(dot(p - a, b - a) / dot(b - a, b - a));
            float seam = near(length(p - lerp(a, b, t)) - 0.033, 0.0022) * within(p.y + 0.02) * within(-0.165 - p.y);
            seam = max(seam, near(p.y - (-0.128 + 0.3 * p.z), 0.0017));          // where the knuckle padding is stitched on
            seam = max(seam, near(p.y + 0.040, 0.0016));                          // fist to cuff

            float2 q = float2((p.y + 0.082) / 0.030, (p.z - 0.004) / 0.036);      // a diamond badge
            float d = abs(q.x) + abs(q.y);
            float badge = within(d - 1) * within(0.040 - out_);
            float mark = badge * within(d - 0.45);

            float lace = within(out_ + 0.020) * within(abs(p.z) - 0.022) * within(p.y - 0.046) * within(-0.030 - p.y);
            float zig = max(near(frac((p.y + p.z * 0.9) / 0.017) - 0.5, 0.13), near(frac((p.y - p.z * 0.9) / 0.017) - 0.5, 0.13));

            float2 uv = (p.yz + p.x * float2(.63,.45)) * 10;
            half4 grain = tex2D(_Detail, uv);
            half ripple = tex2D(_Detail, uv * float2(.18,.036)).b - .5;
            float stitch = near(p.y + .123 - .3 * p.z, .00065) * within(abs(frac((p.z + p.x) * 172) - .5) - .32);
            half3 leather = _Color.rgb * (.78 + .25 * grain.b + .12 * ripple + stitch * .46);
            leather *= 1 - 0.6 * seam;
            half3 white = half3(0.72, 0.72, 0.70);
            leather = lerp(leather, white, badge);
            leather = lerp(leather, _Color.rgb, mark);
            leather = lerp(leather, white, lace * zig);
            o.Albedo = leather;
            o.Smoothness = (_Glossiness + .15 * (grain.b - .5) + .07 * ripple) * (1 - .52 * seam - .22 * stitch);
            o.Metallic = .04;
            o.Emission = _EmissionColor.rgb;
        }
        ENDCG
    }
}
