// Trunks, boots and their trim. The marks texture shares the skin's layout: red = second colour (stripes,
// lettering, laces), green = folds and seams.
Shader "Pugnora/Kit"
{
    Properties
    {
        _Color ("Colour", Color) = (1,1,1,1)
        _Accent ("Second colour", Color) = (1,1,1,1)
        _MainTex ("Marks", 2D) = "black" {}
        _Glossiness ("Satin", Range(0,1)) = 0.3
        _EmissionColor ("Flash", Color) = (0,0,0,0)
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" }
        CGPROGRAM
        #pragma surface surf Standard fullforwardshadows addshadow vertex:passDepth
        #pragma target 3.0
        #include "PassDepth.cginc"

        sampler2D _MainTex;
        fixed4 _Color, _Accent;
        half _Glossiness;
        half4 _EmissionColor;

        struct Input { float2 uv_MainTex; };

        void surf(Input IN, inout SurfaceOutputStandard o)
        {
            half3 mark = tex2D(_MainTex, IN.uv_MainTex).rgb;
            o.Albedo = lerp(_Color.rgb, _Accent.rgb, mark.r) * mark.g;
            o.Smoothness = _Glossiness;
            o.Emission = _EmissionColor.rgb;
        }
        ENDCG
    }
}
