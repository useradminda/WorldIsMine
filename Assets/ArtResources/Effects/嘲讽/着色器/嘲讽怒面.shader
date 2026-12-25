Shader "WorldIsMine/Effects/嘲讽怒面"
{
    Properties
    {
        _Tint ("整体颜色", Color) = (1,1,1,1)
        _Pulse ("跳动幅度", Range(0,0.25)) = 0.075
        _Speed ("每秒跳动次数", Range(0,5)) = 1.9
    }
    SubShader
    {
        Tags { "Queue"="Transparent+35" "RenderType"="Transparent" "IgnoreProjector"="True" "DisableBatching"="True" }
        Pass
        {
            Cull Off
            ZWrite Off
            ZTest LEqual
            ColorMask RGB
            CGPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "UnityCG.cginc"

            half4 _Tint;
            float _Pulse, _Speed;
            struct Input
            {
                float4 vertex : POSITION;
                half4 color : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct Output
            {
                float4 pos : SV_POSITION;
                half3 color : COLOR;
            };

            // 在观察空间展开怒面，俯仰视角变化时保持正面可读。
            Output vert(Input v)
            {
                UNITY_SETUP_INSTANCE_ID(v);
                Output o;
                float3 center = UnityObjectToViewPos(float3(0,0,0));
                float scale = length(unity_ObjectToWorld._m00_m10_m20);
                float beat = 0.5 + 0.5 * sin(_Time.y * _Speed * 6.2831853);
                float pulse = beat * beat * beat;
                float2 offset = v.vertex.xy * (1 + _Pulse * pulse);
                offset.y += _Pulse * (beat - 0.5);
                center.xy += offset * scale;
                o.pos = mul(UNITY_MATRIX_P, float4(center,1));
                o.color = v.color.rgb * _Tint.rgb * (1 + pulse * 0.18);
                return o;
            }

            // 使用网格顶点颜色，无贴图采样。
            half4 frag(Output i) : SV_Target
            {
                return half4(i.color, 1);
            }
            ENDCG
        }
    }
}