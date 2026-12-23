Shader "WorldIsMine/Effects/气灼八荒"
{
    Properties
    {
        [PerRendererData] _AuraStart ("起始时间", Float) = -1
        [HDR] _Core ("气刃亮部", Color) = (0.47,1.61,0.77,1)
        [HDR] _Edge ("旋流边缘", Color) = (0.021,0.95,0.51,1)
        _Radius ("外圈半径", Range(1,10)) = 10
        _Interval ("脉冲间隔", Range(0.1,2)) = 0.5
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" "DisableBatching"="True" }
        Pass
        {
            Blend One OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            ColorMask RGB

            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "UnityCG.cginc"

            UNITY_INSTANCING_BUFFER_START(Spiral)
                UNITY_DEFINE_INSTANCED_PROP(float, _AuraStart)
            UNITY_INSTANCING_BUFFER_END(Spiral)
            half4 _Core, _Edge;
            float _Radius, _Interval;

            struct InputVertex
            {
                float4 vertex : POSITION;
                // 纵向进度、距刃线的横向偏移、构件编号、亮度。
                float4 shape : TEXCOORD0;
                // 角速度、初始相位、起伏幅度、锐度。
                float4 motion : TEXCOORD1;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct OutputVertex
            {
                float4 pos : SV_POSITION;
                half4 detail : TEXCOORD0;
                half3 hot : TEXCOORD1;
                half3 cool : TEXCOORD2;
            };

            // 在世界水平面旋转三维气刃，保持地面范围不受锁定目标高度影响。
            OutputVertex vert(InputVertex v)
            {
                UNITY_SETUP_INSTANCE_ID(v);
                OutputVertex o;
                float t = max(0, _Time.y - UNITY_ACCESS_INSTANCED_PROP(Spiral, _AuraStart));
                float start = 1 - saturate(t * 3.7);
                float pulse = frac(t / _Interval);
                pulse = 1 - smoothstep(0, 0.42, pulse);
                float3 p = v.vertex.xyz;
                float u = v.shape.x;
                float kind = v.shape.z;
                float phase = v.motion.y;
                float power = v.shape.w;
                float angle = t * v.motion.x;
                float gold = 0;
                float edge = 0;
                if (kind < 0.5)
                {
                    // 八段环边与八个锋尖固定在伤害半径附近。
                    power *= 0.75 + 0.54 * pulse;
                    gold = 0.57;
                }
                else if (kind < 2.5)
                {
                    // 两道主刃和分叉尾丝交错抬升，起手从脚下向外铺开。
                    float wave = sin(phase + t * 7.2 - 9.0 * u);
                    p.y += v.motion.z * wave;
                    p.xz *= 1 + 0.026 * wave + 0.022 * pulse;
                    angle -= 0.42 * start;
                    power *= (0.89 + 0.12 * wave + 0.24 * pulse);
                    gold = smoothstep(.26, .92, u);
                    edge = 1 - step(1.5,kind);
                }
                else
                {
                    // 火星在独立的相位中升起、散开并淡出。
                    float life = frac(phase + t * v.motion.z);
                    p.y += life * 3.2;
                    p.xz *= 0.85 + 0.18 * life;
                    power *= 4 * life * (1 - life);
                    gold = 1;
                }

                float s, c;
                sincos(angle, s, c);
                p.xz = float2(c * p.x - s * p.z, s * p.x + c * p.z) * (_Radius * 0.1 * (1 - 0.76 * start * start));
                p.y *= 1 - 0.84 * start;
                float3 center = unity_ObjectToWorld._m03_m13_m23;
                o.pos = UnityWorldToClipPos(center + p);
                o.detail = half4(v.shape.y, power * saturate(t * 11), v.motion.w, edge);
                o.hot = lerp(_Core.rgb, half3(1.92,1.28,0.32), gold);
                o.cool = lerp(_Edge.rgb, half3(1.4,0.50,0.024), gold);
                return o;
            }

            // 用窄亮芯、半透明翠色刃面和柔光形成连续轮廓，无需采样纹理或屏幕颜色。
            half4 frag(OutputVertex i) : SV_Target
            {
                half side = i.detail.x;
                half d = side * side;
                half light = exp2(-d * i.detail.z);
                half falloff = saturate(1 - abs(side));
                half veil = falloff * falloff;
                // 刃面内侧保留一道偏色的宽亮带。
                half blade = i.detail.w * saturate(1 - abs(side + 0.21h) * 3.9h);
                half power = i.detail.y;
                half3 rgb = power * (i.hot * light + i.cool * (veil * 0.55h + blade * 0.61h));
                half alpha = saturate(power * (veil * 0.62h + light * 0.46h + blade * 0.39h));
                return half4(rgb, alpha);
            }
            ENDCG
        }
    }
    FallBack Off
}
