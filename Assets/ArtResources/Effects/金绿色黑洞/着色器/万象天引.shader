Shader "WorldIsMine/Effects/万象天引"
{
    Properties
    {
        [PerRendererData] _Vortex ("开始时间、持续时长与主天体缩放", Vector) = (0,0,0,0)
        [NoScaleOffset] _Flow ("漩涡扰动", 2D) = "gray" {}
        [HDR] _Jade ("翡翠流光", Color) = (0.12,1.14,0.57,1)
        [HDR] _Gold ("熔金光环", Color) = (1.85,1.1,0.24,1)
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "IgnoreProjector"="True" "DisableBatching"="True" "RenderType"="Transparent" }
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

            sampler2D _Flow;
            half4 _Gold, _Jade;
            UNITY_INSTANCING_BUFFER_START(VortexProps)
                UNITY_DEFINE_INSTANCED_PROP(float4, _Vortex)
            UNITY_INSTANCING_BUFFER_END(VortexProps)

            struct InputVertex
            {
                float4 vertex : POSITION;
                // 局部坐标、层号、光强。层号依次为涡盘、引流丝、星屑、暗核和掠光。
                float4 shape : TEXCOORD0;
                // 起始角、时间偏移、速度、初始高度。
                float4 motion : TEXCOORD1;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct Varyings
            {
                float4 pos : SV_POSITION;
                float4 shape : TEXCOORD0;
                float3 phase : TEXCOORD1;
                half2 axis : TEXCOORD2;
            };

            // 从同一实例时间轴驱动涡盘展开、光屑加速内落和暗核闭合。
            Varyings vert(InputVertex v)
            {
                UNITY_SETUP_INSTANCE_ID(v);
                Varyings o;
                float3 timing = UNITY_ACCESS_INSTANCED_PROP(VortexProps,_Vortex).xyz;
                // 没有关联飞行器时，允许在编辑器单独循环查看预制体。
                float duration = timing.y > 0 ? timing.y : 5.0;
                float age = timing.y > 0 ? max(0, _Time.y - timing.x) : frac((_Time.y + 1.4) / duration) * duration;
                float time = age * 5.0 / duration;
                float open = 1 - pow(saturate(1 - time * 3.6), 3);
                float close = smoothstep(4.64,4.99,time);
                float flash = saturate(1 - abs(time - 0.17) * 4.8) + saturate(1 - abs(time - 4.88) * 10);
                float spin = time * 1.34 + close * 1.45;
                float size = open * (1 - close);
                float3 p = v.vertex.xyz;
                float kind = v.shape.z;
                float intensity = v.shape.w;
                float3 center = unity_ObjectToWorld._m03_m13_m23;
                float scale = length(unity_ObjectToWorld._m00_m10_m20);
                float sphere = open * (1 - smoothstep(4.78, 5.0, time)) * (1 + 0.026 * sin(time * 6.2));
                float3 up = float3(0,2.24 * sphere,0);
                // 补偿小天体缩放引起的高度差，使双星与主星的可见核心共线。
                center.y += max(0.0, timing.z - scale) * up.y;
                float3 right = UNITY_MATRIX_V[0].xyz;
                float3 high = UNITY_MATRIX_V[1].xyz;
                float sn, cs;
                sincos(spin,sn,cs);
                o.axis = half2(cs,sn);

                if (kind < 1.5)
                {
                    // 涡盘由外向内抬升，悬空的流丝沿不同弧度汇入暗核。
                    p.xz = float2(p.x * cs - p.z * sn, p.x * sn + p.z * cs);
                    if (kind > 0.5)
                    {
                        float wave = sin(v.motion.x + 8.0 * v.shape.x - time * 5.8);
                        p.y += 0.24 * wave;
                        // 沿弧线在屏幕上的法向展开，避免低视角下侧边窄到只剩断点。
                        float2 delta = v.motion.yz;
                        float3 tangent = float3(delta.x * cs - delta.y * sn, 1.8, delta.x * sn + delta.y * cs);
                        float2 normal = normalize(float2(-dot(tangent,high),dot(tangent,right)));
                        p += (normal.x * right + normal.y * high) * v.motion.w * 0.78;
                        intensity *= 0.86 + 0.27 * wave;
                    }
                    p *= size;
                }
                else if (kind < 2.5)
                {
                    // 每片星屑各有速度和高度，越靠近中心径向速度越快。
                    float life = frac(time * v.motion.z + v.motion.y);
                    float radius = 10.0 - 8.9 * life * life;
                    float angle = v.motion.x + life * (1.65 + life * 2.9);
                    float s, c;
                    sincos(angle,s,c);
                    float3 origin = float3(c * radius, lerp(v.motion.w, 2.24, life), s * radius);
                    float2 local = p.xy;
                    if (kind < 2.1)
                    {
                        // 把碎光的长轴贴近吸入轨迹，头部亮，尾部渐隐。
                        float angular = radius * (1.65 + life * 5.8);
                        float3 tangent = float3(-s * angular - c * life * 17.8,2.24 - v.motion.w,c * angular - s * life * 17.8);
                        float2 along = normalize(float2(dot(tangent,right),dot(tangent,high)));
                        local = along * p.x * (1.3 + life) + float2(-along.y,along.x) * p.y * 0.64;
                    }
                    p = (origin + right * local.x + high * local.y) * size;
                    intensity *= saturate(life * 5.0) * saturate((0.96 - life) * 8.0);
                }
                else
                {
                    // 核心保持圆形，外层涡盘随相机俯仰自然透视。
                    p = up + (right * p.x + high * p.y) * sphere;
                }
                o.pos = UnityWorldToClipPos(center + scale * p);
                o.shape = float4(v.shape.xyz,intensity);
                o.phase = float3(time, flash, saturate(time * 16) * saturate((5 - time) * 18));
                return o;
            }

            // 在烘好的极坐标上进行一次扰动采样，生成层次不同的弯曲吸积流。
            half4 Disc(float2 uv, float t)
            {
                half r = uv.y;
                half3 noise = tex2D(_Flow, float2(uv.x + r * 0.69 - t * 0.055, r * 1.39 + t * 0.34)).rgb;
                half wind = uv.x + r * (1.21h - r * 0.43h) + 0.083h * (noise.g - 0.5h);
                half d = abs(frac(wind * 3.0h) - 0.5h);
                half secondary = abs(frac(wind * 6.0h + noise.b * 0.16h) - 0.5h);
                half flame = exp2(-d * d * 56) + 0.42h * exp2(-secondary * secondary * 130);
                half heat = saturate(1.39h - r * 2.08h + noise.b * 0.27h);
                half mist = saturate((1.00h - r + 0.095h * (noise.b - 0.5h)) * 3.3h);
                half swirl = (0.10h + flame * 0.69h) * (0.40h + noise.g * 0.58h) + noise.r * 0.15h;
                half3 rgb = lerp(_Jade.rgb, _Gold.rgb, heat * heat) * swirl;
                half alpha = saturate(0.67h + heat * 0.34h + flame * 0.18h);
                return half4(rgb * mist, alpha * mist);
            }

            // 以不透明暗核压住中心流线，叠加随角度变化的金色亮边和衍射光。
            half4 Horizon(half2 p, half2 axis, half flash)
            {
                half r = length(p);
                half d = r - 1;
                half glint = dot(p, axis);
                half energy = 0.53h + 0.44h * saturate(glint * glint) + flash * 0.52h;
                half rim = exp2(-d*d*1050.0h);
                half glow = exp2(-abs(d)*6.6h);
                half inner = smoothstep(0.63h,1.0h,r);
                half alpha = 1 - smoothstep(1.01h,1.65h,r);
                half3 rgb = half3(0.006h,0.012h,0.018h) + inner * half3(0.09h,0.034h,0.006h);
                rgb += energy * (_Gold.rgb * (rim + 0.55h * glow) + half3(0.3h,0.56h,0.44h) * rim);
                return half4(rgb * alpha,alpha);
            }

            // 单次绘制完成暗核、流体、金丝和星屑的预乘透明混合。
            half4 frag(Varyings i) : SV_Target
            {
                float kind = i.shape.z;
                half2 uv = i.shape.xy;
                half power = i.shape.w;
                half flash = i.phase.y;
                half4 col;
                if (kind < 0.5)
                {
                    col = Disc(i.shape.xy, i.phase.x);
                }
                else if (kind > 2.5 && kind < 3.5)
                {
                    col = Horizon(uv, i.axis, flash);
                }
                else if (kind > 1.5 && kind < 2.5)
                {
                    half2 q = abs(uv);
                    half dotLight = exp2(-dot(q,q) * 23.0h);
                    half beams = saturate(1 - min(q.x,q.y)*18) * saturate(1 - max(q.x,q.y));
                    half2 trail = half2(uv.x - 0.14h, uv.y);
                    half streak = exp2(-dot(trail * trail, half2(4.1h,27))) * saturate(uv.x + 0.93h);
                    half fleck = kind < 2.1 ? streak : dotLight + beams * 0.59h;
                    col = half4(half3(1.82h,1.43h,0.57h),0.58h) * (fleck * power);
                }
                else
                {
                    half d = uv.y * uv.y;
                    half lineLight = exp2(-d * 26.0h) + 0.28h * exp2(-d * 5.0h);
                    half hot = kind > 3.5 ? 1.0h : smoothstep(0.21h, 0.92h, uv.x);
                    col = half4(lerp(_Jade.rgb,_Gold.rgb,hot),0.56h) * (lineLight * power);
                }
                col.rgb *= 1 + flash * 0.31h;
                return col * i.phase.z;
            }
            ENDCG
        }
    }
    FallBack Off
}
