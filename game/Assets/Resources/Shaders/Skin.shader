// Skin under fight-night lamps: light creeps past the shadow line and comes back red there, sweat shines in patches,
// the edge of the body catches the lamps, and a painted normal map gives the muscles their relief.
// A fight leaves marks on it: Marks.cs paints the face, and the ribs redden where the body shots go.
Shader "Pugnora/Skin"
{
    Properties
    {
        _Color ("Tone", Color) = (1,1,1,1)
        _MainTex ("Skin", 2D) = "white" {}
        _BumpMap ("Relief", 2D) = "bump" {}
        _Sweat ("Sweat", Range(0,1)) = 0.8
        _Detail ("Microstructure", 2D) = "gray" {}
        _EmissionColor ("Flash", Color) = (0,0,0,0)
        _Marks ("Face marks", 2D) = "black" {}
        _WeltL ("Rib welt left: u, v, radius, strength", Vector) = (0,0,1,0)
        _WeltR ("Rib welt right", Vector) = (0,0,1,0)
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" }
        CGPROGRAM
        #pragma surface surf Skin fullforwardshadows addshadow noambient vertex:shape
        #pragma target 3.0
        #include "PassDepth.cginc"

        sampler2D _MainTex, _BumpMap, _Marks;
        float4 _Marks_ST, _WeltL, _WeltR;
        fixed4 _Color;
        half _Sweat;
        half4 _EmissionColor;
        sampler2D _Detail;

        struct Input { float2 uv_MainTex; float3 worldNormal; fixed4 color : COLOR; INTERNAL_DATA };

        float4 face(float2 uv) { return float4(uv * _Marks_ST.xy + _Marks_ST.zw, 0, 0); }

        void shape(inout appdata_full v)
        {
            v.vertex.xyz += v.normal * tex2Dlod(_Marks, face(v.texcoord.xy)).r * 0.0055;   // a bruise puffs up
            passDepth(v);
        }

        half welt(float2 uv, float4 w) { return saturate((1 - length(uv - w.xy) / w.z) * 1.7) * w.w; }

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
            half lit = saturate((nl + 0.25) / 1.25);
            half3 blood = s.Albedo * half3(0.13, 0.032, 0.015) * saturate(1 - abs(nl) * 2.5);
            half nh = saturate(dot(s.Normal, normalize(lightDir + viewDir)));
            half shine = (pow(nh, 22) * 0.055 + pow(nh, 105) * 0.37 * s.Gloss) * s.Specular;
            half rim = 1 - saturate(dot(s.Normal, viewDir));
            half edge = rim * rim * (.08 + rim * .33) * s.Specular;
            half4 c;
            c.rgb = _LightColor0.rgb * atten * (s.Albedo * lit + blood + (shine + edge) * saturate(nl * 3 + 0.3));
            c.a = 1;
            return c;
        }

        void surf(Input IN, inout SurfaceOutput o)
        {
            float2 uv = IN.uv_MainTex;
            half cavity = IN.color.r;
            half4 pore = tex2D(_Detail, uv * 22);
            half4 bead = tex2D(_Detail, uv * 9.3 + .2);
            half humidity = saturate((_Sweat - .28) * 1.4);
            half wet = bead.a * humidity;
            half3 pigment = tex2D(_MainTex, uv).rgb * _Color.rgb;
            o.Albedo = pigment * lerp(half3(.39,.21,.16), half3(1,1,1), cavity)
                     * (1 + .18 * (pore.b - .5) + .06 * (bead.b - .5) - wet * .15);
            half3 normal = tex2D(_BumpMap, uv).xyz * 2 - 1;
            normal.xy = normal.xy * .76 + (pore.rg - .5) * .24 + (bead.rg - .5) * (.065 + wet * .55);
            o.Normal = normalize(normal);
            o.Specular = cavity * (.28 + _Sweat * .81 + wet * .68);
            o.Gloss = (.22 + .98 * grain(uv * 205)) * (.72 + pore.b * .56) + wet * 2.6;

            // what the punches have left: redness, then bruising with the rise it makes, then blood, wet over everything
            float2 f = face(IN.uv_MainTex).xy;
            half3 mark = tex2D(_Marks, f).rgb;
            half red = max(mark.b, max(welt(IN.uv_MainTex, _WeltL), welt(IN.uv_MainTex, _WeltR)) * (0.45 + grain(IN.uv_MainTex * 130)));
            o.Albedo *= lerp(half3(1, 1, 1), half3(1.06, 0.6, 0.56), saturate(red));
            o.Albedo *= lerp(half3(1, 1, 1), half3(0.4, 0.26, 0.6), mark.r);
            o.Normal = normalize(o.Normal - float3(tex2D(_Marks, f + float2(0.006, 0)).r - mark.r, tex2D(_Marks, f + float2(0, 0.006)).r - mark.r, 0) * 1.1);
            o.Albedo = lerp(o.Albedo, half3(0.16, 0.004, 0.003), mark.g);
            o.Specular = max(o.Specular, mark.g);
            o.Gloss = lerp(o.Gloss, 1.5, mark.g);
            o.Emission = o.Albedo * ShadeSH9(half4(WorldNormalVector(IN, o.Normal), 1)) * cavity + _EmissionColor.rgb;
        }
        ENDCG
    }
}
