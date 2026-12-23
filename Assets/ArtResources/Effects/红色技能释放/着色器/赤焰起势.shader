Shader "WorldIsMine/Effects/赤焰起势"
{
    Properties
    {
        [HideInInspector] _CastStart ("起始时间", Float) = -1000
        _Ember ("赤焰", Color) = (1,0.045,0.008,1)
        _Gold ("金光", Color) = (1,0.56,0.095,1)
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
                // 圆弧使用初始半径比例、旋转角、升高距离，飞火直接保存位移。
                float4 motion : TEXCOORD1;
            };
            struct Varyings
            {
                float4 pos : SV_POSITION;
                half4 light : TEXCOORD0;
                half2 edge : TEXCOORD1;
            };

            // 地面冲击、上扬焰带和飞火共用时间轴；时间窗外的整条带直接退场。
            Varyings vert(Input v)
            {
                UNITY_SETUP_INSTANCE_ID(v);
                Varyings o = (Varyings)0;
                float start = UNITY_ACCESS_INSTANCED_PROP(Cast, _CastStart);
                float t = start < -900 ? 0.16 : _Time.y-start;
                float k = (t-v.uv.z)*v.uv.w;
                if (k <= 0 || k >= 1)
                {
                    o.pos = float4(2,2,2,1);
                    return o;
                }
                float u = v.uv.y;
                float ease = k*(2-k);
                float3 p = v.vertex.xyz;
                float alpha = smoothstep(0,0.105,k)*(1-smoothstep(0.24,1,k));
                if (v.motion.w < 0)
                {
                    // 飞火向外抛洒，落下前收暗。
                    p += v.motion.xyz*ease;
                    p.y += k*(1-k)*3.5;
                }
                else
                {
                    float s,c;
                    sincos(v.motion.y*ease,s,c);
                    p.xz = float2(p.x*c-p.z*s,p.x*s+p.z*c)*lerp(v.motion.x,1,ease);
                    p.y += v.motion.z*k;
                    if (v.motion.w > 0)
                    {
                        // 焰带沿切线逐段点亮，末段从根部向尖端消散。
                        p.y *= 0.32+0.68*ease;
                        alpha *= smoothstep(0,0.18,k*2.85-u*0.54)*(1-smoothstep(0.32,0.8,k-u*0.31));
                    }
                }
                o.pos = UnityObjectToClipPos(float4(p,1));
                o.light = half4(v.color.rgb,alpha*v.color.a);
                o.edge = half2(v.uv.x,0.1+0.18*v.color.b);
                return o;
            }

            // 同一条带内渐变出深红外缘、金线和发亮的细芯，避免多层透明面叠加。
            half4 frag(Varyings i) : SV_Target
            {
                half d = abs(i.edge.x);
                half e = saturate(1-d);
                half thin = saturate(1-abs(i.edge.x-i.edge.y)*3.94h);
                half core = thin*thin;
                half halo = e*e;
                half3 color = _Ember.rgb*(0.58h*e+0.88h*halo)*i.light.r
                            + _Gold.rgb*(0.5h*halo+thin)*i.light.g
                            + half3(0.68h,0.75h,0.84h)*core*i.light.b;
                half opacity = saturate((e*0.84h+core)*i.light.r + thin*i.light.g);
                return half4(color*_Power,opacity)*i.light.a;
            }
            ENDCG
        }
    }
}
