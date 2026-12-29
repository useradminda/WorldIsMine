Shader "WorldIsMine/沙场特效/翡翠龙身"
{
    Properties
    {
        [NoScaleOffset] _FlowTex ("鳞纹",2D)="gray"{}
        [HDR] _Jade ("龙鳞",Color)=(.025,.72,.29,1)
        [HDR] _Ridge ("脊背和轮廓",Color)=(.14,1.14,.51,1)
        [HDR] _Gold ("龙角和须",Color)=(1.04,.84,.30,1)
        [HideInInspector] _CastTime ("起始秒",Float)=-10
        [HideInInspector] _TwinFlight ("双龙参数",Vector)=(1.2,1,.7,0)
    }
    SubShader
    {
        Tags {"Queue"="Transparent+1" "RenderType"="Transparent" "IgnoreProjector"="True"}
        Pass
        {
            Cull Back ZWrite On Blend One OneMinusSrcAlpha
            CGPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "双龙游动.cginc"
            sampler2D _FlowTex;
            half4 _Jade,_Ridge,_Gold;
            struct Varyings
            {
                float4 pos : SV_POSITION;
                half4 light : TEXCOORD0;
                float2 uv : TEXCOORD1;
                half4 info : TEXCOORD2;
            };

            // 交织由纵向坐标驱动。保留原模型的下颌开合和眼睛标记。
            Varyings vert(DragonVertex v)
            {
                UNITY_SETUP_INSTANCE_ID(v);
                Varyings o = (Varyings)0;
                Swim s=BeginSwim(v.part.y);
                float3 p=v.vertex.xyz;
                if(v.part.x==2) p.y+=(.17-.35*sin(s.progress*3.14159))*max(0,p.z+1.85);
                float z=p.z*.875;
                float life=Visibility(s,z);
                float3 center=Spine(s,z);
                float2 radial=(p.xy-float2(0,3))*.765;
                // 长须沿龙颈收向后方，保留头部的立体比例。
                radial.x*=1-.22*smoothstep(2.1,6.7,abs(p.x));
                center.xy+=radial*(.18+.82*life);
                float3 view=normalize(ObjSpaceViewDir(float4(center,1)));
                float rim=1-saturate(dot(v.shape.xyz,view));
                float lit=saturate(.42+.57*dot(v.shape.xyz,float3(-.32,.84,.43)));
                half gold=smoothstep(.56,.96,v.tint.g);
                half eye=step(.99,v.shape.w);
                o.light=half4(lit,rim*rim,gold,eye);
                o.uv=float2(p.x*.131+p.y*.107,p.z*.081+p.y*.042+s.time*.54);
                o.info=half4(life,v.tint.r,v.tint.g,s.side);
                o.pos=UnityObjectToClipPos(float4(center,1));
                return o;
            }

            // 深翠暗部衬托玉色鳞片和浅金角，退场时先剥离暗部，再淡出边缘。
            half4 frag(Varyings i):SV_Target
            {
                half3 flow=tex2D(_FlowTex,i.uv).rgb;
                half a=saturate(i.info.x*1.42h+flow.r*.65h-.59h);
                clip(a-.055h);
                half shine=i.light.x;
                half energy=saturate(.58h*shine+.67h*flow.r+.22h*i.info.z-.22h);
                half3 jade=_Jade.rgb;
                jade.b*=1-.28h*i.info.w;
                half3 body=lerp(half3(.005,.058,.046),jade,energy*energy);
                body*=.46h+.63h*i.info.y;
                body=lerp(body,_Gold.rgb*(.23h+.86h*shine),i.light.z*.92h);
                half gleam=flow.g*.34h+flow.b*.46h+i.light.y*.70h+(1-a)*.55h;
                body+=_Ridge.rgb*gleam+half3(.48,.7,.34)*gleam*gleam;
                body=lerp(body,half3(1.82,2.1,.88),i.light.w);
                return half4(body,.97h)*a;
            }
            ENDCG
        }
    }
}
