Shader "Pugnora/HeavyBag"
{
    Properties { _Detail ("Leather", 2D) = "gray" {} }
    SubShader
    {
        Tags { "RenderType"="Opaque" "DisableBatching"="True" }
        CGPROGRAM
        #pragma surface surf Standard fullforwardshadows addshadow vertex:vert
        #pragma target 3.0
        sampler2D _Detail;
        struct Input { float2 local; float2 uv_Detail; };
        void vert(inout appdata_full v, out Input o)
        {
            UNITY_INITIALIZE_OUTPUT(Input,o);
            o.local = float2(v.vertex.y, length(v.vertex.xz));
        }
        void surf(Input IN, inout SurfaceOutputStandard o)
        {
            float2 uv = IN.uv_Detail;
            float y = IN.local.x;
            float cylinder = step(.43,IN.local.y) * step(.5,abs(unity_ObjectToWorld[1][1])) * step(abs(unity_ObjectToWorld[1][1]),.85);
            half stripe = step(.56,abs(y)) * step(abs(y),.79) * cylinder;
            half piping = step(.94,abs(y)) * cylinder;
            half grain = tex2D(_Detail, uv * 16).b;
            half seam = step(.49,abs(frac(uv.x*6)-.5))*cylinder;
            half scuff = tex2D(_Detail,uv*float2(1.9,3.3)).b;
            half thread = step(.5,frac(uv.y*160)) * seam;
            half3 colour = lerp(half3(.017,.018,.022),half3(.27,.023,.013),cylinder);
            colour = lerp(colour, half3(.49,.36,.17), piping + stripe);
            o.Albedo = colour * (.72 + .38 * grain + .22 * scuff) * (1 - seam * .75) + .068 * thread;
            o.Smoothness = .31 + .2 * grain + .085 * scuff;
        }
        ENDCG
    }
}
