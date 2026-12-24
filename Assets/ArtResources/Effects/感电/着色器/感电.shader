Shader "WorldIsMine/Effects/感电"
{
    Properties
    {
        [HDR] _Core ("电弧亮芯", Color) = (2.3,0.49,0.31,1)
        [HDR] _Rim ("电弧外沿", Color) = (0.94,0.009,0.012,1)
        _FlashRate ("每秒变换次数", Float) = 13
    }
    SubShader
    {
        Tags { "Queue"="Transparent+5" "RenderType"="Transparent" "IgnoreProjector"="True" "DisableBatching"="True" }
        Pass
        {
            Cull Off
            ZWrite Off
            Blend One OneMinusSrcAlpha
            ColorMask RGB
            CGPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "UnityCG.cginc"
            half4 _Core, _Rim;
            float _FlashRate;

            struct Input
            {
                float4 vertex : POSITION;
                float4 arc : TEXCOORD0;
                float4 bend : TEXCOORD1;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 pos : SV_POSITION;
                half2 glow : TEXCOORD0;
            };

            // 用整数节拍控制折线的跳变，多单位同时感电时错开明灭。
            float Noise(float x)
            {
                float3 p = frac(x * float3(0.1031,0.1030,0.0973));
                p += dot(p,p.yzx + 33.33);
                return frac((p.x+p.y)*p.z);
            }

            // 顶点按局部轨迹扭动，沿屏幕横向展开细光带，避免俯视时消失。
            Varyings vert(Input v)
            {
                UNITY_SETUP_INSTANCE_ID(v);
                float3 center = unity_ObjectToWorld._m03_m13_m23;
                float seed = dot(floor(center.xz * 0.5), float2(0.713,1.571));
                float tick = floor(_Time.y * _FlashRate + v.arc.z * 0.37 + seed);
                float key = tick * 1.17 + v.arc.z * 9.1;
                float3 p = v.vertex.xyz + v.bend.xyz * (Noise(key + v.bend.w)*2-1);
                float4 view = mul(UNITY_MATRIX_MV, float4(p,1));
                float3 tangent = mul((float3x3)UNITY_MATRIX_MV, float3(-p.z, v.arc.w, p.x));
                float2 side = float2(tangent.y,-tangent.x);
                side *= rsqrt(max(0.0001,dot(side,side)));
                view.xy += side * (v.arc.x * v.arc.y * length(unity_ObjectToWorld._m00_m10_m20));
                Varyings o;
                o.pos = mul(UNITY_MATRIX_P,view);
                o.glow = half2(v.arc.x,0.16 + 0.84 * smoothstep(0.13,0.68,Noise(key)));
                return o;
            }

            // 亮芯和有色辉光共用一次绘制，无需全屏泛光。
            half4 frag(Varyings i) : SV_Target
            {
                half f = saturate(1-abs(i.glow.x));
                half rim = f*f;
                half core = rim*rim;
                return half4((_Core.rgb * core*core + _Rim.rgb * (rim * 1.55))*i.glow.y,saturate(rim*2.35)*i.glow.y);
            }
            ENDCG
        }
    }
}
