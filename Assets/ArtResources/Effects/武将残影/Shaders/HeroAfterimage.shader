Shader "WorldIsMine/Effects/HeroAfterimage"
{
    Properties
    {
        _BaseColor ("3～4 星残影颜色", Color) = (0,0,0,0.38)
        _GoldColor ("5 星及以上残影颜色", Color) = (1,0.58,0.04,0.6)
        [HideInInspector] _AnimMap ("动作贴图", 2D) = "black" {}
        [HideInInspector] _Pose ("采样参数", Vector) = (1,0,0,0)
        [HideInInspector] _TrailBit ("残影模板位", Float) = 32
        [HideInInspector] _TrailMask ("本体与当前残影模板位", Float) = 48
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" "DisableBatching"="True" }
        Pass
        {
            // 本体占 16，近影占 32，远影占 64。仅在本体和当前残影均未覆盖时绘制。
            Stencil
            {
                Ref 0
                ReadMask [_TrailMask]
                WriteMask [_TrailBit]
                Comp Equal
                Pass Invert
            }
            Cull Off
            ZWrite Off
            ZTest LEqual
            Blend SrcAlpha OneMinusSrcAlpha
            ColorMask RGB
            CGPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "UnityCG.cginc"

            sampler2D _AnimMap;
            half4 _BaseColor;
            half4 _GoldColor;
            UNITY_INSTANCING_BUFFER_START(Props)
                UNITY_DEFINE_INSTANCED_PROP(float4, _Pose)
            UNITY_INSTANCING_BUFFER_END(Props)

            struct VertexInput
            {
                float3 normal : NORMAL;
                uint vertexID : SV_VertexID;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct VertexOutput
            {
                float4 position : SV_POSITION;
                half4 color : TEXCOORD0;
                half rim : TEXCOORD1;
            };

            // 使用各自的实例矩阵、动作帧和透明度，保留同批武将的姿势差异。
            VertexOutput vert(VertexInput input)
            {
                UNITY_SETUP_INSTANCE_ID(input);
                float4 pose = UNITY_ACCESS_INSTANCED_PROP(Props, _Pose);
                float2 uv = float2((input.vertexID + 0.5) * pose.x, pose.y);
                float3 position = tex2Dlod(_AnimMap, float4(uv, 0, 0)).xyz;
                VertexOutput output;
                output.position = UnityObjectToClipPos(position);
                output.color = lerp(_BaseColor, _GoldColor, pose.w);
                output.color.a *= pose.z;
                // 用模型现有法线估算掠射角，淡化剪影内部，保留外缘。
                half rim = 1.0h - saturate(abs(mul((float3x3)UNITY_MATRIX_V, UnityObjectToWorldNormal(input.normal)).z));
                output.rim = rim * rim;
                return output;
            }

            // 使用当前武将的残影颜色和随时间衰减的透明度。
            fixed4 frag(VertexOutput input) : SV_Target
            {
                half4 color = input.color;
                color.a *= 0.44h + 0.56h * input.rim;
                color.rgb = saturate(color.rgb * (1.0h + input.rim * 0.48h));
                return color;
            }
            ENDCG
        }
    }
    Fallback Off
}
