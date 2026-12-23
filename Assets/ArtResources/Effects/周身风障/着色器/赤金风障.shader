Shader "WorldIsMine/Effects/周身风障/赤金风障"
{
    Properties
    {
        _Shadow ("风刃暗部", Color) = (.42,.011,.026,1)
        [HDR] _Wind ("风刃主色", Color) = (1.06,.26,.05,1)
        [HDR] _Edge ("刃口高光", Color) = (1.39,1.11,.73,1)
        _Speed ("旋转速度", Range(0,2)) = 1
        _Opacity ("整体强度", Range(0,1.5)) = 1
        _Radius ("风障半径倍率", Range(.75,1.15)) = 1
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" "DisableBatching"="True" }
        Pass
        {
            Blend One OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            CGPROGRAM
            #pragma target 3.0
            #pragma vertex WindVertex
            #pragma fragment WindColor
            #pragma multi_compile_instancing
            #include "UnityCG.cginc"

            half4 _Shadow, _Wind, _Edge;
            half _Opacity;
            float _Speed, _Radius;
            struct WindInput
            {
                float4 vertex:POSITION;
                float4 path:TEXCOORD0;
                float4 motion:TEXCOORD1;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct WindOutput
            {
                float4 pos:SV_POSITION;
                half4 mask:TEXCOORD0;
                half3 style:TEXCOORD1;
            };

            // 旋转三维风轨，沿投影切线的垂线展开刃口，避免视角拉高时风带消失。
            WindOutput WindVertex(WindInput v)
            {
                UNITY_SETUP_INSTANCE_ID(v);
                WindOutput o;
                float t=_Time.y*_Speed;
                float phase=v.motion.y;
                float u=v.path.y;
                float wave=sin(t*4.4+phase+u*(v.motion.w>1.5?.08:2.6));
                float angle=t*v.motion.x+.12*wave;
                float sn,cs;
                sincos(angle,sn,cs);
                float3 p=v.vertex.xyz;
                p.xz=float2(cs*p.x-sn*p.z,sn*p.x+cs*p.z)*(_Radius+.035*wave);
                p.y+=.11*p.y*wave;
                float3 view=UnityObjectToViewPos(p);
                float2 tangent=mul((float3x3)UNITY_MATRIX_MV,float3(-p.z,v.path.w,p.x)).xy;
                float2 side=float2(-tangent.y,tangent.x)*rsqrt(max(.0001,dot(tangent,tangent)));
                float scale=length(unity_ObjectToWorld._m00_m10_m20);
                float blink=saturate(.71+.63*sin(t*5.7+phase));
                float fleck=step(1.5,v.motion.w);
                view.xy+=side*(v.path.x*v.path.z*scale*(1+.1*wave));
                o.pos=mul(UNITY_MATRIX_P,float4(view,1));
                o.mask=half4(v.path.x*v.path.z,u,v.motion.z*lerp(.91+.09*wave,blink,fleck),wave);
                o.style=half3(min(1,v.motion.w),fleck,v.path.z);
                return o;
            }

            // 以暗红风背衬托金色刃线，叠加柔光，不依赖后处理。
            half4 WindColor(WindOutput i):SV_Target
            {
                half x=i.mask.x/max(.001h,i.style.z);
                half u=i.mask.y;
                half thin=saturate(i.style.x);
                half d=abs(x+.14h-.10h*i.mask.w);
                half soft=saturate(1-abs(x));
                half band=saturate((.57h+.18h*thin-d)*6);
                half edge=saturate(1-d*lerp(4.35h,2.35h,thin));
                half split=saturate(1-abs(x-.53h+.35h*u)*10)*(1-thin);
                half sweep=saturate(1.55h*u+.08h);
                half rim=saturate(edge+split*.47h)*saturate(1+i.style.x);
                half3 color=lerp(_Shadow.rgb,_Wind.rgb,saturate(soft*1.26h-.34h+.18h*i.mask.w));
                color=lerp(color,_Edge.rgb,saturate(rim*(1.38h+.36h*i.mask.w-.26h*thin)*sweep+i.style.y*.57h));
                half density=saturate(.77h*band+.35h*soft+.32h*rim);
                half opacity=saturate(i.mask.z*sweep*_Opacity);
                half3 radiance=color*density+_Wind.rgb*(.14h*soft*soft+.13h*rim);
                return half4(radiance*opacity,density*opacity);
            }
            ENDCG
        }
    }
}
