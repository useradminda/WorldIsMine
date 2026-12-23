Shader "WorldIsMine/Effects/冲击盾向前"
{
    Properties
    {
        [PerRendererData] _Charge ("起始时间与持续时长", Vector) = (0,0,0,0)
        [HDR] _Gold ("气浪外沿", Color) = (1.07,0.45,0.06,1)
        [HDR] _Core ("波峰高光", Color) = (1.52,1.19,0.59,1)
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "IgnoreProjector"="True" "DisableBatching"="True" "RenderType"="Transparent" }
        Pass
        {
            ZWrite Off
            Cull Off
            Blend One One
            ColorMask RGB
            CGPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "UnityCG.cginc"

            UNITY_INSTANCING_BUFFER_START(ChargeProps)
                UNITY_DEFINE_INSTANCED_PROP(float4, _Charge)
            UNITY_INSTANCING_BUFFER_END(ChargeProps)
            half4 _Gold, _Core;

            struct WaveVertex
            {
                float4 vertex : POSITION;
                // 弧线进度、横向偏移、气流类型、强度。
                float4 shape : TEXCOORD0;
                // 光晕比例、相位、流速、高光锐度。
                float4 motion : TEXCOORD1;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct WaveFragment
            {
                float4 pos : SV_POSITION;
                half4 band : TEXCOORD0;
            };

            // 由冲锋起始时间驱动气浪，飞行器只负责跟随武将和确定前进方向。
            WaveFragment vert(WaveVertex v)
            {
                UNITY_SETUP_INSTANCE_ID(v);
                WaveFragment o;
                float2 clock = UNITY_ACCESS_INSTANCED_PROP(ChargeProps, _Charge).xy;
                float age = clock.y > 0 ? max(0, _Time.y - clock.x) : _Time.y + 1;
                float remain = clock.y > 0 ? clock.y - age : 1;
                float enter = saturate(1 - age * 5.8);
                float release = saturate(1 - remain * 5);
                float3 p = v.vertex.xyz;
                float u = v.shape.x;
                float kind = v.shape.z;
                float power = v.shape.w;
                float phase = v.motion.y;
                float t = age * v.motion.z + phase;
                float life = frac(t);

                if (kind < 1.5)
                {
                    // 主浪贴着冲锋前缘，次级波峰从中心向两侧展开并向后消散。
                    float ripple = sin(u * 17.0 - t * 6.283185);
                    p.z += (0.04 + u * 0.14) * ripple;
                    p.y += 0.16 * u * ripple;
                    power *= 0.88 + 0.19 * ripple;
                    if (kind > 0.5)
                    {
                        p.x *= 0.77 + life * 0.49;
                        p.z += 0.57 - life * (2.15 + u * 3.25);
                        p.y += life * (0.5 + u);
                        power *= 4 * life * (1 - life);
                    }
                }
                else if (kind < 2.5)
                {
                    // 长短气丝往两侧分流，尾端随风抖动。
                    float flow = sin(u * 8.0 - t * 6.283185);
                    p.y += flow * u * 0.32;
                    p.x *= 1 + 0.047 * u * flow;
                    p.z += u * flow * 1.04;
                    power *= 0.76 + 0.32 * flow;
                }
                else
                {
                    // 在浪尖处甩出细碎的金光，避免在人物中心堆叠亮斑。
                    p.z -= life * (6.4 + phase * 4.4);
                    p.x += sign(p.x) * life * (1.4 + phase);
                    p.y += life * (phase - 0.42) * 3.1;
                    power *= saturate(life * 7) * saturate((1 - life) * 3.4);
                }

                p.x *= 1 - 0.77 * enter * enter + release * 0.23;
                p.z += -enter * enter * 4.4 + release * 1.8;
                power *= saturate(age * 19) * saturate(remain * 5) * (1 + enter * 0.6);
                o.band = half4(v.shape.y, power, v.motion.x, v.motion.w);
                o.pos = UnityObjectToClipPos(p);
                return o;
            }

            // 控制窄亮边和后侧的金色余辉，波峰以外完全透出场景。
            half4 frag(WaveFragment i) : SV_Target
            {
                half d = i.band.x;
                half core = exp2(-d * d * i.band.w);
                half haze = saturate(1 - abs(d));
                half3 energy = _Core.rgb * core + _Gold.rgb * (haze * haze * i.band.z);
                return half4(energy * i.band.y, 0);
            }
            ENDCG
        }
    }
    FallBack Off
}