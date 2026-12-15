// A day-old beard: it only darkens the skin under it, so it takes the same light and shadow as the face
// (a cut-out can only make a hard patch, and a see-through layer of its own would not be shadowed).
// uv2.x is how far inside its own edge each point is, in metres.
Shader "Pugnora/Stubble"
{
    Properties
    {
        _Color ("Hair", Color) = (0.1,0.06,0.04,1)
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent-10" }
        Pass
        {
            Blend DstColor Zero
            ZWrite Off
            Offset -1, -1
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"

            fixed4 _Color;

            struct appdata { float4 vertex : POSITION; float2 uv : TEXCOORD0; float2 uv2 : TEXCOORD1; };
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; float inside : TEXCOORD1; };

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex); o.uv = v.uv; o.inside = v.uv2.x;
                return o;
            }

            float hash(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }
            float grain(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                f = f * f * (3 - 2 * f);
                return lerp(lerp(hash(i), hash(i + float2(1, 0)), f.x), lerp(hash(i + float2(0, 1)), hash(i + 1), f.x), f.y);
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float2 p = i.uv * 1100;
                float n = lerp(grain(p), 0.5, saturate(length(fwidth(p)) - 0.6));    // smaller than a pixel: an even tone
                return fixed4(lerp(1, _Color.rgb, smoothstep(0, 0.014, i.inside) * (0.1 + 0.7 * n)), 1);
            }
            ENDCG
        }
    }
}
