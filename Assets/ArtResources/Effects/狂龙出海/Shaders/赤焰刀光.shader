Shader "WorldIsMine/Effects/赤焰刀光"
{
    Properties
    {
        [NoScaleOffset] _FlowTex ("流纹与密度", 2D) = "gray" {}
        [HideInInspector] _CastTime ("起始秒", Float) = -10
        _Power ("亮度", Range(0.5, 1.5)) = 1
    }
    SubShader
    {
        Tags {"Queue"="Transparent+5" "RenderType"="Transparent" "IgnoreProjector"="True"}
        Pass
        {
            Blend One OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            CGPROGRAM
            #pragma multi_compile_instancing
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"
            sampler2D _FlowTex;
            #include "TideMotion.cginc"
            // 每条龙只在施放时写入一次时间，共享材质仍可同时播放不同进度。
            UNITY_INSTANCING_BUFFER_START(DragonCast)
                UNITY_DEFINE_INSTANCED_PROP(float, _CastTime)
            UNITY_INSTANCING_BUFFER_END(DragonCast)
            half _Power;
            struct Attributes
            {
                UNITY_VERTEX_INPUT_INSTANCE_ID
                float4 vertex:POSITION;
                float4 color:COLOR;
                float4 life:TEXCOORD0;
                float4 motion:TEXCOORD1;
                half4 edge:TEXCOORD2;
            };
            struct Pixel
            {
                float4 pos:SV_POSITION;
                half4 tint:COLOR;
                half4 edge:TEXCOORD0;
                half2 band:TEXCOORD1;
                float2 uv:TEXCOORD2;
            };

            // 沿角色朝向推进，起手与余波使用同一组局部坐标和时间轴。
            Pixel vert(Attributes i)
            {
                UNITY_SETUP_INSTANCE_ID(i);
                Pixel o = (Pixel)0;
                float t = _Time.y - UNITY_ACCESS_INSTANCED_PROP(DragonCast, _CastTime);
                // 同一条带的顶点一起退场，地面斩痕沿长度依次亮起，单独保留。
                float mode = floor(i.life.w);
                if ((mode > 0 && (t <= i.life.x || t >= i.life.x+i.life.y)) || (mode == 1 && t >= 0.75))
                {
                    o.pos = float4(2,2,2,1);
                    return o;
                }
                float k = saturate((t-i.life.x) / i.life.y);
                float a = smoothstep(0,0.08,k) * (1-smoothstep(i.life.z,1,k));
                float3 p = i.vertex.xyz;
                // 整数部分是运动类型，小数部分依次标记辉光、左沿、尖端和右沿。
                float side = frac(i.life.w)*4 - 2;
                o.band = half2(side < -1 ? 0 : side,0);
                if (mode == 1)
                {
                    // 龙头和鬃须沿中线摆动，尾部只在前锋经过后显现。
                    // 合并同一条轨迹上叠画的红焰、金线和亮芯。
                    o.band.y = side < -1 ? 0 : 1;
                    float trail = -p.z;
                    p = TidePose(p,t,1);
                    a *= smoothstep(0,3,p.z) * (1-smoothstep(0.49,0.75,t+max(0,trail)*0.006));
                }
                else if (mode == 2)
                {
                    // 飞火沿抛物线散开。
                    p += i.motion.xyz * (k*(1.55-0.55*k));
                    p.y += i.motion.w*k*(1-k);
                }
                else if (mode == 3)
                {
                    // 冲击环和地面冲刷痕迹。
                    p.z -= i.motion.z;
                    p.xz *= lerp(i.motion.x,1,1-(1-k)*(1-k));
                    float s,c;
                    sincos(k*i.motion.y,s,c);
                    p.xz = float2(c*p.x-s*p.z,s*p.x+c*p.z);
                    p.z += i.motion.z;
                }
                else if (mode == 4)
                {
                    // 弧形刀光抵达尽头后向两侧张开。
                    float lead = TideLead(t);
                    float burst = smoothstep(0.465,0.62,t);
                    p.z += lead + burst * 1.15;
                    p.x *= 0.53 + 0.47*smoothstep(0,0.14,t) + 0.19*burst;
                    p.x += 0.32*sin(lead*0.315-9*t);
                    o.band.y = 1+i.motion.x;
                    a *= smoothstep(0,2,p.z);
                }
                // 只在局部坐标中滚动纹理，保留原有运动和命中时刻。
                o.uv = float2(i.vertex.x*0.139+i.vertex.y*0.053,i.vertex.z*0.055+t*1.21);
                o.pos = UnityObjectToClipPos(float4(p,1));
                o.edge = half4(i.edge.rgb * _Power,i.edge.a)*a;
                o.tint = half4(i.color.rgb * _Power,i.color.a)*a;
                return o;
            }

            // 用同一张流纹打散原先的连续亮线，并把火星保留在高温区域。
            half4 frag(Pixel i):SV_Target
            {
                half3 f = tex2D(_FlowTex,i.uv).rgb;
                half x = abs(i.band.x);
                // 弧形刀口偏向迎敌一侧，背面只留窄金线和渐隐的深红火尾。
                if (i.band.y > 1.5h)
                {
                    half d = abs(i.band.x - 0.39h);
                    half sharp = saturate(1.0h-d*6.2h);
                    half blade = saturate(1.0h-d*2.45h);
                    half tail = saturate((1.0h-x)*1.6h)*(0.24h+f.r*0.8h+f.b*0.38h);
                    half strength = i.band.y > 2.5h ? 0.68h : 1.0h;
                    half3 rgb = half3(0.96,0.048,0.009)*tail + half3(1.0,0.51,0.067)*blade
                              + half3(0.5,0.79,0.81)*sharp;
                    return half4(rgb*i.tint.r,saturate(tail*0.66h+blade)*i.tint.a)*strength;
                }
                half4 c = lerp(i.tint,i.edge,saturate(x*2.17h))*saturate((1-x)*1.85h);
                half fire = saturate((f.r-0.22h)*1.72h + f.g*0.42h);
                half glow = fire*(0.46h+fire*0.55h)+f.b*0.42h;
                c.rgb = c.rgb * half3(0.94,0.60,0.50) + c.r*half3(0.08,0.20,0.045)*(f.g+f.b);
                if (i.band.y > 0.5h)
                {
                    half strand = saturate(1-x*2.9h);
                    half core = saturate(1-x*7.0h);
                    c.rgb += (half3(0.86,0.37,0.022)*strand+half3(0.84,0.69,0.35)*core)*i.tint.r;
                }
                return c*glow;
            }
            ENDCG
        }
    }
}
