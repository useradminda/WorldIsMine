Shader "WorldIsMine/Effects/法师普攻弹头"
{
    Properties
    {
        [HDR] _Body ("弹芯颜色", Color) = (1,0.05,0,0.51)
        [HDR] _Glow ("辉光颜色", Color) = (3,0.14,0.04,1)
        [PerRendererData] _LaunchTime ("发射时间", Float) = -1
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" "DisableBatching"="True" }
        Pass
        {
            Cull Off
            ZWrite Off
            Blend One OneMinusSrcAlpha
            ColorMask RGB
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "UnityCG.cginc"

            UNITY_INSTANCING_BUFFER_START(Bolt)
                UNITY_DEFINE_INSTANCED_PROP(float, _LaunchTime)
            UNITY_INSTANCING_BUFFER_END(Bolt)
            half4 _Body, _Glow;

            struct Vertex
            {
                float4 vertex : POSITION;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct Varyings
            {
                float4 pos : SV_POSITION;
                half4 color : TEXCOORD0;
            };

            // 原弹头每半秒发射一层，前后各用零点三秒淡入淡出。
            Varyings vert(Vertex v)
            {
                UNITY_SETUP_INSTANCE_ID(v);
                float age = max(0, _Time.y - UNITY_ACCESS_INSTANCED_PROP(Bolt, _LaunchTime));
                float phase = frac(age * 2) * 0.5;
                half pulse = saturate(phase / 0.3) + step(0.5, age) * saturate((0.5 - phase) / 0.3);
                // 第一层使用透明混合，第二层仅叠加高亮，纵向渐变随网格插值。
                half opacity = saturate(v.uv.y * 1.1) * _Body.a * pulse;
                half shine = saturate(v.uv.y * 1.066 - 0.033) * pulse;
                Varyings o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.color = lerp(half4(_Body.rgb * opacity, opacity), half4(_Glow.rgb * shine, 0), v.uv.x);
                return o;
            }

            // 颜色已在顶点合成，无需逐像素采样弹头渐变图。
            half4 frag(Varyings i) : SV_Target { return i.color; }
            ENDCG
        }
    }
    FallBack Off
}