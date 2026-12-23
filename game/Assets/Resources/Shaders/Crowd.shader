// Ringside people, chairs and risers: vertex colours under the ring lamps, fading into the dark row by row.
// uv = (each person's own beat, height above their floor): they stir in their seats and bounce when it gets exciting.
Shader "Pugnora/Crowd"
{
    SubShader
    {
        Tags { "RenderType" = "Opaque" }
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            float _CrowdExcite;

            struct appdata { float4 vertex : POSITION; float3 normal : NORMAL; fixed4 color : COLOR; float2 uv : TEXCOORD0; };
            struct v2f { float4 pos : SV_POSITION; half3 col : TEXCOORD0; };

            v2f vert(appdata v)
            {
                float3 world = mul(unity_ObjectToWorld, v.vertex).xyz;
                float beat = v.uv.x, h = saturate(v.uv.y);
                float t = _Time.y;
                world.x += sin(t * 0.8 + beat) * 0.016 * h;
                world.z += sin(t * 0.63 + beat * 1.7) * 0.016 * h;
                world.y += max(0, sin(t * (7.5 + sin(beat)) + beat * 3.1)) * 0.085 * _CrowdExcite * h;
                float3 n = UnityObjectToWorldNormal(v.normal);
                float facing = saturate(dot(n, normalize(float3(0, 5.0, 0) - world)) * 0.8 + 0.2);
                float reach = saturate(1.0 - (max(abs(world.x), abs(world.z)) - 5.4) * 0.2);   // the back rows sink into the dark
                float rim = pow(1.0 - saturate(dot(n, normalize(_WorldSpaceCameraPos - world))), 3.0);
                float3 albedo = v.color.rgb;
            #ifndef UNITY_COLORSPACE_GAMMA
                albedo = GammaToLinearSpace(albedo);
            #endif
                v2f o;
                o.pos = UnityWorldToClipPos(world);
                o.col = albedo * (float3(.008,.014,.03) + float3(.74,.78,.92) * facing * reach * (.135 + .12 * _CrowdExcite))
                      + float3(.009,.022,.055) * rim * reach + float3(.001,.003,.008);
                return o;
            }

            fixed4 frag(v2f i) : SV_Target { return fixed4(i.col, 1); }
            ENDCG
        }
    }
}
