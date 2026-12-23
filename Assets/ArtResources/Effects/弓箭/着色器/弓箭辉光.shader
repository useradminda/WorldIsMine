Shader "WorldIsMine/Effects/弓箭辉光"
{
    Properties
    {
        [PerRendererData] _ArrowData ("阵营与发射时间", Vector) = (0,-1000,0,0)
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" "DisableBatching"="True" }
        Pass
        {
            ZWrite Off
            Cull Off
            Blend One One
            ColorMask RGB

            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "UnityCG.cginc"

            UNITY_INSTANCING_BUFFER_START(Arrow)
                UNITY_DEFINE_INSTANCED_PROP(float4, _ArrowData)
            UNITY_INSTANCING_BUFFER_END(Arrow)

            struct InputVertex
            {
                float4 vertex : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Interpolators
            {
                float4 pos : SV_POSITION;
                half2 offset : TEXCOORD0;
                half3 core : TEXCOORD1;
                half3 glow : TEXCOORD2;
                half sharpness : TEXCOORD3;
            };

            // 沿弹道的屏幕投影展开面片，计算每支箭的箭芯、柔光及远景抗闪烁宽度。
            Interpolators vert(InputVertex v)
            {
                UNITY_SETUP_INSTANCE_ID(v);
                Interpolators o;
                float2 data = UNITY_ACCESS_INSTANCED_PROP(Arrow, _ArrowData).xy;
                float age = max(_Time.y - data.y, 0.0);
                float3 center = UnityObjectToViewPos(float3(0, 0, -0.12));
                float3 forward = mul((float3x3)UNITY_MATRIX_MV, float3(0,0,1));
                float2 axis = forward.xy - center.xy * (forward.z / min(center.z, -0.01)) * (1 - unity_OrthoParams.w);
                float lenSq = dot(axis, axis);
                float2 dir = lenSq > 0.00001 ? axis * rsqrt(lenSq) : float2(1,0);
                float2 offset = v.vertex.xy;
                center.xy += dir * offset.x * lerp(0.42, 1.0, saturate(lenSq * 4.0)) + float2(-dir.y, dir.x) * offset.y;
                o.pos = mul(UNITY_MATRIX_P, float4(center,1));
                o.offset = offset;

                // 出池当帧弹道尚未更新，避免在目标脚下提前闪光。
                half visible = step(0.0001, age);
                half power = visible * (1.064h + 0.716h * smoothstep(0.29, 0.33, age));
                half green = lerp(0.53h, 0.36h, saturate(age * 4.0));
                o.core = lerp(half3(1,green,0.045h), half3(0.285h,0.828h,1), data.x) * power;
                o.glow = lerp(half3(1,0.13h,0.074h), half3(0.225h,0.49h,1), data.x) * (visible * 0.68h * saturate(age * 2.32));
                float pixel = abs(2.0 * o.pos.w / (_ScreenParams.y * UNITY_MATRIX_P._m11));
                o.sharpness = rcp(max(0.0026, 0.31 * pixel * pixel));
                return o;
            }

            // 在一次加色混合中叠加高亮箭芯和柔光，保留超过一的亮度供泛光采样。
            half4 frag(Interpolators i) : SV_Target
            {
                half2 p = i.offset * i.offset;
                half streak = exp2(-dot(p, half2(2.05h, i.sharpness)));
                half halo = exp2(-dot(p, half2(1.24h, 5.95h)));
                return half4(i.core * streak + i.glow * halo, 0);
            }
            ENDCG
        }
    }
    FallBack Off
}
