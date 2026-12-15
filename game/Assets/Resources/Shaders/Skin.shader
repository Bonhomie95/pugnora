// Skin under fight-night lamps: light creeps past the shadow line and comes back red there, sweat shines in patches,
// the edge of the body catches the lamps, and a painted normal map gives the muscles their relief.
Shader "Pugnora/Skin"
{
    Properties
    {
        _Color ("Tone", Color) = (1,1,1,1)
        _MainTex ("Skin", 2D) = "white" {}
        _BumpMap ("Relief", 2D) = "bump" {}
        _Sweat ("Sweat", Range(0,1)) = 0.8
        _EmissionColor ("Flash", Color) = (0,0,0,0)
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" }
        CGPROGRAM
        #pragma surface surf Skin fullforwardshadows addshadow noambient vertex:passDepth
        #pragma target 3.0
        #include "PassDepth.cginc"

        sampler2D _MainTex, _BumpMap;
        fixed4 _Color;
        half _Sweat;
        half4 _EmissionColor;

        struct Input { float2 uv_MainTex; float3 worldNormal; INTERNAL_DATA };

        float hash(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }
        float grain(float2 p)
        {
            float2 i = floor(p), f = frac(p);
            f = f * f * (3 - 2 * f);
            return lerp(lerp(hash(i), hash(i + float2(1, 0)), f.x), lerp(hash(i + float2(0, 1)), hash(i + 1), f.x), f.y);
        }

        half4 LightingSkin(SurfaceOutput s, half3 lightDir, half3 viewDir, half atten)
        {
            half nl = dot(s.Normal, lightDir);
            half lit = saturate((nl + 0.18) / 1.18);
            half3 blood = s.Albedo * half3(0.22, 0.035, 0.015) * saturate(1 - abs(nl) * 2.5);
            half nh = saturate(dot(s.Normal, normalize(lightDir + viewDir)));
            half shine = (pow(nh, 12) * 0.07 + pow(nh, 60) * 0.24 * s.Gloss) * s.Specular;
            half edge = pow(1 - saturate(dot(s.Normal, viewDir)), 4) * 0.45 * s.Specular;
            half4 c;
            c.rgb = _LightColor0.rgb * atten * (s.Albedo * lit + blood + (shine + edge) * saturate(nl * 3 + 0.3));
            c.a = 1;
            return c;
        }

        void surf(Input IN, inout SurfaceOutput o)
        {
            o.Albedo = tex2D(_MainTex, IN.uv_MainTex).rgb * _Color.rgb;
            o.Normal = normalize(tex2D(_BumpMap, IN.uv_MainTex).xyz * 2 - 1);
            // no shine where the texture paints hair on the scalp, or the temples turn grey
            o.Specular = _Sweat * saturate(dot(tex2D(_MainTex, IN.uv_MainTex).rgb, half3(0.3, 0.6, 0.1)) * 30);
            o.Gloss = 0.35 + 1.3 * grain(IN.uv_MainTex * 240);
            o.Emission = o.Albedo * ShadeSH9(half4(WorldNormalVector(IN, o.Normal), 1)) + _EmissionColor.rgb;
        }
        ENDCG
    }
}
