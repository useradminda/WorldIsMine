Shader "WorldIsMine/Effects/原版随机飞星"
{
    Properties
    {
        [NoScaleOffset] _MainTex ("原始飞星图集", 2D) = "white" {}
        [NoScaleOffset] _Frames ("飞星轨迹和顶点属性", 2D) = "black" {}
        [PerRendererData] _HitLaunch ("播放时间和随机相位", Vector) = (0,0,0,0)
    }
    SubShader
    {
        Tags { "Queue"="Transparent-250" "RenderType"="Transparent" "IgnoreProjector"="True" "DisableBatching"="True" }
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
            sampler2D _MainTex, _Frames;
            float4 _Frames_TexelSize;
            UNITY_INSTANCING_BUFFER_START(Hit)
                UNITY_DEFINE_INSTANCED_PROP(float4, _HitLaunch)
            UNITY_INSTANCING_BUFFER_END(Hit)
            struct Input
            {
                float4 vertex : POSITION;
                float4 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct Output
            {
                float4 pos : SV_POSITION;
                float4 uv : TEXCOORD0;
                half4 color : TEXCOORD1;
                half4 tint : TEXCOORD2;
                half2 mode : TEXCOORD3;
            };

            // 数据按每秒一百帧采样，每个粒子占六行。横向插值，纵向固定在行中心。
            float4 ReadRow(float2 pixel, float row)
            {
                return tex2Dlod(_Frames,float4((pixel+float2(.5,row+.5))*_Frames_TexelSize.xy,0,0));
            }

            // 每个粒子独立选择一条原始轨迹，同次播放的四个角共享同一个选择。
            Output Vert(Input v)
            {
                UNITY_SETUP_INSTANCE_ID(v);
                Output o=(Output)0;
                float4 launch=UNITY_ACCESS_INSTANCED_PROP(Hit,_HitLaunch);
                // 场景中独立摆放时循环预览，战斗中仍只播放一次。
                float cycle = floor(_Time.y / .85);
                float age=launch.z>0 ? max(0,_Time.y-launch.x) : _Time.y-cycle*.85;
                float slot=v.uv.z,layer=v.uv.w;
                float seed=frac((slot+1)*.1031+launch.y);
                seed*=seed+33.33;
                float variant=launch.z>0 ? floor(16*frac(seed*(seed+seed))) : fmod(cycle,16.0);
                float2 pixel=float2(min(age*100,65),(slot+29*variant)*6);
                float4 color=ReadRow(pixel,4);
                if(age>=.65 || color.a<=0)
                {
                    o.pos=float4(2,2,2,1);
                    return o;
                }
                float4 center=ReadRow(pixel,0);
                float4 u=ReadRow(pixel,1), w=ReadRow(pixel,2);
                float4 atlas=ReadRow(pixel,3);
                float2 corner=v.uv.xy*2-1;
                float3 p=UnityObjectToViewPos(center.xyz);
                if(layer==1)
                {
                    // 拉伸火星保留世界空间中的飞行方向。
                    p+=mul((float3x3)UNITY_MATRIX_MV,corner.x*u.xyz+corner.y*w.xyz);
                }
                else
                {
                    // 其余三层始终面向相机，放射尖角以靠近命中点的一端为轴心。
                    float3 offset=(corner.x+(layer==2?1:0))*u.xyz+corner.y*w.xyz;
                    p+=offset*float3(1,1,-1);
                }
                o.pos=mul(UNITY_MATRIX_P,float4(p,1));
                o.uv=float4(float2(u.w,w.w)+v.uv.xy*atlas.xy,atlas.zw);
                o.color=color;
                o.tint=ReadRow(pixel,5);
                // 原版星星和冲击圈叠加亮度，火星与尖角按透明度覆盖背景。
                o.mode=half2(center.w,layer==1 || layer==2);
                return o;
            }

            // 对应原图集的亮度、溶解、染色与透明通道，合并普通透明叠加和加亮叠加。
            half4 Frag(Output i) : SV_Target
            {
                half4 tex=tex2D(_MainTex,i.uv.xy);
                half edge=clamp(i.uv.w,0,.4999);
                half amount=1-tex.g+lerp(edge-1,1-edge,i.uv.z);
                half mask=saturate(tex.a-smoothstep(edge,1-edge,amount))*i.color.a;
                half3 color=lerp(i.color.rgb*tex.r,i.tint.rgb,i.tint.a*tex.b)*i.mode.x;
                return half4(color*mask,mask*i.mode.y);
            }
            ENDCG
        }
    }
}
