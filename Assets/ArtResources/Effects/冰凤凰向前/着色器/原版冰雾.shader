Shader "WorldIsMine/Effects/冰凤凰/原版冰雾"
{
    Properties
    {
        [PerRendererData] _Flight ("起飞时间",Vector) = (0,0,0,0)
        [NoScaleOffset] _Mist ("冰雾轨迹",2D) = "black" {}
        _MainTex ("原冰雾贴图",2D) = "white" {}
        [HDR] _TintColor ("冰雾颜色",Color) = (1,1,1,1)
    }
    SubShader
    {
        Tags { "Queue"="Transparent-1" "RenderType"="Transparent" "IgnoreProjector"="True" "DisableBatching"="True" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            Offset -1,-1
            CGPROGRAM
            #pragma target 3.5
            #pragma vertex MistVertex
            #pragma fragment MistColor
            #pragma multi_compile_instancing
            #pragma multi_compile_fog
            #define PHOENIX_MIST
            #include "原版飞行.cginc"
            sampler2D _Mist, _MainTex;
            float4 _Mist_TexelSize;
            half4 _TintColor;
            struct MistInput
            {
                float4 vertex : POSITION;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct MistOutput
            {
                float4 pos : SV_POSITION;
                half2 uv : TEXCOORD0;
                half alpha : TEXCOORD1;
                UNITY_FOG_COORDS(2)
            };

            // 轨迹左半部保存位置和透明度，右半部保存旋转后的半径。
            MistOutput MistVertex(MistInput v)
            {
                UNITY_SETUP_INSTANCE_ID(v);
                MistOutput o;
                float age = PhoenixTime();
                float frame = age <= 5 ? age*30 : 90+frac((age-5)*0.5)*60;
                float2 lookup = float2(v.vertex.x, (frame+0.5)*_Mist_TexelSize.y);
                float4 particle = tex2Dlod(_Mist,float4(lookup,0,0));
                // 原粒子渲染器使用整幅尺寸作为半径，恢复相同的屏幕覆盖范围。
                float2 axis = 2*tex2Dlod(_Mist,float4(lookup+float2(0.5,0),0,0)).xy;
                float2 corner = 2*v.uv-1;
                float3 view = UnityObjectToViewPos(particle.xyz);
                view.xy += corner.x*axis+corner.y*float2(-axis.y,axis.x);
                o.pos = mul(UNITY_MATRIX_P,float4(view,1));
                o.uv = v.uv;
                o.alpha = particle.w;
                UNITY_TRANSFER_FOG(o,o.pos);
                return o;
            }

            // 沿用原粒子的颜色曲线与混合方式。
            half4 MistColor(MistOutput i) : SV_Target
            {
                half4 c = tex2D(_MainTex,i.uv);
                c.rgb *= 4*_TintColor.rgb*_TintColor.rgb;
                c.a *= 2*_TintColor.a*i.alpha;
                UNITY_APPLY_FOG(i.fogCoord,c);
                return c;
            }
            ENDCG
        }
    }
    FallBack Off
}