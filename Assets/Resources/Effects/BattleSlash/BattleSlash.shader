Shader "WorldIsMine/Effects/BattleSlash"
{
    Properties
    {
        _MainTex ("刀光方向序列", 2D) = "black" {}
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Pass
        {
            Cull Off ZWrite Off
            Blend One OneMinusSrcAlpha
            CGPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            float _BattleTime;
            UNITY_INSTANCING_BUFFER_START(Strike)
                UNITY_DEFINE_INSTANCED_PROP(float4, _Playback)
            UNITY_INSTANCING_BUFFER_END(Strike)

            // 共享四边形的局部顶点与实例编号。
            struct Input
            {
                float4 vertex : POSITION;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            // 将相邻两帧的坐标和混合比例传给像素阶段。
            struct Output
            {
                float4 position : SV_POSITION;
                float4 frames : TEXCOORD0;
                half mix : TEXCOORD1;
            };

            // 根据水平朝向选取最近的采样方向，并用剩余夹角校正挥击方向。
            Output vert(Input v)
            {
                UNITY_SETUP_INSTANCE_ID(v);
                Output o;
                float3 forward = unity_ObjectToWorld._m02_m12_m22;
                float width = length(forward);
                float2 right = normalize(UNITY_MATRIX_V[0].xz);
                float2 heading = float2(dot(forward.xz, right), dot(forward.xz, float2(right.y,-right.x)));
                float angle = atan2(heading.y, heading.x);
                float sector = round(angle * (8.0 / UNITY_PI));
                float row = sector < 0 ? sector + 16 : sector;
                float sn, cs;
                sincos(angle - sector * (UNITY_PI / 8.0), sn, cs);
                float4 center = mul(UNITY_MATRIX_MV, float4(0,0,0,1));
                center.xy += mul(float2x2(cs, sn, -sn, cs), v.vertex.xy) * width;
                o.position = mul(UNITY_MATRIX_P, center);

                float4 clip = UNITY_ACCESS_INSTANCED_PROP(Strike, _Playback);
                float age = saturate((_BattleTime - clip.y) * clip.z);
                // 反解烘焙时的非均匀时间分布，为出刀阶段留出更多画面。
                float frame = clamp(16.0 * (sqrt(.3364 + 1.68 * age) - .58) / .84 - .5, 0, 15);
                float2 tile = float2(fmod(clip.x, 4), floor(clip.x * .25));
                float2 uv = tile * .25 + (float2(floor(frame), row) + v.uv) / 64.0;
                o.frames = float4(uv, uv + float2(1.0 / 64.0, 0));
                o.mix = frac(frame);
                return o;
            }

            // 图集保存已经乘过透明度的颜色，同时保留原粒子中的加色光效。
            half4 frag(Output i) : SV_Target
            {
                return lerp(tex2D(_MainTex,i.frames.xy),tex2D(_MainTex,i.frames.zw),i.mix);
            }
            ENDCG
        }
    }
}
