Shader "CatchDoll/TrialChamber"
{
    Properties { _Seconds("白场后秒数", Float) = 0 }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
        Pass
        {
            Tags { "LightMode"="SRPDefaultUnlit" }
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float _Seconds;
            CBUFFER_END

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 pos : TEXCOORD0;
                float3 normal : TEXCOORD1;
                float4 face : TEXCOORD2;
                float4 color : COLOR;
            };

            Varyings Vert(float3 pos : POSITION, float3 normal : NORMAL, float4 face : TEXCOORD0, float4 color : COLOR)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(pos);
                o.pos = pos;
                o.normal = normal;
                o.face = face;
                o.color = color;
                return o;
            }

            float Hash21(float2 p)
            {
                float3 q = frac(p.xyx * float3(.1031, .11369, .13787));
                q += dot(q, q.yzx + 19.19);
                return frac((q.x + q.y) * q.z);
            }

            float Mottle(float2 p)
            {
                float2 cell = floor(p), f = frac(p);
                f *= f * (3 - 2 * f);
                return lerp(lerp(Hash21(cell), Hash21(cell + float2(1,0)), f.x),
                            lerp(Hash21(cell + float2(0,1)), Hash21(cell + 1), f.x), f.y);
            }

            float Glow(float2 q) { return rcp(1 + dot(q, q)); }
            float Stripe(float value, float width, float aa)
            {
                return 1 - smoothstep(width - aa, width + aa, abs(value));
            }

            static const float3 alarmTint = float3(1, .035, .012);
            static const float3 paleTint = float3(.56, .85, 1);

            // 两对正交灯带的镜像投影。保留灯具离开视野后的地面反光。
            float Glint(float2 hit, float2 lamp, float2 blur)
            {
                float2 q = abs(hit);
                float a = Glow((q - lamp) / blur);
                float b = Glow((q.yx - lamp) / blur);
                return a * a + b * b;
            }

            float3 TrialFloor(float2 p, float3 eye, float alarm, float power, float stain)
            {
                float radius = length(p);
                float2 folded = float2(min(abs(p.x), abs(p.y)), max(abs(p.x), abs(p.y)));
                float across = folded.x, along = folded.y;
                float aa = max(.001, fwidth(radius) * .6);
                float2 gap = abs(frac(p + .5) - .5);
                float seam = min(gap.x, gap.y);
                float bolts = length(gap - .069);
                float panel = Hash21(floor(p));
                float3 metal = float3(.078, .125, .155) * (.78 + .22 * panel + .16 * stain);

                // 中心警戒圆、分段油漆和一道褪色的门前界线。
                float arc = atan2(across, max(.001, along)) * 15.27887;
                float stripe = Stripe(frac(arc + (radius - 2.05) * 1.9) - .5, .25, aa * 7);
                float paint = Stripe(radius - 2.05, .096, aa) * stripe;
                paint += Stripe(radius - 1.866, .017, aa) + Stripe(radius - 2.228, .012, aa);
                paint += Stripe(along - 3.995, .036, aa) * (1 - smoothstep(1.56, 1.61, across));
                metal = lerp(metal, float3(.72, .343, .053), saturate(paint) * smoothstep(.03, .41, stain));
                metal *= 1 - .74 * Stripe(seam, .009, aa) - .5 * Stripe(bolts, .018, aa);
                metal += paleTint * .04 * Stripe(seam - .017, .005, aa);

                float wall = smoothstep(4.06, 4.83, along + .42 * (1 - smoothstep(1.9, 2.24, across)));
                float3 rgb = metal * (.17 + .67 * power * exp2(-.116 * radius * radius));
                float2 slope = (p - eye.xz) / max(eye.y, .2);
                float2 rough = (stain - .5) * float2(.23, -.14);
                float2 reflected = p + rough;
                float red = Glint(reflected + slope * 1.73, float2(1.85, 4.27), float2(.19,.96));
                red += Glint(reflected + slope * 3.53, float2(0, 4.23), float2(.79,.55));
                red += Glint(reflected + slope, float2(0, 4.55), float2(.31,.63));
                red += .4 * Glow((folded - float2(1.85,4.28)) / float2(.23, 1.32));
                float cold = Glint(reflected + slope * 3.54, float2(3.59,4.46), float2(.48,1.41));
                cold += .54 * Glow((folded - float2(3.59,4.44)) / float2(.49, 1.14));
                cold += .65 * Glow(float2((length(reflected + slope * 3.8) - .91) * 2, 0));
                float polish = (.52 + .57 * stain) * (1 - .65 * Stripe(seam, .015, aa));
                rgb += (alarmTint * alarm * red * .45 + paleTint * cold * power * .36) * polish;
                return rgb * (1 - .81 * wall);
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float tag = floor(i.color.a * 255 + .5);
                float isWall = step(8, tag);
                float kind = tag - 8 * isWall;
                float3 p = i.pos;
                float3 eye = TransformWorldToObject(GetCameraPositionWS());
                float3 view = normalize(eye - p);
                float3 n = normalize(i.normal);
                float2 tex = p.xy + p.z * float2(.44,.83);
                float wear = Mottle(tex * float2(5, 7)) * .58 + Mottle(tex * float2(31, 58)) * .42;
                float impact = exp2(-abs(_Seconds - 5.04) * 9);
                float power = .965 + .035 * sin(_Seconds * 3.5) - .39 * impact;
                float alarm = .76 + .21 * sin(_Seconds * 2.74) + .58 * impact;
                if (kind == 1) return half4(alarmTint * (1.65 * alarm) + .037, 1);
                if (kind == 2) return half4(paleTint * (1.83 * power), 1);
                if (kind == 3) return half4(TrialFloor(p.xz, eye, alarm, power, wear), 1);

                float3 base = i.color.rgb * i.color.rgb;
                float x = abs(p.x);
                if (kind == 4)
                {
                    float u = (x + (p.y + p.z) * .72) * 4.2;
                    base *= .06 + .94 * Stripe(frac(u) - .5, .247, max(.001, fwidth(u)));
                }
                float3 lamp = float3(0, 3.8, -5 * isWall);
                float3 lightDir = normalize(lamp - p);
                float direct = saturate(dot(n, lightDir));
                float spec = pow(saturate(dot(n, normalize(view + lightDir))), 35);
                float2 border = min(i.face.xy, i.face.zw - i.face.xy);
                float bevel = Stripe(min(border.x, border.y), .006, max(.001, .56 * fwidth(min(border.x,border.y))));
                float3 rgb = base * (.12 + power * (.11 + .53 * direct) * paleTint);
                rgb += paleTint * power * (.069 * spec + bevel * (.028 + .058 * direct));
                if (isWall > 0)
                {
                    float2 wallUV = float2(x, p.y);
                    float shaft = max(0, 3.56 - p.y);
                    float bay = Glow((wallUV - float2(3.59,3.53)) / float2(.38 + shaft * .11,1.77));
                    bay *= smoothstep(-.12, .14, 3.56 - p.y);
                    float red = Glow((wallUV - float2(1.85,1.75)) / float2(.135,.63));
                    red += Glow((wallUV - float2(0,3.54)) / float2(.81,.21));
                    red += .65 * Glow((wallUV - float2(0,1.026)) / float2(.266,.113));
                    float doorEdge = max(x - 1.42, max(p.y - 3.11, x + p.y - 4.12));
                    float shadow = smoothstep(-.005,.41, abs(doorEdge)) + smoothstep(.245,.45,-p.z);
                    float ao = (.36 + .64 * saturate(shadow)) * (.33 + .67 * smoothstep(.015, .56, p.y));
                    ao *= 1 - .71 * smoothstep(3.68, 4.64, x);
                    ao *= 1 - .57 * smoothstep(3.69, 4.41, p.y);
                    rgb += paleTint * power * bay * (base * 1.2 + .117);
                    rgb *= ao;
                    rgb += alarmTint * alarm * red * (.174 + base.r * .69);
                }
                else
                {
                    rgb *= .58;
                    rgb += paleTint * power * .095 * Glow(p.xz * .71);
                }
                rgb *= .79 + .39 * wear;
                return half4(rgb, 1);
            }
            ENDHLSL
        }
    }
}
