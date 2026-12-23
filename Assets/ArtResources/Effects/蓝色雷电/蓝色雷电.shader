Shader "WorldIsMine/Effects/ReinforcementLightning"
{
    Properties
    {
        [HideInInspector] _StrikeTiming ("起始时间与寿命倒数", Vector) = (0,0,0.065,0)
        _Core ("雷芯颜色", Color) = (1,1,0.98,1)
        _Edge ("电弧颜色", Color) = (0.15,0.93,1,1)
        _Aura ("外沿颜色", Color) = (0.035,0.32,0.53,1)
        _Contrast ("亮地描边强度", Range(0,1)) = 0.84
        _Intensity ("发光强度", Range(0,2)) = 1
        _Width ("雷束宽度", Range(0.5,2)) = 1
    }
    SubShader
    {
        Tags { "Queue"="Transparent+10" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Pass
        {
            Blend One OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            ColorMask RGB
            CGPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #pragma shader_feature_local_vertex _MESH_STRIKE
            #pragma multi_compile_instancing
            #include "UnityCG.cginc"
            half4 _Core, _Edge, _Aura;
            half _Intensity, _Width, _Contrast;

            #if defined(_MESH_STRIKE)
            UNITY_INSTANCING_BUFFER_START(StrikeProps)
                UNITY_DEFINE_INSTANCED_PROP(float4, _StrikeTiming)
            UNITY_INSTANCING_BUFFER_END(StrikeProps)
            #endif

            // 网格法线保存电弧切向，纹理坐标保存带宽、分层编号和段内进度。
            struct Input
            {
                float4 vertex : POSITION;
                float3 direction : NORMAL;
                #if defined(_MESH_STRIKE)
                UNITY_VERTEX_INPUT_INSTANCE_ID
                #else
                float4 color : COLOR;
                #endif
                float2 uv : TEXCOORD0;
            };
            // 在同一次绘制中传递各段的局部时间、能量和横向坐标。
            struct Data
            {
                float4 pos : SV_POSITION;
                float4 info : TEXCOORD0;
                float2 coord : TEXCOORD1;
            };

            // 新版按实例起始时间播放，备份的粒子版仍使用透明度传递进度。
            Data vert(Input v)
            {
                Data o;
                #if defined(_MESH_STRIKE)
                UNITY_SETUP_INSTANCE_ID(v);
                float4 timing = UNITY_ACCESS_INSTANCED_PROP(StrikeProps, _StrikeTiming);
                // 未运行游戏的预制体预览固定在主击帧，运行时到达末帧后不再循环。
                float age = saturate((_Time.y - timing.x) * timing.y + timing.z);
                #else
                float age = saturate(1-v.color.a);
                #endif
                // 主雷在播放时间的前 3% 触地，约 23 毫秒，落地阶段单独计时。
                const float hit = 0.03;
                float t = saturate((age-hit)/(1-hit));
                float k = floor(v.uv.y);
                float u = (frac(v.uv.y)-0.05)/0.9;
                float2 xy = float2(v.uv.x,u*2-1);
                float3 view = UnityObjectToViewPos(v.vertex.xyz);
                float w = abs(v.uv.x);
                float e = 1;
                float tint = -0.14;
                if (k < 6)
                {
                    float3 dir = mul((float3x3)UNITY_MATRIX_MV,v.direction);
                    float2 side = float2(dir.y,-dir.x);
                    side *= rsqrt(max(dot(side,side),0.0001));
                    if (k < 4)
                    {
                        float echo = step(1.5,k);
                        float fork = k-2*echo;
                        // 网格的纵向进度按真实高度烘焙，分叉到达时间与其根部保持一致。
                        float h = saturate(u);
                        float travel = lerp(hit,hit*0.75,echo);
                        float clock = age-(hit+0.098)*echo;
                        float arrival = travel*(1-h)*(1+0.32*h);
                        float since = clock-arrival;
                        float front = 1-smoothstep(0.003,0.043,since);
                        float impact = clock-travel;
                        float surge = smoothstep(-0.005,0.012,impact);
                        float fade = 1-smoothstep(0.026,0.143,impact+0.041*h);
                        e = smoothstep(-0.005,0.009,since)*fade;
                        e *= 0.55+0.56*front+0.46*surge;
                        e *= (1-0.23*echo)*(1-0.31*fork)*(1-smoothstep(0.88,1.0,h));
                        tint += 0.22*echo+0.23*fork;
                        w *= 0.68+0.36*front+0.30*surge;
                    }
                    else if (k < 5)
                    {
                        e = smoothstep(0.000,0.046,t-u*0.093)*(1-smoothstep(0.24,0.72,t+0.12*u));
                        e *= (0.74+0.24*cos(55*t-u*6))*(1-smoothstep(0.8,1.0,u));
                        tint = 0.22;
                    }
                    else
                    {
                        // 火星按网格中的初速向外抛射，沿竖直方向回落。
                        float a = saturate((t-0.012)*1.19);
                        view += dir*(a*(2-a)*w*10-(1-u)*0.39*(1-a));
                        view += mul((float3x3)UNITY_MATRIX_MV,float3(0,-1.52*a*a,0));
                        w = (0.026+0.098*u)*(1-0.65*a);
                        e = smoothstep(0.001,0.047,t)*(1-smoothstep(0.25,0.95,t))*(0.15+u);
                        tint = -0.35;
                    }
                    view.xy += side*sign(v.uv.x)*w*_Width;
                    xy.x = sign(v.uv.x);
                }
                else if (k > 6.5) view.xy += xy*1.72;
                o.pos = mul(UNITY_MATRIX_P,float4(view,1));
                // 已经熄灭的雷束不再覆盖屏幕像素。
                if (k < 4 && age > hit*1.75+0.098+0.143) o.pos = float4(2,2,2,1);
                o.coord = xy;
                o.info = float4(k,t,e,tint);
                return o;
            }

            // 绘制白色电芯、蓝紫辉光和落点波纹，远景用屏幕导数平滑细线。
            half4 frag(Data i) : SV_Target
            {
                float2 xy = i.coord;
                float k = i.info.x, t = i.info.y, e = i.info.z;
                float r = length(xy);
                half3 rgb;
                half opacity;
                if (k < 5.5)
                {
                    float d = abs(xy.x);
                    float aa = clamp(fwidth(xy.x)*0.44,0.01,0.46);
                    // 增大白芯在远处的像素覆盖，保留浅青内沿和较暗的青灰外沿。
                    float core = (1-smoothstep(0.095-aa,0.145+aa,d))*min(1.0,0.31/aa);
                    float rim = 1-smoothstep(0.125-aa,0.28+aa,d);
                    float halo = exp2(-d*4.8);
                    float outline = 1-smoothstep(0.30-aa,0.54+aa,d);
                    float hot = saturate(0.71-i.info.w);
                    rgb = _Core.rgb * core * (1.14+0.23*hot)
                        + lerp(_Aura.rgb,_Edge.rgb,0.77+0.23*hot)*rim*0.86 + _Aura.rgb*halo*0.76;
                    // 预乘混合额外压低亮背景透过率，只在电弧边缘拉开明暗。
                    opacity = saturate(max(rim,outline*_Contrast)+0.14*halo);
                    if (k > 4.5) rgb += 0.46*rim*_Core.rgb;
                }
                else if (k < 6.5)
                {
                    float a = saturate(t*2.12);
                    float radius = 0.13+0.78*a*(2-a);
                    float d = abs(r-radius);
                    float wave = (1-smoothstep(0.18,0.55,t))*smoothstep(0.0,0.018,t);
                    float aa = clamp(fwidth(r),0.002,0.05);
                    float ring = (1-smoothstep(0.009,0.019+aa,d))*wave;
                    float arc = smoothstep(-0.3,0.35,cos(atan2(xy.y,xy.x+0.00001)*5-7*t));
                    float second = (1-smoothstep(0.004,0.013+aa,abs(r-radius*0.81)))*arc*wave;
                    float glow = exp2(-d*15)*wave;
                    float baseFade = pow(saturate(1-r),2)*(1-smoothstep(0.28,0.98,t))*smoothstep(0.00,0.044,t);
                    rgb = _Edge.rgb*(0.47*ring+0.48*second+0.26*glow) + _Core.rgb*(ring*0.71+second*0.36)
                        + _Aura.rgb*(baseFade*0.35+glow*0.2);
                    opacity = saturate(0.77*baseFade+ring*.76+.54*second+glow*(0.4+0.48*_Contrast));
                }
                else
                {
                    float spike = exp2(-abs(xy.y)*60-abs(xy.x)*4.6);
                    float flash = exp2(-r*5.9);
                    e = smoothstep(0,.009,t)*(1-smoothstep(.068,.29,t))*(.72+.28*cos(32*t-.48));
                    rgb = _Core.rgb*(spike*1.46+flash*1.2) + _Edge.rgb*(flash*1.35+spike*0.3) + _Aura.rgb*pow(saturate(1-r),3)*0.51;
                    opacity = saturate(spike+flash+0.30*pow(saturate(1-r),3));
                }
                return half4(rgb*e*_Intensity,saturate(opacity*e*_Intensity));
            }
            ENDCG
        }
    }
}