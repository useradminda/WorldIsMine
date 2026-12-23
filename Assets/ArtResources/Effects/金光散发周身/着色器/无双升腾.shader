// 天下无双起手的立体金焰，使用单次网格粒子的生存进度驱动整股气浪。
Shader "WorldIsMine/Effects/GoldenAscent"
{
    Properties
    {
        [NoScaleOffset] _MainTex ("气浪纹理", 2D) = "white" {}
        _Intensity ("爆发强度", Range(0, 2)) = 1
    }
    SubShader
    {
        Tags { "Queue"="Transparent+1" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Blend One OneMinusSrcAlpha
        ZWrite Off
        Cull Off
        ColorMask RGB
        Pass
        {
            CGPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            half _Intensity;

            struct Output
            {
                float4 pos : SV_POSITION;
                half4 band : TEXCOORD0;
                half4 phase : TEXCOORD1;
            };

            // 顶点流第一通道存放表面位置和层次，第二通道为单个粒子的归一化年龄。
            Output vert(float4 p : POSITION, float3 normal : NORMAL, float4 data : TEXCOORD0, float age : TEXCOORD1)
            {
                Output o;

                half t=saturate(age);
                // 随整体起飞后，给碎石叠加向下的位移。
                if(data.z>4.5) p.y-=data.y*t*t*(1.47+1.15*data.w);
                o.pos=UnityObjectToClipPos(p);
                o.band=data;
                // 视线与侧壁相切时渐隐，让气流边缘自然过渡。
                float3 axis=UnityObjectToWorldNormal(normal);
                float3 eye=normalize(UnityWorldSpaceViewDir(p));
                half facing=clamp(dot(axis,eye)*rsqrt(max(.05,1-eye.y*eye.y)),-1,1);
                o.phase=half4(t,t*(1.64h-.46h*t),saturate(15*t)*_Intensity,facing);
                return o;
            }

            // 整股战气自下而上通过，顶端由明亮的气核过渡到滚动的琥珀色外缘。
            half4 frag(Output i) : SV_Target
            {
                half t=i.phase.x, power=i.phase.z;
                half u=i.band.x, h=i.band.y, kind=i.band.z;
                if(kind>4.5h)
                {
                    half f=saturate((t-.09h)*9)*saturate((.79h+.12h*i.band.w-t)*6);
                    half3 rock=half3(.16h,.085h,.046h)+half3(.45h,.27h,.13h)*u;
                    rock+=half3(1.3h,.8h,.23h)*smoothstep(.52h,.98h,u);
                    return half4(rock,1)*saturate(power*f);
                }
                // 翻卷的金焰从底部点燃，峰顶保留锐利亮边，焰身随气流撕开。
                if(kind>3.5h)
                {
                    half seed=i.band.w;
                    half2 st=half2(.27h*u+seed,h*.41h-i.phase.y);
                    half3 n=tex2D(_MainTex,st).rgb;
                    half3 grit=tex2D(_MainTex,st*half2(2.89h,2.16h)+n.gr*.18h+seed).rgb;
                    half noise=n.g*.55h+n.r*.15h+grit.g*.30h;
                    half edge=abs(u);
                    half life=saturate((.63h+.18h*seed-t)*7)*saturate(h*6)*power;
                    half face=i.phase.w;
                    life*=1-smoothstep(.16h,.86h,face)*.81h;
                    half burn=h+.5h*(noise-.5h)-max(0,t-.21h)*2.7h;
                    life*=smoothstep(-.13h,.15h,burn);
                    // 切碎外缘并避免形成连续、坚硬的晶体描边。
                    half contour=edge+(grit.g-.5h)*.46h+(n.g-.5h)*.39h;
                    half rim=1-smoothstep(.01h,.16h,abs(contour-.70h));
                    life*=saturate((1.03h-contour)*4.4h)*saturate((1-h)*10);
                    life*=saturate((noise+.17h*(1-edge)-.22h-max(0,t-.35h)*.89h)*3.9h);
                    life*=saturate((.68h+.07h*seed-t)*5);
                    half flare=1-smoothstep(.002h,.044h,abs(grit.b*.48h+n.b*.52h-.58h));
                    life*=.85h;
                    half body=saturate((noise-.26h)*3.1h+.26h-rim*.28h);
                    half hot=smoothstep(.42h,.71h,noise+.13h*(1-edge));
                    half3 fire=half3(.68h,.31h,.018h)*body + half3(.71h,.59h,.33h)*hot;
                    fire+=half3(1.05h,.76h,.43h)*rim*(.21h+noise)+half3(.82h,.84h,1.03h)*flare*body;
                    return half4(fire,.53h*body+.2h*rim)*life;
                }
                if(kind>2.5h)
                {
                    half f=saturate((t-.11h)*9)*saturate((.64h+.35h*i.band.w-t)*6);
                    half facet=1-abs(u)-abs(h);
                    return half4(half3(1.38h,.81h,.17h)+facet*half3(.8h,.64h,.53h),.62h)*(f*power);
                }
                half2 uv=half2(u*2+.19h*kind,h*.52h-i.phase.y);
                half3 swirls=tex2D(_MainTex,uv).rgb;
                half3 detail=tex2D(_MainTex,uv*half2(2,1.88h)+swirls.rg*.15h-half2(0,t*.33h)).rgb;
                half cloud=swirls.g*.49h+detail.g*.29h+swirls.b*.22h;
                half front=h+.46h*(.52h-cloud);
                half foot=smoothstep(-.26h,.08h,front-.04h-max(0,t-.19h)*2.38h);
                half top=saturate((.93h-front)*4.1h)*saturate((1-h)*7);
                half soft=foot*top*power*i.phase.w*i.phase.w*saturate(h*6);
                soft*=saturate((cloud-.19h)*3.15h)*(i.phase.w>0?.21h:.88h);
                half3 color;
                half alpha;
                if(kind<.5h)
                {
                    half core=saturate((cloud+.22h-h*.42h)*1.57h);
                    soft*=saturate((.54h-t)*4.5h);
                    color=half3(1.24h,1.01h,.69h)*core+half3(.24h,.1h,.01h);
                    alpha=core*.24h;
                }
                else
                {

                    half density=cloud+.16h-h*.24h-max(0,t-.26h)*1.1h;
                    half foam=smoothstep(.29h,.58h,density);
                    half white=smoothstep(.56h,.89h,density);
                    half cloudGlow=saturate(density*1.45h);
                    color=half3(.36h,.124h,.006h)*cloudGlow+half3(.86h,.58h,.095h)*foam+half3(.73h,.68h,.41h)*white;
                    alpha=.1h*cloudGlow+.42h*foam;
                    soft*=saturate((.69h-t)*4.6h);
                }
                return half4(color*soft,saturate(alpha*soft));
            }
            ENDCG
        }
    }
}
