Shader "Pugnora/Contact"
{
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent+1" }
        Pass
        {
            ZWrite Off Cull Off Blend DstColor Zero
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            struct v2f { float4 pos:SV_POSITION; half3 local:TEXCOORD0; };
            v2f vert(appdata_base v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.local = half3(v.texcoord.xy * 2 - 1, unity_ObjectToWorld[1][1]);
                return o;
            }
            half4 frag(v2f i) : SV_Target
            {
                half r = dot(i.local.xy,i.local.xy);
                half dim = 1 - (.54 * exp2(-5*r) + .39 * exp2(-19*r)) * saturate(i.local.z);
                return half4(dim,dim,dim,1);
            }
            ENDCG
        }
    }
}
