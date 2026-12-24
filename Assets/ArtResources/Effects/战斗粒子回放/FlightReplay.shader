Shader "WorldIsMine/Effects/原版投石火尾"
{
    Properties
    {
        [NoScaleOffset] _Fire ("原始火焰图集", 2D) = "white" {}
        [NoScaleOffset] _Smoke ("原始烟雾贴图", 2D) = "black" {}
        [NoScaleOffset] _Curves ("原始粒子颜色与尺寸曲线", 2D) = "white" {}
        _FireTint ("火焰染色",Color)=(.4705882,.4705882,.4705882,.416)
        _SmokeTint ("烟雾染色",Color)=(.3161765,.2975779,.2975779,.5)
        [PerRendererData] _BoulderLaunch ("飞行时间与相位", Vector) = (0,0,0,0)
        [PerRendererData] _ArcOrigin ("弹道起点", Vector) = (0,0,0,0)
        [PerRendererData] _ArcDelta ("弹道位移与拱高", Vector) = (0,0,0,0)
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
            #pragma vertex Vert
            #pragma fragment Frag
            #include "UnityCG.cginc"
            sampler2D _Fire,_Smoke,_Curves;
            half4 _FireTint,_SmokeTint;
            UNITY_INSTANCING_BUFFER_START(Trail)
                UNITY_DEFINE_INSTANCED_PROP(float4, _BoulderLaunch)
                UNITY_DEFINE_INSTANCED_PROP(float4, _ArcOrigin)
                UNITY_DEFINE_INSTANCED_PROP(float4, _ArcDelta)
            UNITY_INSTANCING_BUFFER_END(Trail)
            // 仅在独立拖动时使用。战斗材质仍然只提交原来的三个实例参数。
            float4 _StandalonePath[13];

            // 回溯粒子出生时的位置，当前帧与最近固定采样之间单独插值。
            float3 StandalonePosition(float3 head, float elapsed, float fraction)
            {
                float u = elapsed * 12 - fraction;
                if (u < 0)
                    return lerp(head, _StandalonePath[0].xyz, elapsed * 12 / max(fraction, 0.0001));
                int index = min(11, (int)u);
                return lerp(_StandalonePath[index].xyz, _StandalonePath[index + 1].xyz, saturate(u - index));
            }

            struct Input
            {
                float4 vertex : POSITION;
                float4 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct Output
            {
                float4 pos : SV_POSITION;
                float3 uv : TEXCOORD0;
                half4 color : TEXCOORD1;
            };

            // 由弹道进度回溯各粒子的发射位置，保留原版每秒一百颗的发射频率和世界空间漂移。
            Output Vert(Input v)
            {
                UNITY_SETUP_INSTANCE_ID(v);
                Output o=(Output)0;
                float4 launch=UNITY_ACCESS_INSTANCED_PROP(Trail,_BoulderLaunch);
                float4 origin=UNITY_ACCESS_INSTANCED_PROP(Trail,_ArcOrigin);
                float4 d=UNITY_ACCESS_INSTANCED_PROP(Trail,_ArcDelta);
                float3 head=unity_ObjectToWorld._m03_m13_m23;
                float progress=saturate(dot(head.xz-origin.xz,d.xz)*origin.w);
                // 近乎竖直的投射没有水平进度，用发射时刻恢复发射节奏。
                if(origin.w==0 && launch.z>0)
                    progress=saturate((_Time.y-launch.x)/launch.z);
                float age=launch.z>0 ? progress*launch.z : 1.0 + _Time.y;
                float layer=v.uv.w;
                bool smoke=layer==1;
                float index=v.uv.z-(layer==0?65:0);
                float cycle=smoke?.65:1.0;
                float life=age-.01*(index+1);
                float roundId=floor(life/cycle);
                float elapsed=life-roundId*cycle;
                float4 rnd=frac((v.uv.z+launch.y+roundId*113)*float4(.1031,.11369,.13787,.09987));
                rnd+=dot(rnd,rnd.wzxy+33.33);
                rnd=frac((rnd.xxyz+rnd.yzzw)*rnd.zywx);
                float duration=smoke?lerp(.45,.65,rnd.x):lerp(.65,1,rnd.x);
                if(life<0 || elapsed>=duration)
                {
                    o.pos=float4(2,2,2,1);
                    return o;
                }
                float t=elapsed/duration;
                float2 lookup=float2((t*127+.5)/128,(layer*2+.5)/6);
                half4 color=tex2Dlod(_Curves,float4(lookup,0,0));
                float2 shape=tex2Dlod(_Curves,float4(lookup+float2(0,1.0/6),0,0)).rg;
                float3 p=head;
                float3 drift=float3(-1,0,0);
                if(launch.z>0 && origin.w>0)
                {
                    float at=max(0,progress-elapsed/launch.z);
                    p=origin.xyz+d.xyz*at;
                    p.y+=d.w*(layer==2?4*at*(1-at):sin(UNITY_PI*at));
                    drift=float3(-d.z,0,d.x)*sqrt(origin.w);
                }
                else if (launch.z < 0)
                {
                    p = StandalonePosition(head, elapsed, launch.w);
                }
                p+=drift*elapsed*(smoke?lerp(3,6,rnd.y):lerp(2,5,rnd.y));
                float size=layer==2?lerp(2.5,5,rnd.z):lerp(smoke?2:3,8,rnd.z);
                float s,c;
                sincos(rnd.w*6.2831853,s,c);
                float3 view=mul(UNITY_MATRIX_V,float4(p,1)).xyz;
                view.xy+=mul(float2x2(c,s,-s,c),v.uv.xy-.5)*size*shape.x;
                o.pos=mul(UNITY_MATRIX_P,float4(view,1));
                float tile=min(15,floor(shape.y*16));
                float2 offset=float2(fmod(tile,4),3-floor(tile*.25));
                o.uv=float3(smoke?v.uv.xy:(v.uv.xy+offset)*.25,smoke?1:0);
                o.color=color*(smoke?_SmokeTint:_FireTint)*2;
                return o;
            }

            // 烟层先做透明混合，火层按原粒子材质叠加亮度。
            half4 Frag(Output i):SV_Target
            {
                half4 sampleColor=i.uv.z>.5?tex2D(_Smoke,i.uv.xy):tex2D(_Fire,i.uv.xy);
                half4 col=sampleColor*i.color;
                return half4(col.rgb*saturate(col.a),saturate(col.a)*i.uv.z);
            }
            ENDCG
        }
    }
}
