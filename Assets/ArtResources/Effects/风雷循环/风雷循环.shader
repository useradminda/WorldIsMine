Shader "WorldIsMine/Effects/风雷循环"
{
    Properties
    {
        [NoScaleOffset] _Track ("风雷轨迹", 2D) = "black" {}
        _Outer ("外侧风带", 2D) = "white" {}
        _Body ("内侧风带", 2D) = "white" {}
        _Mask ("风带溶解", 2D) = "black" {}
        _Dust ("地面尘雾", 2D) = "white" {}
        _Smoke ("上升烟尘", 2D) = "white" {}
        _Stone ("碎石", 2D) = "white" {}
        _Bolt ("电弧", 2D) = "white" {}
        [Toggle(_DISSOLVE)] _Dissolve ("风带使用溶解", Float) = 0
        _Phase ("起始相位（秒）", Float) = 0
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
            #pragma shader_feature_local _DISSOLVE
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            sampler2D _Track, _Outer, _Body, _Mask, _Dust, _Smoke, _Stone, _Bolt;
            float4 _Track_TexelSize, _Outer_ST, _Body_ST, _Mask_ST, _Dust_ST, _Smoke_ST, _Stone_ST, _Bolt_ST;
            float _Phase;

            struct Particle
            {
                float4 basis : POSITION;
                // 依次存储原网格纹理坐标、轨迹列中心、粒子层编号。
                float4 uv : TEXCOORD0;
                half4 tint : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct Varyings
            {
                float4 pos : SV_POSITION;
                float3 uv : TEXCOORD0;
                half4 color : COLOR;
            };

            // 每帧每个粒子占五个像素，依次为三个变换向量、颜色和图集帧偏移。
            float4 ReadTrack(float2 p, float column)
            {
                return tex2Dlod(_Track, float4(p.x + column * _Track_TexelSize.x, p.y, 0, 0));
            }

            // 风柱模型的宽面朝向镜头，绕世界竖轴对齐，保留风带的立体纵深和自身旋转。
            float3 StormToWorld(float3 local)
            {
                float3 right = UNITY_MATRIX_V[0].xyz;
                right.y = 0;
                right *= rsqrt(max(dot(right, right), 0.0001));
                float3 up = float3(0, 1, 0);
                float3 forward = cross(right, up);
                float3 scale = float3(length(unity_ObjectToWorld._m00_m10_m20),
                                      length(unity_ObjectToWorld._m01_m11_m21),
                                      length(unity_ObjectToWorld._m02_m12_m22));
                local *= scale;
                return unity_ObjectToWorld._m03_m13_m23 + right * local.x + up * local.y + forward * local.z;
            }

            // 三批风柱每隔 1.2 秒交替卷起。末批的剩余轨迹已衔接到首帧，出池时可从任意相位显示。
            Varyings vert(Particle v)
            {
                UNITY_SETUP_INSTANCE_ID(v);
                Varyings o;
                float frame = floor(frac((_Time.y + _Phase) / 3.6) * _Track_TexelSize.w);
                float2 p = float2(v.uv.z, (frame + 0.5) * _Track_TexelSize.y);
                half4 color = ReadTrack(p, 3);
                UNITY_BRANCH
                if (color.a <= 0)
                {
                    o.pos = float4(0, 0, 0, 1);
                    o.uv = 0;
                    o.color = 0;
                    return o;
                }

                float4 x = ReadTrack(p, 0);
                float4 y = ReadTrack(p, 1);
                float4 z = ReadTrack(p, 2);
                float layer = v.uv.w;
                if (layer < 1.5)
                {
                    float3 local = float3(dot(x, v.basis), dot(y, v.basis), dot(z, v.basis));
                    o.pos = UnityWorldToClipPos(StormToWorld(local));
                }
                else
                {
                    // 烟尘、碎石和雷电的中心随飞行器运动，四边形始终朝向相机。
                    float3 view = mul(UNITY_MATRIX_V, float4(StormToWorld(x.xyz), 1)).xyz;
                    view.xy += float2(dot(y, v.basis), dot(z, v.basis)) * length(unity_ObjectToWorld._m00_m10_m20);
                    o.pos = mul(UNITY_MATRIX_P, float4(view, 1));
                }
                o.uv = float3(v.uv.xy + ReadTrack(p, 4).xy, layer);
                o.color = color * v.tint;
                return o;
            }

            // 风带和烟尘使用预乘透明度，电弧保留原始叠加发光效果。
            half4 frag(Varyings i) : SV_Target
            {
                float2 uv = i.uv.xy;
                float layer = i.uv.z;
                float2 dx = ddx(uv);
                float2 dy = ddy(uv);
                #define SAMPLE_LAYER(tex) tex2Dgrad(tex, TRANSFORM_TEX(uv, tex), dx * tex##_ST.xy, dy * tex##_ST.xy)
                half4 col;
                UNITY_BRANCH
                if (layer < 0.5)
                    col = SAMPLE_LAYER(_Outer);
                else if (layer < 1.5)
                {
                    col = SAMPLE_LAYER(_Body);
                    #if defined(_DISSOLVE)
                        half mask = SAMPLE_LAYER(_Mask).r;
                        half alpha = col.a * step(mask, i.color.a);
                        return half4(col.rgb * i.color.rgb * alpha, alpha);
                    #endif
                }
                else if (layer < 2.5)
                    col = SAMPLE_LAYER(_Dust);
                else if (layer < 3.5)
                    col = SAMPLE_LAYER(_Smoke);
                else if (layer < 4.5)
                    col = SAMPLE_LAYER(_Stone);
                else
                    col = SAMPLE_LAYER(_Bolt);
                col *= 2 * i.color;
                half a = saturate(col.a);
                return half4(col.rgb * a, layer > 4.5 ? 0 : a);
            }
            ENDCG
        }
    }
    FallBack Off
}
