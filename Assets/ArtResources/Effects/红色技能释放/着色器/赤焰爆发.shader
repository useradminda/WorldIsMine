Shader "WorldIsMine/Effects/赤焰爆发"
{
    Properties
    {
        [HideInInspector] _CastStart ("起始时间", Float) = -1000
        _Ember ("赤焰", Color) = (1,0.025,0.008,1)
        _Gold ("金光", Color) = (1,0.49,0.055,1)
        _Power ("亮度", Range(0.5,1.5)) = 1
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Pass
        {
            Blend One OneMinusSrcAlpha
            Cull Off
            ZWrite Off
            ColorMask RGB
            CGPROGRAM
            #pragma target 3.0
            #pragma multi_compile_instancing
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            UNITY_INSTANCING_BUFFER_START(Cast)
                UNITY_DEFINE_INSTANCED_PROP(float, _CastStart)
            UNITY_INSTANCING_BUFFER_END(Cast)
            half4 _Ember, _Gold;
            half _Power;

            struct Input
            {
                UNITY_VERTEX_INPUT_INSTANCE_ID
                float4 vertex : POSITION;
                half4 color : COLOR;
                // 横向坐标、带内进度、起始时间、寿命倒数。
                float4 uv : TEXCOORD0;
                // 前三项为运动向量或形变参数，第四项指定光带类型。
                float4 motion : TEXCOORD1;
            };
            struct Varyings
            {
                float4 pos : SV_POSITION;
                half4 light : TEXCOORD0;
                half2 edge : TEXCOORD1;
            };

            // 施法起手以同一个时间戳驱动收束、爆闪、冲击和余烬，未激活的图元不产生片元。
            Varyings vert(Input v)
            {
                UNITY_SETUP_INSTANCE_ID(v);
                Varyings o = (Varyings)0;
                float start = UNITY_ACCESS_INSTANCED_PROP(Cast, _CastStart);
                float t = start < -900 ? 0.155 : _Time.y - start;
                float k = (t-v.uv.z)*v.uv.w;
                if (k <= 0 || k >= 1)
                {
                    o.pos = float4(2,2,2,1);
                    return o;
                }

                float u = v.uv.y;
                float ease = k*(2-k);
                float3 p = v.vertex.xyz;
                float mode = v.motion.w;
                float fade = smoothstep(0,0.07,k)*(1-smoothstep(0.23,1,k));
                float hot = 1;
                if (mode < 0.5)
                {
                    // 开始时由外围向腰下聚拢，末端快速收紧。
                    p = lerp(p,v.motion.xyz,k*k);
                    fade = smoothstep(0,0.21,k)*(1-smoothstep(0.79,1,k));
                }
                else if (mode < 1.5)
                {
                    // 脚下的气浪只向外推进，各段独立消散。
                    p.xz *= lerp(v.motion.x,1,1-(1-k)*(1-k)*(1-k));
                    p.y += v.motion.y*ease;
                    fade *= 1-smoothstep(0.36,0.94,k);
                }
                else if (mode < 2.5)
                {
                    // 斜向喷射先打出亮锋，再收起拖尾。根部消失后只留下分离的尖端。
                    float inv = 1-k;
                    float head = 1-inv*inv*inv*inv;
                    float tail = smoothstep(0.09,0.97,k);
                    float3 axis = v.motion.xyz;
                    float3 offset = p-axis*u;
                    p = axis*(0.14+0.86*lerp(tail,head,u)) + offset*((0.45+0.55*head)*(1-tail*0.9));
                    p.y += 0.26+0.9*k;
                    fade *= 1-smoothstep(0.24+0.36*u,0.64+0.36*u,k);
                    hot = 1-smoothstep(0.08,0.65,k)*0.57;
                }
                else if (mode < 3.5)
                {
                    // 余烬沿抛物线散落，飞远时逐渐暗红。
                    p += v.motion.xyz*ease;
                    p.y += k*(1-k)*5;
                    hot = 1-k*k;
                }
                else
                {
                    // 仅短促的中心闪光朝向相机，气浪和焰锋保持世界空间的纵深。
                    float3 view = UnityObjectToViewPos(float3(0,v.motion.z,0));
                    view.xy += p.xy*lerp(v.motion.x,1,ease);
                    o.pos = mul(UNITY_MATRIX_P,float4(view,1));
                }
                if (mode < 3.5) o.pos = UnityObjectToClipPos(float4(p,1));
                o.light = half4(v.color.r,v.color.gb*hot,v.color.a*fade);
                o.edge = half2(v.uv.x,mode == 2 ? 0.12 : 0);
                return o;
            }

            // 用同一张网格的横向坐标过渡出朱红外焰、金色切面和炽白细芯。
            half4 frag(Varyings i) : SV_Target
            {
                half e = saturate(1-abs(i.edge.x));
                half ridge = saturate(1-abs(i.edge.x-i.edge.y)*2.26h);
                half core = ridge*ridge;
                half3 color = _Ember.rgb*e*(0.76h+0.78h*e)*i.light.r
                            + _Gold.rgb*(0.63h*e+ridge)*i.light.g
                            + half3(0.73h,1.04h,0.85h)*core*i.light.b;
                half opacity = saturate(e*1.23h*i.light.r+ridge*0.62h*i.light.g);
                return half4(color*_Power,opacity)*i.light.a;
            }
            ENDCG
        }
    }
}
