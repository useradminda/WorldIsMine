Shader "WorldIsMine/Effects/移形换位"
{
    Properties
    {
        [PerRendererData] _Formation ("起始时间与持续时长", Vector) = (0,0,0,0)
        [HDR] _Jade ("玉色阵光", Color) = (0.12,1.05,1.02,1)
        [HDR] _Gold ("金色卦爻", Color) = (1.35,0.87,0.32,1)
        _Ink ("水墨底色", Color) = (0.012,0.061,0.123,1)
    }
    SubShader
    {
        Tags { "Queue"="Transparent-10" "RenderType"="Transparent" "IgnoreProjector"="True" "DisableBatching"="True" }
        Pass
        {
            Cull Off
            ZWrite Off
            Blend One OneMinusSrcAlpha
            ColorMask RGB
            CGPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "UnityCG.cginc"

            UNITY_INSTANCING_BUFFER_START(FormationProps)
                UNITY_DEFINE_INSTANCED_PROP(float4, _Formation)
            UNITY_INSTANCING_BUFFER_END(FormationProps)
            half4 _Ink, _Jade, _Gold;

            struct FormationVertex
            {
                float4 vertex : POSITION;
                // 分区坐标、层号、方位编号。
                float4 shape : TEXCOORD0;
                // 内中外三爻的断开标记，升腾层复用为宽高、速度和相位。
                float4 motion : TEXCOORD1;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct FormationFragment
            {
                float4 pos : SV_POSITION;
                half4 shape : TEXCOORD0;
                half4 detail : TEXCOORD1;
                half2 light : TEXCOORD2;
                half2 local : TEXCOORD3;
            };

            // 在阵法所在平面旋转坐标。
            float2 spin(float2 p, float a)
            {
                float s, c;
                sincos(a, s, c);
                return float2(c*p.x-s*p.y, s*p.x+c*p.y);
            }

            // 出阵时快速展开到技能半径，太极游动、卦爻轮转和外环升腾均使用同一个计时。
            FormationFragment vert(FormationVertex v)
            {
                UNITY_SETUP_INSTANCE_ID(v);
                FormationFragment o;
                float2 clock = UNITY_ACCESS_INSTANCED_PROP(FormationProps, _Formation).xy;
                float age = clock.y > 0 ? max(0, _Time.y-clock.x) : _Time.y + 1;
                float remain = clock.y > 0 ? clock.y-age : 1;
                float entry = saturate(1-age*3.6);
                float fade = saturate(age*13) * saturate(remain*3.2);
                float3 p = v.vertex.xyz;
                float kind = v.shape.z;
                float angle = age*0.21 - entry*entry*0.63;
                o.shape = v.shape;
                o.local = 0;
                o.detail = v.motion;
                o.light = half2(fade, 0.5 + 0.5*sin(age*3.8));
                float2 offset = 0;
                if (kind < 0.5)
                {
                    o.shape.xy = spin(v.shape.xy, age*0.98);
                }
                else if (kind < 2.5)
                {
                    // 转到每一卦各自的直角坐标，三道爻线保持平直。
                    o.local = spin(p.xz, v.shape.w * 0.785398) / 15;
                    float a = (v.shape.w + v.shape.x*0.5)*0.785398;
                    float crest = saturate(cos(2*a - age*2.32));
                    crest *= crest;
                    o.detail.w = crest*crest;
                }
                else if (kind < 3.5)
                {
                    // 环形光幕从地面渐隐，三股流光沿外环反向攀升。
                    angle = v.motion.z * age;
                    float flow = sin(v.shape.x*16.0 + age*4.6 + v.motion.w);
                    p.y *= 1 + 0.11*flow;
                    o.detail.z = 0.8 + 0.2*flow;
                }
                else
                {
                    // 空中光屑沿圆周缓慢升起，保持小尺寸，避免遮挡兵线。
                    float life = frac(age*v.motion.z + v.motion.w);
                    angle = age*0.57;
                    p.y += v.motion.y*life;
                    p.xz *= 1 - life*life*0.15;
                    float strength = 4*life*(1-life);
                    offset = v.shape.xy * float2(0.82,2.2) * v.motion.x * strength;
                    o.detail.x = strength;
                }
                p.xz = spin(p.xz,angle) * (1-0.78*entry*entry);
                float3 viewPos = UnityObjectToViewPos(p);
                viewPos.xy += offset;
                o.pos = mul(UNITY_MATRIX_P, float4(viewPos, 1));
                return o;
            }

            // 像素宽度补偿，避免小尺寸的细线在斜视时突然消失。
            half lineAA(half d, half width, half aa)
            {
                return saturate((width + aa - abs(d)) / (2*aa));
            }

            // 圆盘内以两条半圆边界描出阴阳鱼和反色鱼眼。
            half4 taiji(half2 uv, half pulse)
            {
                half r = length(uv);
                half aa = max(0.003h, fwidth(r)*0.57h);
                half2 eye = half2(uv.x,abs(uv.y)-0.395h);
                half d = length(eye);
                half edge = uv.y >= 0 ? max(uv.x,0.395h-d) : min(uv.x,d-0.395h);
                half yang = smoothstep(-aa,aa,edge);
                yang = lerp(yang,1-yang,1-smoothstep(0.115h-aa,0.115h+aa,d));
                half disk = 1-smoothstep(0.79h-aa,0.79h+aa,r);
                half3 fill = lerp(_Ink.rgb + _Jade.rgb*0.11h*r,half3(0.72h,0.97h,0.89h),yang);
                half3 c = lerp(_Ink.rgb,fill,disk);
                c += _Jade.rgb * (lineAA(r-0.81h,0.022h,aa) + 0.37h*lineAA(r-0.96h,0.014h,aa));
                c += _Gold.rgb * (lineAA(r-0.882h,0.012h,aa) + 0.52h*lineAA(d-0.13h,0.012h,aa)*disk);
                c += _Jade.rgb * (0.12h + 0.09h*pulse)*saturate(1-abs(r-0.81h)*6);
                return half4(c,0.81h);
            }

            // 先天八卦的八个分区，使用网格中的三爻标记绘制阴阳爻。
            half4 trigrams(half2 uv, half4 detail, half2 coords)
            {
                half x = abs(uv.x);
                half r = uv.y;
                half aa = max(0.001h,fwidth(r)*0.55h);
                half w = max(0.003h,fwidth(uv.x)*0.55h);
                half a = max(0.001h,fwidth(coords.y)*0.56h);
                half b = max(0.001h,fwidth(coords.x)*0.56h);
                half3 dy = abs(coords.y-half3(0.486h,0.564h,0.642h));
                half3 rows = saturate((0.021h+a-dy)/(2*a));
                half gap = 1-smoothstep(0.024h-b,0.024h+b,abs(coords.x));
                half bars = dot(rows,1-detail.xyz*gap)*(1-smoothstep(0.126h-b,0.126h+b,abs(coords.x)));
                half aura = saturate(1-min(dy.x,min(dy.y,dy.z))*18)*saturate(3-abs(coords.x)*16);
                half sides = lineAA(x-1,0.018h,w) * saturate(1-abs(r-0.575h)*7);
                half lines = lineAA(r-0.721h,0.005h,aa) + 0.6h*lineAA(r-0.743h,0.002h,aa);
                half3 c = _Ink.rgb + _Jade.rgb*(0.056h+0.13h*detail.w) + _Gold.rgb*aura*0.18h;
                c += _Gold.rgb * (0.70h*bars + 0.54h*lines + 0.47h*sides);
                c += _Jade.rgb * (0.37h*bars*detail.w+0.52h*lineAA(r-0.422h,0.004h,aa));
                return half4(c,0.66h+0.13h*bars);
            }

            // 外圈的八枚菱形阵眼、玉环和刻度标出真实传送半径。
            half4 rim(half2 uv, half crest)
            {
                half x = abs(uv.x);
                half r = uv.y;
                half aa = max(0.001h,fwidth(r)*0.55h);
                half w = max(0.003h,fwidth(uv.x)*0.55h);
                half d = abs(r-0.892h)+x*0.46h;
                half mark = lineAA(d-0.078h,0.009h,aa);
                half gem = 1-smoothstep(0.041h-aa,0.041h+aa,d);
                half ticks = lineAA(frac(x*5+0.5h)-0.5h,0.075h,w*5);
                ticks *= lineAA(r-0.806h,0.023h,aa) * smoothstep(0.10h,0.19h,x);
                half arc = lineAA(r-0.892h,0.005h,aa)*smoothstep(0.18h,0.29h,x);
                half edge = lineAA(r-0.992h,0.008h,aa);
                half glow = saturate(1-abs(r-0.986h)*17);
                half alpha = (0.36h+0.22h*mark)*(1-smoothstep(0.976h,1.023h,r));
                half3 c = _Ink.rgb*alpha+_Gold.rgb*(mark+ticks*0.65h+0.64h*lineAA(r-0.953h,0.004h,aa));
                c += _Jade.rgb*(edge+arc+0.29h*glow+gem)*(0.61h+crest*0.73h);
                return half4(c,saturate(alpha + edge*0.42h+0.19h*gem));
            }

            // 仅阵盘压暗地面，离地的光弧及微粒按亮度叠加。
            half4 frag(FormationFragment i) : SV_Target
            {
                half kind = i.shape.z;
                half2 uv = i.shape.xy;
                half4 col;
                if (kind < 0.5h)
                    col = taiji(uv,i.light.y);
                else if (kind < 1.5h)
                    col = trigrams(uv,i.detail,i.local);
                else if (kind < 2.5h)
                    col = rim(uv,i.detail.w);
                else if (kind < 3.5h)
                {
                    half h = 1-uv.y;
                    half ribbon = exp2(-57*(uv.y-0.5h)*(uv.y-0.5h));
                    half beam = lerp(0.82h*h*h,ribbon + 0.31h*(1-abs(uv.y*2-1)),i.detail.y);
                    col = half4(_Jade.rgb * i.detail.x * i.detail.z * beam,saturate(beam * i.detail.x * 0.32h));
                }
                else
                {
                    half d = saturate(1-abs(uv.x)-abs(uv.y));
                    col = half4(lerp(_Jade.rgb,_Gold.rgb,i.shape.w)*d*i.detail.x*1.68h,0.25h*d);
                }
                return col*i.light.x;
            }
            ENDCG
        }
    }
    FallBack Off
}