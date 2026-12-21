Shader "WorldIsMine/Effects/HeroAfterimage"
{
    Properties
    {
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
            // 本体占 16，近影占 32，远影共用 64。远影避开近影，防止重复叠色。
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
            // 六套配色，每套依次保存主体、亮边、暗边。
            half4 _TrailPalette[18];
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
                half4 highlightAndRim : TEXCOORD1;
                half3 edge : TEXCOORD2;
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
                int start = (int)pose.w * 3;
                output.color = _TrailPalette[start];
                output.color.a *= pose.z;
                // 用模型法线估算掠射角，区分主体、亮边与暗边。
                half rim = 1.0h - saturate(abs(mul((float3x3)UNITY_MATRIX_V, UnityObjectToWorldNormal(input.normal)).z));
                output.highlightAndRim = half4(_TrailPalette[start + 1].rgb, rim);
                output.edge = _TrailPalette[start + 2].rgb;
                return output;
            }

            // 根据当前武将的星级与留影层次着色，保留剪影主体和高光。
            fixed4 frag(VertexOutput input) : SV_Target
            {
                half4 color = input.color;
                half rim = saturate(input.highlightAndRim.w);
                color.a *= 0.96h + 0.04h * rim;
                color.rgb = lerp(color.rgb, input.highlightAndRim.rgb, smoothstep(0.16h, 0.68h, rim));
                color.rgb = lerp(color.rgb, input.edge, smoothstep(0.70h, 0.96h, rim));
                return color;
            }
            ENDCG
        }
    }
    Fallback Off
}
