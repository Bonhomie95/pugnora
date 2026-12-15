// Camera flashes in the crowd: every card is one camera, which now and then fires for an instant.
// The more excited the crowd, the more often. uv0 = card corner (-1..1), uv1.x = the camera's own seed.
Shader "Pugnora/Flash"
{
    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "IgnoreProjector" = "True" }
        Pass
        {
            Blend One One
            ZWrite Off
            Cull Off
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            float _CrowdExcite;

            struct appdata { float4 vertex : POSITION; float2 corner : TEXCOORD0; float2 seed : TEXCOORD1; };
            struct v2f { float4 pos : SV_POSITION; float2 corner : TEXCOORD0; };

            v2f vert(appdata v)
            {
                float slot = floor(_Time.y * 11.0 + v.seed.x * 17.0);
                float roll = frac(sin(slot * 91.7 + v.seed.x * 417.3) * 4375.85);
                float fired = step(1.0 - (0.0015 + _CrowdExcite * 0.03), roll);
                float3 world = mul(unity_ObjectToWorld, v.vertex).xyz;
                world += (UNITY_MATRIX_V[0].xyz * v.corner.x + UNITY_MATRIX_V[1].xyz * v.corner.y) * 0.13 * fired;
                v2f o;
                o.pos = UnityWorldToClipPos(world);
                o.corner = v.corner;
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float a = saturate(1.0 - length(i.corner));
                return fixed4(float3(0.95, 0.97, 1.0) * (a * a * 1.4), 1);
            }
            ENDCG
        }
    }
}
