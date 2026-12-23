Shader "WorldIsMine/Effects/冲击盾粒子"
{
    Properties
    {
        [PerRendererData] _Charge ("出池时间与持续时长", Vector) = (0,0,0,0)
        [NoScaleOffset] _Track ("五秒粒子轨迹", 2D) = "black" {}
        [NoScaleOffset] _Shield ("盾面", 2D) = "white" {}
        [NoScaleOffset] _Flare ("侧翼流光", 2D) = "white" {}
        [NoScaleOffset] _Wind ("冲锋气流", 2D) = "white" {}
        [HDR] _ShieldTint ("盾面颜色与亮度", Color) = (3.67,2.2382,0.5713,1)
        [HDR] _FlareTint ("流光颜色与亮度", Color) = (11.265,11.265,11.265,1)
        [HDR] _WindTint ("气流颜色与亮度", Color) = (0.749,0.749,0.749,1)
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
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "UnityCG.cginc"

            UNITY_INSTANCING_BUFFER_START(ChargeProps)
                UNITY_DEFINE_INSTANCED_PROP(float4, _Charge)
            UNITY_INSTANCING_BUFFER_END(ChargeProps)

            sampler2D _Track, _Shield, _Flare, _Wind;
            float4 _Track_TexelSize;
            half4 _ShieldTint, _FlareTint, _WindTint;

            struct ParticleVertex
            {
                float4 vertex : POSITION;
                // 原贴图坐标、粒子轨迹起始列、材质编号。
                float4 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct ParticleFragment
            {
                float4 pos : SV_POSITION;
                float3 uv : TEXCOORD0;
                half3 energy : TEXCOORD1;
            };

            // 每行对应原粒子系统的一帧，每个粒子依次占用三行变换向量、颜色和序列帧偏移五个像素。
            float4 ReadTrack(float2 uv, float column)
            {
                return tex2Dlod(_Track, float4(uv.x + column * _Track_TexelSize.x, uv.y, 0, 0));
            }

            // 每次出池从第一帧开始，预制体预览时循环播放。直接取整帧，避免粒子更替时拉出错误的连线。
            ParticleFragment vert(ParticleVertex v)
            {
                UNITY_SETUP_INSTANCE_ID(v);
                ParticleFragment o;
                float2 clock = UNITY_ACCESS_INSTANCED_PROP(ChargeProps, _Charge).xy;
                float age = max(0, _Time.y - clock.x);
                float t = clock.y > 0 ? age / clock.y : frac(_Time.y / 5.0);
                float2 track = float2(v.uv.z, (floor(t * _Track_TexelSize.w) + 0.5) * _Track_TexelSize.y);
                half4 color = ReadTrack(track, 3);
                UNITY_BRANCH
                if (color.a <= 0 || t >= 1)
                {
                    o.pos = float4(0, 0, 0, 1);
                    o.uv = 0;
                    o.energy = 0;
                    return o;
                }

                float3 p = float3(dot(ReadTrack(track, 0), v.vertex),
                                  dot(ReadTrack(track, 1), v.vertex),
                                  dot(ReadTrack(track, 2), v.vertex));
                o.pos = UnityObjectToClipPos(p);
                o.uv = float3(v.uv.xy + ReadTrack(track, 4).xy, v.uv.w);
                half4 tint = v.uv.w < 0.5 ? _ShieldTint : (v.uv.w < 1.5 ? _FlareTint : _WindTint);
                o.energy = color.rgb * color.a * tint.rgb * tint.a;
                return o;
            }

            // 还原原版三个叠加材质的对比度和透明通道，只采样当前层所用的贴图。
            half4 frag(ParticleFragment i) : SV_Target
            {
                float2 uv = i.uv.xy;
                float2 dx = ddx(uv);
                float2 dy = ddy(uv);
                float4 c;
                UNITY_BRANCH
                if (i.uv.z < 0.5)
                {
                    c = tex2Dgrad(_Shield, uv, dx, dy);
                    c.rgb = pow(c.rgb, 5.82);
                }
                else if (i.uv.z < 1.5)
                {
                    c = tex2Dgrad(_Flare, uv, dx, dy);
                    c.rgb = pow(c.rgb, 67.7);
                }
                else
                {
                    c = tex2Dgrad(_Wind, uv, dx, dy);
                }
                return half4(c.rgb * c.a * i.energy, 0);
            }
            ENDCG
        }
    }
    FallBack Off
}
