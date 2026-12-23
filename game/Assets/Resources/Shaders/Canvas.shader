// Metre-scale linen, chalk, scuffs, and screen-printed rings. All marks share the
// same shadow receiver, so the soles never float on top of a separate logo mesh.
Shader "Pugnora/Canvas"
{
    Properties { _Detail ("Weave", 2D) = "gray" {} }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        CGPROGRAM
        #pragma surface surf Lambert fullforwardshadows addshadow
        #pragma target 3.0
        sampler2D _Detail;
        float _Gym;
        struct Input { float3 worldPos; };
        float stroke(float d, float w) { return saturate(.5 + (w - abs(d)) / max(fwidth(d),.0005)); }
        void surf(Input IN, inout SurfaceOutput o)
        {
            float2 p = IN.worldPos.xz;
            float d = length(p);
            float edge = max(abs(p.x),abs(p.y));
            half dust = tex2D(_Detail,p * .24).b;
            half stain = tex2D(_Detail,p * .042).b;
            half grit = tex2D(_Detail,p * 2.2).b;
            half scuff = tex2D(_Detail,float2(p.x+p.y*.64,p.y-p.x*.64) * float2(.044,1.6)).b;
            half wear = (dust - .5)*.19 + (stain - .5)*.15 + (scuff - .5)*.11 + (grit - .5)*.34;
            float angle = atan2(p.y, p.x + .0001);
            float ticks = stroke(sin(angle * 42), .21) * stroke(d-1.28,.032);
            float ring = stroke(d-1.38,.012) + stroke(d-1.34,.004) + stroke(d-1.18,.025) + ticks;
            float dash = saturate(1 - abs(p.x)*1.63) * stroke(abs(p.y)-.32,.01);
            float seam = stroke(edge-3.23,.007) + stroke(edge-3.16,.004);
            half3 base = lerp(half3(.043,.081,.135), half3(.10,.125,.122),_Gym);
            base *= 1 - .48 * smoothstep(1.3,4.5,d) - .18 * smoothstep(3.23,3.25,edge);
            half3 ink = lerp(half3(.55,.39,.16),half3(.30,.325,.31),_Gym);
            base = lerp(base, ink, saturate(ring + dash + seam * .55) * saturate(.65 + wear * 2.1));
            base *= 1 + wear;
            o.Albedo = base;
        }
        ENDCG
    }
}
