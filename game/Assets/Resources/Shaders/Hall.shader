// Inside of the upper bowl or the gym's clerestory. Emissive banks, trusses and
// mullions are drawn in metres, with pixel-width filtering on the small lights.
Shader "Pugnora/Hall"
{
    Properties { _Detail ("Variation", 2D) = "gray" {} }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        Pass
        {
            Cull Front
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"
            sampler2D _Detail;
            float _Gym;
            struct Out { float4 pos : SV_POSITION; float3 p : TEXCOORD0; };
            Out vert(appdata_base v)
            {
                Out o; o.pos = UnityObjectToClipPos(v.vertex); o.p = mul(unity_ObjectToWorld,v.vertex).xyz;
                return o;
            }
            float bar(float d, float w) { return saturate(.5 + (w - abs(d))/max(fwidth(d),.001)); }
            half4 frag(Out i) : SV_Target
            {
                float3 p = i.p;
                float x = abs(p.x)>abs(p.z) ? p.z : p.x;
                float y = p.y;
                float2 uv = float2(x,y);
                half dust = tex2D(_Detail, uv * .45).b;
                half cloud = tex2D(_Detail, uv * .018).b;
                float bank = frac((x + 1.9) / 3.8) * 3.8 - 1.9;
                float2 grid = float2(bank,y-3.41);
                float2 dotUV = frac(grid / .145) - .5;
                float panel = bar(grid.x,.59) * bar(grid.y,.285);
                float lamps = panel * bar(length(dotUV),.32);
                float halo = exp2(-dot(grid,grid)*1.62);
                half3 c = half3(.002,.004,.011) * (.7 + cloud);
                float beam = bar(y-3.85,.031) + bar(y-3,.035) + bar(abs(frac(x*1.1)-.5)*1.72 - (y-3),.027) * bar(y-3.42,.43);
                float ribbon = bar(y-2.68,.076);
                float pixels = .7 + .3 * sin(x*100) * saturate(1 - fwidth(x)*28);
                float blink = step(.994,tex2D(_Detail,floor(uv*5)/256).b) * step(4,y);
                c += half3(.024,.039,.062) * (beam + 1.8 * blink);
                c += half3(.09,.30,.65) * ribbon * pixels * (.42 + .58 * bar(bank,1.67));
                c += half3(.04,.12,.25) * exp2(-abs(y-2.68)*9);
                c += (p.z + p.x < 0 ? half3(.9,.61,.39) : half3(.46,.74,1)) * (.22*halo + .09*panel + 2.6 * lamps);
                if (_Gym > .5)
                {
                    float row = floor(y * 7);
                    float2 brick = frac(float2(x*2.8 + row*.5, y*7));
                    float mortar = bar(brick.x-.5,.483) * bar(brick.y-.5,.46);
                    float tint = tex2D(_Detail, floor(float2(x*2.8+row*.5,y*7))/256).b;
                    c = lerp(half3(.085,.073,.06),half3(.127,.053,.034)*(.52+.7*tint),mortar);
                    c = lerp(half3(.017,.036,.039),c, smoothstep(1.17,1.2,y));
                    c *= (.55 + dust*.3 + cloud*.5) * (.32 + .68*smoothstep(.25,3,y));
                    float window = bar(y-3.15,1.33) * bar(bank,1.47);
                    float frame = bar(frac((bank+.31)/.59)-.5,.04) + bar(frac(y/.64)-.5,.04);
                    float glass = window * saturate(1-frame);
                    c += glass * lerp(half3(.32,.27,.19),half3(.72,.83,.91),saturate(y*.25)) * (.31 + .64*cloud);
                    c += half3(.092,.082,.062) * exp2(-abs(y-2.89)*1.24);
                    c *= 1 - .82 * bar(abs(bank)-1.71,.085);
                }
                if (y > 6.48)
                {
                    float2 cell = abs(frac(p.xz/3.2)-.5);
                    c = half3(.005,.008,.014) + half3(.67,.8,1) * bar(cell.x,.24) * bar(cell.y,.025);
                }
                return half4(c,1);
            }
            ENDCG
        }
    }
}
