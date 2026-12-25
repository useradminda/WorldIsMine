Shader "WorldIsMine/Effects/飞石落地回放"
{
    Properties
    {
        [NoScaleOffset] _Frames ("落地粒子曲线", 2D) = "black" {}
        [NoScaleOffset] _Spikes ("冲击扬尘", 2D) = "black" {}
        [NoScaleOffset] _Ground ("地面焦痕", 2D) = "black" {}
        [NoScaleOffset] _Dust ("飞散烟尘", 2D) = "black" {}
        [NoScaleOffset] _Smoke ("浓烟", 2D) = "black" {}
        [NoScaleOffset] _Ember ("浮烟", 2D) = "black" {}
        [NoScaleOffset] _Flash ("爆闪", 2D) = "black" {}
        [PerRendererData] _ImpactReplay ("起始时间、投石类型、烟尘变化与播放模式", Vector) = (0,0,0,0)
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" "DisableBatching"="True" }
        Pass
        {
            ZWrite Off
            Cull Off
            Blend One OneMinusSrcAlpha
            ColorMask RGB
            CGPROGRAM
            #pragma target 3.5
            #pragma multi_compile_instancing
            #pragma multi_compile_particles
            #pragma vertex Vert
            #pragma fragment Frag
            #include "UnityCG.cginc"

            #ifdef SOFTPARTICLES_ON
            UNITY_DECLARE_DEPTH_TEXTURE(_CameraDepthTexture);
            #endif
            sampler2D _Frames, _Spikes, _Ground, _Dust, _Smoke, _Ember, _Flash;
            float4 _Frames_TexelSize;
            UNITY_INSTANCING_BUFFER_START(Impact)
                UNITY_DEFINE_INSTANCED_PROP(float4, _ImpactReplay)
            UNITY_INSTANCING_BUFFER_END(Impact)

            struct Input
            {
                float4 vertex : POSITION;
                float4 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct Output
            {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
                half4 color : TEXCOORD1;
                nointerpolation float layer : TEXCOORD2;
                #ifdef SOFTPARTICLES_ON
                float4 depth : TEXCOORD3;
                #endif
            };

            // 每个粒子三行数据，位置与旋转连续插值，图集坐标保持离散。
            Output Vert(Input v)
            {
                UNITY_SETUP_INSTANCE_ID(v);
                Output o = (Output)0;
                float4 play = UNITY_ACCESS_INSTANCED_PROP(Impact, _ImpactReplay);
                float age = play.w > 0 ? max(0, _Time.y - play.x) : fmod(_Time.y, 2.2);
                float slot = (play.y + play.z * 2) * 49 + v.uv.z;
                float2 uv = (float2(min(age * 60, 90), slot * 3) + .5) * _Frames_TexelSize.xy;
                float2 row = float2(0, _Frames_TexelSize.y);
                o.color = tex2Dlod(_Frames, float4(uv + row * 2, 0, 0));
                if (age >= 1.5 || o.color.a <= 0)
                {
                    o.pos = float4(2,2,2,1);
                    return o;
                }
                float4 center = tex2Dlod(_Frames, float4(uv, 0, 0));
                float4 axis = tex2Dlod(_Frames, float4(uv + row, 0, 0));
                float3 p = center.xyz;
                float2 side = axis.xy * v.vertex.x + float2(-axis.y,axis.x) * v.vertex.y;
                o.layer = v.uv.w;
                if (o.layer == 0) p += v.vertex.xyz * axis.x;
                if (o.layer == 1) p.xz += side;
                float3 view = UnityObjectToViewPos(p);
                // 地面层贴地，烟尘始终朝向当前相机。
                if (o.layer > 1)
                    view.xy += side * length(unity_ObjectToWorld._m00_m10_m20);
                o.pos = mul(UNITY_MATRIX_P, float4(view,1));
                #ifdef SOFTPARTICLES_ON
                o.depth = ComputeScreenPos(o.pos);
                o.depth.z = -view.z;
                #endif
                o.uv = v.uv.xy + round(float2(center.w, axis.w) * 2) * .5;
                return o;
            }

            // 原贴图分别走普通透明或叠加混合，所有层共用一次绘制。
            half4 Frag(Output i) : SV_Target
            {
                float2 dx = ddx(i.uv), dy = ddy(i.uv);
                half4 tex;
                UNITY_BRANCH if (i.layer == 0) tex = tex2Dgrad(_Spikes, i.uv, dx, dy);
                else if (i.layer == 1) tex = tex2Dgrad(_Ground, i.uv, dx, dy);
                else if (i.layer == 2) tex = tex2Dgrad(_Dust, i.uv, dx, dy);
                else if (i.layer == 3) tex = tex2Dgrad(_Smoke, i.uv, dx, dy);
                else if (i.layer == 4) tex = tex2Dgrad(_Ember, i.uv, dx, dy);
                else tex = tex2Dgrad(_Flash, i.uv, dx, dy);
                half4 col = tex * i.color;
                #ifdef SOFTPARTICLES_ON
                // 轻烟原有的移动端材质不使用软粒子。
                if (i.layer != 4)
                {
                    float surface = LinearEyeDepth(SAMPLE_DEPTH_TEXTURE_PROJ(_CameraDepthTexture, UNITY_PROJ_COORD(i.depth)));
                    col.a *= saturate(surface - i.depth.z);
                }
                #endif
                half alpha = saturate(col.a);
                return half4(col.rgb * alpha, (i.layer == 2 || i.layer == 5) ? 0 : alpha);
            }
            ENDCG
        }
    }
}