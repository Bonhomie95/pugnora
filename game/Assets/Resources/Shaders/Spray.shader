// Droplets thrown off a punch: a soft-edged mark in the vertex colour, unlit, over whatever is behind.
Shader "Pugnora/Spray"
{
    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "IgnoreProjector" = "True" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            struct appdata { float4 vertex : POSITION; fixed4 colour : COLOR; float2 corner : TEXCOORD0; };
            struct v2f { float4 pos : SV_POSITION; fixed4 colour : COLOR; float2 corner : TEXCOORD0; };

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.colour = v.colour;
                o.corner = v.corner;
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                return fixed4(i.colour.rgb, i.colour.a * saturate((1 - length(i.corner)) * 2.2));
            }
            ENDCG
        }
    }
}
