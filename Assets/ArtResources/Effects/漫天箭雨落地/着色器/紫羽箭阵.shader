Shader "WorldIsMine/Effects/漫天箭雨/紫羽箭阵"
{
    Properties
    {
        [PerRendererData] _RainStart ("起始时间和转角", Vector) = (0,0,1,0)
        _Violet ("箭雨主色", Color) = (0.45,0.125,1,1)
        [HDR] _Light ("箭锋亮色", Color) = (1.14,0.86,1.62,1)
        _Strength ("辉光强度", Range(0,2)) = 1
    }
    SubShader
    {
        Tags { "Queue"="Transparent-3" "RenderType"="Transparent" "IgnoreProjector"="True" "DisableBatching"="True" }
        Pass
        {
            Blend One OneMinusSrcAlpha
            Cull Off
            ZWrite Off
            CGPROGRAM
            #pragma target 3.5
            #pragma vertex RainVertex
            #pragma fragment RainColor
            #pragma multi_compile_instancing
            #include "UnityCG.cginc"

            UNITY_INSTANCING_BUFFER_START(RainData)
                UNITY_DEFINE_INSTANCED_PROP(float4, _RainStart)
            UNITY_INSTANCING_BUFFER_END(RainData)
            half4 _Violet, _Light;
            half _Strength;

            struct Input
            {
                float4 vertex : POSITION;
                float2 uv : TEXCOORD0;
                float4 hit : TEXCOORD1;
                float2 seed : TEXCOORD2;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Output
            {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
                nointerpolation float4 data : TEXCOORD1;
            };

            // 每支箭独立记录落点、命中时刻和倾角，整场箭雨共用出池时钟。
            Output RainVertex(Input v)
            {
                UNITY_SETUP_INSTANCE_ID(v);
                Output o;
                float4 clock = UNITY_ACCESS_INSTANCED_PROP(RainData, _RainStart);
                float age = clock.y > 0 ? max(0, _Time.y - clock.x) : 0.42;
                float2 hit = v.hit.xy * clock.z + float2(-v.hit.y,v.hit.x) * clock.w;
                float t = age - v.hit.z;
                float kind = v.hit.w;
                float a = v.seed.x;
                float b = v.seed.y;
                float2 uv = v.uv;
                float2 cell = float2(uv.x, 2*uv.y-1);
                float3 ground = float3(hit.x,0.11,hit.y);
                o.uv = uv;
                o.data = float4(kind,t,a,b);

                if (kind < 0.5)
                {
                    o.uv = cell;
                    if (age > 1.24)
                    {
                        o.pos = float4(0,0,-2,1);
                        return o;
                    }
                    o.pos = UnityObjectToClipPos(float4(13.3 * cell.x,0.09,13.3 * cell.y,1));
                    return o;
                }

                // 已消失或尚未开始的图元退化到同一点。
                float life = kind < 1.5 ? 0.48 : kind < 2.5 ? 0.075 : kind < 4.5 ? 1.18 : kind < 5.5 ? 0.16 : 1.28;
                float start = kind < 1.5 || kind > 4.5 ? 0 : -0.173;
                if (t < start || t > life)
                {
                    o.pos = float4(0,0,-2,1);
                    return o;
                }

                if (kind < 1.5)
                {
                    // 接地光斑从箭尖铺开。
                    o.uv = cell;
                    float width = (0.61 + b*0.52) * (0.5 + smoothstep(0,0.14,t));
                    o.pos = UnityObjectToClipPos(float4(ground + float3(cell.x,0,cell.y)*width,1));
                    return o;
                }

                if (kind < 4.5)
                {
                    // 沿各自斜线下落，插地后短促回弹，随后从根部渐隐。
                    float3 axis = normalize(float3(-hit.x*0.023+0.07*(a-0.5),1,-hit.y*0.023-0.12+0.09*(b-0.5)));
                    float3 right = normalize(float3(axis.y,-axis.x,0));
                    float3 front = cross(right,axis);
                    float travel = max(0,-t) * (105 + 20*b);
                    float sunk = 0.84*smoothstep(-0.009,0.018,t) - 0.10*smoothstep(0.018,0.058,t);
                    float len = (0.79+0.32*a)*(1-0.87*smoothstep(0.6+b*0.24,1.18,t));
                    float3 tip = ground + axis*(travel-sunk);
                    o.data.z = smoothstep(-0.173,-0.135,t) * (1-smoothstep(0.57+0.28*b,1.18,t));
                    if (kind < 2.5)
                    {
                        // 尾迹沿箭杆展开，视角变化时宽度轴始终面对相机。
                        float3 baseView = UnityObjectToViewPos(tip);
                        float3 direction = mul((float3x3)UNITY_MATRIX_MV,axis);
                        float3 eye = lerp(-baseView,float3(0,0,1),unity_OrthoParams.w);
                        float3 side = cross(direction,eye);
                        side *= rsqrt(max(dot(side,side),1e-7));
                        float trail = 1-smoothstep(-0.006,0.075,t);
                        float width = (0.61 + a*0.34)*(1-0.55*uv.y);
                        float3 view = baseView + direction*(0.45 + uv.y*(8+6*b)*trail) + side*width*uv.x;
                        o.pos = mul(UNITY_MATRIX_P,float4(view,1));
                        o.data.z *= trail;
                        return o;
                    }
                    float3 p = tip + axis*v.vertex.y*len + right*v.vertex.x + front*v.vertex.z;
                    o.pos = UnityObjectToClipPos(float4(p,1));
                    return o;
                }

                // 命中的闪星和向外溅起的紫色余烬。
                float3 spark = ground;
                float2 size;
                if (kind < 5.5)
                {
                    float pulse = saturate(1-t/0.16);
                    size = float2(1.1,1.56) * pulse * (0.7+0.7*a);
                    spark.y += 0.24;
                    o.data.z = pulse;
                }
                else
                {
                    float end = 0.46 + 0.77 * b;
                    float u = saturate(t/end);
                    float angle = a*6.283185 + (kind > 6.5 ? 2.61 : 0);
                    spark.xz += float2(cos(angle),sin(angle)) * (0.68+1.62*a)*u;
                    spark.y += 0.14 + (1.25+3.3*b)*u*(2-u) - (kind>6.5?2.36:0.46)*u*u;
                    size = float2(0.084,0.37-0.24*u)*(0.7+b);
                    o.data.z = (1-u)*(1-u);
                }
                o.uv = cell;
                float3 viewPos = UnityObjectToViewPos(spark);
                viewPos.xy += size*cell;
                o.pos = mul(UNITY_MATRIX_P,float4(viewPos,1));
                return o;
            }

            // 三次冲击波分别从落点向技能边缘传播。
            half Wave(float r,float t)
            {
                float u = saturate(t*3.6);
                float d = r - 0.895*u*(2-u);
                return saturate(1-abs(d)*34) * (1-u) * step(0,t);
            }

            // 以细圆弧、八向箭纹和半透明底色标出落箭范围。
            half4 Seal(float2 uv,float age)
            {
                float r = length(uv);
                half life = smoothstep(0,0.088,age)*(1-smoothstep(0.61,1.24,age));
                float reach = smoothstep(0,0.14,age);
                float radius = 0.902*(0.73+0.27*reach);
                float d = abs(r-radius);
                float2 p = abs(uv);
                float2 q = float2(max(p.x,p.y),min(p.x,p.y));
                float spoke = min(q.y, (q.x-q.y)*0.7071);
                float marker = abs(spoke*1.38 + abs(r-radius)*0.81-0.055);
                half edge = saturate(1-d*104) * 0.68 + saturate(1-d*13)*0.25;
                half runes = saturate(1-marker*95) + saturate(1-abs(r-radius+0.062)*146)*smoothstep(.06,.14,spoke)*0.46;
                half wave = Wave(r,age-0.20)+Wave(r,age-0.40)+Wave(r,age-0.60);
                half inner = 1-smoothstep(radius-0.145,radius+0.017,r);
                half alpha = life * (0.29*inner + 0.57*edge + 0.56*runes + 0.17*wave);
                half3 ink = half3(0.056,0.019,0.113)*inner;
                half3 glow = _Violet.rgb * (0.72*edge+0.58*wave) + _Light.rgb*(0.76*runes+0.24*wave);
                return half4((ink+glow*_Strength)*life,saturate(alpha));
            }

            // 预乘混合保留箭杆的明暗对比，亮部兼容战场辉光。
            half4 RainColor(Output i) : SV_Target
            {
                float k=i.data.x, t=i.data.y;
                half power = i.data.z;
                float2 uv=i.uv;
                if(k<0.5) return Seal(uv,t);
                half3 violet = _Violet.rgb;
                half3 light = _Light.rgb;
                if(k<1.5)
                {
                    float r2=dot(uv,uv);
                    half glow=saturate(1-r2);
                    half pulse=(1-smoothstep(0.006,0.30,t));
                    half a=glow*glow*(1-smoothstep(0.135,0.48,t));
                    half ring=saturate(1-abs(r2-0.4)*11)*pulse;
                    half3 c=violet*(0.26+0.92*pulse)+light*saturate(1-r2*9)*pulse;
                    return half4((a*c+0.085*ring*light)*_Strength,0.51*a);
                }
                if(k<2.5)
                {
                    float d=abs(uv.x);
                    half core=saturate(1-d*5);
                    half halo=(1-d)*(1-d);
                    half a=power*(1-uv.y);
                    return half4((violet*halo*1.12+light*core*0.9)*a*_Strength,a*halo*0.71);
                }
                if(k<4.5)
                {
                    half live=1-smoothstep(.01,.61,t);
                    half shine=saturate(1-abs(uv.y-0.74)*12);
                    half3 c;
                    if(k<3.5)
                    {
                        c=lerp(half3(0.09,0.037,0.17),half3(0.52,0.36,0.74),uv.x);
                        if(uv.y<0.82)c=lerp(violet,light,uv.x);
                        c+=light*(0.72*shine+0.86*live)*_Strength;
                    }
                    else
                    {
                        c=lerp(violet*0.58,light,0.51*uv.x+0.21*live);
                        c+=half3(0.76,0.54,0.27)*saturate(1-abs(uv.y-0.17)*12);
                    }
                    return half4(c*power,power);
                }
                float2 d=abs(uv);
                half falloff=saturate(1-dot(d,d));
                half intensity=k<5.5 ? saturate(1-min(d.x,d.y)*12)+0.25*falloff : saturate(1-d.x-d.y);
                half a=power*intensity*falloff;
                return half4((light + violet*0.34)*a*_Strength,a*0.35);
            }
            ENDCG
        }
    }
    FallBack Off
}
