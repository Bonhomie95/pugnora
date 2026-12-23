// Eyelid occlusion and the reflection of a bank of small overhead lamps in the cornea.
Shader "Pugnora/Eyes"
{
    Properties
    {
        _Color ("Sclera", Color) = (1,1,1,1)
        _MainTex ("Iris", 2D) = "white" {}
        _Gaze ("Gaze", Vector) = (0,0,0,0)
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        CGPROGRAM
        #pragma surface surf Lambert fullforwardshadows addshadow
        #pragma target 3.0
        sampler2D _MainTex;
        half3 _Color;
        float2 _Gaze;
        struct Input { float2 uv_MainTex; };
        void surf(Input IN, inout SurfaceOutput o)
        {
            float2 uv = IN.uv_MainTex;
            float2 centre = uv.x + uv.y > 1 ? float2(.704,.704) : float2(.291,.291);
            float2 p = (uv - centre) * 8.5;
            // The two UV islands have opposite horizontal winding.
            float2 offset = _Gaze * float2(centre.x > .5 ? -1.64 : 1.64,1.75);
            half lid = 1 - smoothstep(.26, 1.1, abs(p.y + .18));
            float2 iris = p - offset;
            float2 sampleUV = centre + (iris * 1.12 + offset * .1) / 8.5;
            half3 pigment = tex2D(_MainTex, sampleUV).rgb * _Color;
            o.Albedo = pigment * (.38 + .46 * lid);
            float2 lamp = iris - float2(centre.x > .5 ? -.26 : .26, .17);
            half spark = exp2(-dot(lamp,lamp) * 39) + .45 * exp2(-dot(lamp - float2(.22,0),lamp - float2(.22,0)) * 90);
            o.Emission = half3(.83,.94,1) * (spark * .76 + .026 * saturate(iris.y + .18)) * lid + pigment * .035;
        }
        ENDCG
    }
}
