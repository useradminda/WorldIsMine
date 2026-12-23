Shader "WorldIsMine/Effects/投石车投石爆炸/碎岩冲击"
{
    Properties
    {
        [NoScaleOffset] _Flow ("地裂与焰流", 2D) = "gray" {}
        [HDR] _Hot ("爆心高光", Color) = (1.96,1.24,0.39,1)
        _Fire ("火焰主色", Color) = (1,0.261,0.031,1)
        _Strength ("亮度", Range(0,2)) = 1
        [PerRendererData] _ImpactStart ("命中时间和旋转", Vector) = (0,0,1,0)
    }
    SubShader
    {
        Tags { "Queue"="Transparent-2" "RenderType"="Transparent" "IgnoreProjector"="True" "DisableBatching"="True" }
        Pass
        {
            Cull Off
            ZWrite Off
            Blend One OneMinusSrcAlpha
            CGPROGRAM
            #pragma target 3.5
            #pragma vertex BurstVertex
            #pragma fragment BurstColor
            #pragma multi_compile_instancing
            #include "UnityCG.cginc"

            UNITY_INSTANCING_BUFFER_START(ImpactData)
                UNITY_DEFINE_INSTANCED_PROP(float4, _ImpactStart)
            UNITY_INSTANCING_BUFFER_END(ImpactData)
            sampler2D _Flow;
            half4 _Fire, _Hot;
            half _Strength;

            struct Input
            {
                float4 vertex : POSITION;
                float2 uv : TEXCOORD0;
                float4 data : TEXCOORD1;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct Output
            {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
                nointerpolation float4 info : TEXCOORD1;
            };

            // 在落点平面旋转整个爆炸，避免多颗投石的裂隙方向相同。
            float2 Rotate(float2 p,float2 axis)
            {
                return p*axis.x+float2(-p.y,p.x)*axis.y;
            }

            // 计算火舌方向、熔岩碎块抛物线及余烬升起的轨迹。
            Output BurstVertex(Input v)
            {
                UNITY_SETUP_INSTANCE_ID(v);
                Output o;
                float4 clock=UNITY_ACCESS_INSTANCED_PROP(ImpactData,_ImpactStart);
                float t=clock.y>0 ? max(0,_Time.y-clock.x)+.019 : .158;
                float kind=v.data.x, a=v.data.y,b=v.data.z,c=v.data.w;
                float2 uv=v.uv;
                float2 dir=Rotate(float2(cos(a),sin(a)),clock.zw);
                o.uv=uv;
                o.info=float4(kind,t,b,c);
                if(kind<.5)
                {
                    if(t>=1.34){o.pos=float4(0,0,-2,1);return o;}
                    float2 r=Rotate(uv,clock.zw)*7;
                    o.pos=UnityObjectToClipPos(float4(r.x,.084,r.y,1));
                    return o;
                }
                float delay=kind>5.5 ? 0 : (kind>4.5 ? .05+.21*b : .033*c);
                float duration=kind<1.5 ? .27+.16*b : kind<2.5 ? .57+.32*c :
                    kind<3.5 ? .24+.26*c : kind<4.5 ? .51+.31*b : kind<5.5 ? .55+.51*c : .214;
                float u=(t-delay)/duration;
                if(u<0 || u>=1)
                {
                    o.pos=float4(0,0,-2,1);
                    return o;
                }
                o.info.y=u;
                float3 p=float3(0,.32,0);
                float2 offset=0;
                float2 radial=0;
                float3 spin=0;
                if(kind<1.5 || (kind>2.5 && kind<3.5))
                {
                    // 将长条沿抛射方向展开，宽度轴朝向相机。
                    bool spark=kind>2.5;
                    float d=uv.y*.5+.5;
                    float head=1-(1-u)*(1-u)*(1-u);
                    float travel=spark ? lerp(max(0,head-.19*(1-u)),head,d) : head*lerp(u*u*.65,1,d);
                    float radius=spark ? 3.5+3*b : 3.7+2.45*c;
                    float height=spark ? 1.2+4.7*c : 1.2+5.75*b;
                    radial=dir*radius*travel;
                    p.y+=height*travel*(1-u*(spark?.9:.45));
                    float3 axis=float3(dir.x*radius,height,dir.y*radius);
                    float2 viewAxis=mul((float3x3)UNITY_MATRIX_MV,axis).xy;
                    float2 right=float2(viewAxis.y,-viewAxis.x)*rsqrt(max(dot(viewAxis,viewAxis),.0001));
                    float width=spark ? (.032+.054*c)*(.23+.77*d) : (.98+1.15*b)*(1-.65*d);
                    offset=right*uv.x*width*(1-.54*u);
                    o.uv.y=d;
                }
                else if(kind<2.5)
                {
                    // 火团向外炸开，中心升起，冷却后逐渐转为薄烟。
                    bool center=c>.9999;
                    float burst=1-pow(1-u,6);
                    radial=dir*(center?0:2.2+1.55*c)*burst;
                    p.y+=(center?2.35:.57+.61*b)*burst+u*(.6+1.42*b);
                    float size=(center?3.51:1.76+.85*b)*(.25+.75*burst+.33*u);
                    offset=uv*size;
                    offset.y*=center?1.08:.75;
                }
                else if(kind<4.5)
                {
                    radial=dir*(2.95+2.98*c)*u*(1.67-.67*u);
                    p.y+=4*u*(1-u)*(1.53+3.2*b);
                    float theta=u*10+a;
                    spin=v.vertex.xyz*(.15+.23*c)*(1-smoothstep(.71,1,u));
                    spin.xy=Rotate(spin.xy,float2(cos(theta),sin(theta)));
                    spin.xz=Rotate(spin.xz,dir);
                }
                else if(kind<5.5)
                {
                    radial=dir*(.72+3.2*b+u*1.14);
                    p.y+=u*(1.4+3.1*c);
                    offset=uv*float2(.042+.047*b,.13+.1*c)*(1-.62*u);
                }
                else
                {
                    p.y+=1.08;
                    offset=uv*float2(2.92+1.52*u,2.68+.21*u);
                }
                p.xz+=radial;
                // 贴近地面的火团下沿向上收拢，避免穿过地面后形成硬切边。
                if(kind<2.5 || kind>5.5)
                    offset.y=max(offset.y,-p.y*.98);
                float3 view=UnityObjectToViewPos(p+spin);
                view.xy+=offset;
                o.pos=mul(UNITY_MATRIX_P,float4(view,1));
                return o;
            }

            // 投石车普攻半径为六，外圈扬尘先散，爆心的焦痕随后淡出。
            half4 Ground(float2 uv,float t)
            {
                half2 grain=tex2D(_Flow,uv*1.43+.43).rg;
                half4 m=tex2D(_Flow,uv*.5+.5+(grain-.5)*.016);
                m.a*=saturate((grain.g+grain.r)*1.26-.43);
                m.b*=saturate(1.35*grain.r+.52*grain.g-.16);
                float r=length(uv);
                float k=saturate(1-t*3.15);
                float radius=.857*(1-k*k*k);
                half n=(m.r-.5)*.103+(grain.g-.5)*.057;
                half d=r-radius+n;
                half reach=saturate(.72-15*d);
                half life=(1-smoothstep(.31,1.34,t))*reach;
                half wave=(1-smoothstep(.115,.43,t))*saturate((m.g+grain.r)*1.52-.83);
                half rim=saturate(1-abs(d)*43)*wave;
                half dust=saturate(1-abs(d+.064)*7.1)*wave;
                half pit=saturate(1.51-2.34*r+5.6*n);
                half crack=m.b*saturate(1.35+grain.g-2.62*r);
                half soot=saturate((pit*.68+m.a*.24+crack*.32)*(.74+.41*m.g))*life;
                half heat=(1-smoothstep(.09,.62,t+.44*r))*reach;
                half3 ember=_Fire.rgb*(.093*pit+.31*crack)*heat;
                half3 ash=lerp(half3(.116,.082,.059),half3(.404,.317,.222),saturate(.21+.87*m.r-m.a));
                half dirt=saturate((dust*.68+rim*.094)*(.66+grain.g));
                half3 soil=lerp(half3(.42,.32,.217),half3(.86,.724,.496),grain.r);
                return half4(lerp(ash*soot+ember*_Strength,soil,dirt),lerp(soot,1,dirt));
            }

            // 分别绘制爆心闪光、火舌、冷却烟团、碎石和火星。
            half4 BurstColor(Output i,float face : VFACE) : SV_Target
            {
                float kind=i.info.x,u=i.info.y,b=i.info.z,c=i.info.w;
                float2 uv=i.uv;
                if(kind<.5)return Ground(uv,u);
                // 仅让中心短暂发亮，外围用低饱和的暖灰色烟尘衬托冲击。
                half3 hot=_Hot.rgb*half3(.66,.77,.92);
                half3 fire=lerp(_Fire.rgb,half3(.63,.49,.32),.43)*.79;
                if(kind<1.5)
                {
                    float2 coord=uv*float2(.27,.58)+float2(c,b-u*.68);
                    half2 n=tex2D(_Flow,coord).rg;
                    half x=abs(uv.x+(n.r-.5)*.52);
                    half h=1.13-x*.88-uv.y*.52+(n.g-.5)*.5+(n.r-.5)*.48-u*.83;
                    half alpha=saturate(h*3.7)*saturate((1-uv.y)*7)*saturate(uv.y*6)*saturate(4*(1-abs(uv.x)))*(1-u);
                    half3 color=lerp(half3(.39,.28,.19),fire*(.58+.42*n.r),saturate(h*1.8-u))+hot*smoothstep(.51,1.05,h)*.52;
                    return half4(color*alpha*_Strength,alpha*.93);
                }
                if(kind<2.5)
                {
                    float2 q=uv*.325+float2(b,c-.65*u);
                    half2 n=tex2D(_Flow,q).rg;
                    half2 m=tex2D(_Flow,q*1.43+n*.17+float2(.13*u,-.06*u)).rg;
                    half cloud=n.r*.43+n.g*.21+m.r*.21+m.g*.15;
                    half r2=dot(uv,uv);
                    half shape=.85-r2*1.05+(cloud-.5)*1.54-u*.29;
                    half alpha=saturate(shape*3.4)*saturate(1.1-r2)*saturate(1-u);
                    half fuel=shape*.52+(c>.9999?.602:.40)-1.59*u+.41*(n.g-.5)-uv.y*.16;
                    half3 smoke=lerp(half3(.143,.095,.069),half3(.62,.49,.348),saturate(cloud+uv.y*.25));
                    half flame=smoothstep(.13,.59,fuel);
                    half3 col=lerp(smoke,(fire*(.62+.39*m.g)+hot*smoothstep(.56,1.06,fuel)*.76)*_Strength,flame);
                    half density=alpha*(.77+.2*flame)*(1-smoothstep(.43,.95,u));
                    return half4(col*density,density);
                }
                if(kind<3.5)
                {
                    half v=saturate(1-uv.x*uv.x)*saturate(uv.y*2)*saturate((1-uv.y)*7)*(1-u);
                    return half4(lerp(fire,hot,uv.y)*v*_Strength,.72*v);
                }
                if(kind<4.5)
                {
                    clip(face);
                    half heat=(1-smoothstep(.01,.95,u))*(uv.x*.55+uv.y*.78);
                    half3 col=half3(.076,.042,.04)+half3(.37,.249,.16)*uv.x+(fire*heat*.53+hot*saturate(heat*2.2-1.45))*_Strength;
                    return half4(col,1);
                }
                half glow=saturate(1-dot(uv,uv));
                if(kind<5.5)
                {
                    half v=glow*glow*(1-u)*saturate(u*14);
                    return half4(lerp(hot,fire,u)*v*_Strength,v*.69);
                }
                half v=glow*glow*(1-u)*(1-u)*.68;
                return half4((hot+fire)*v*_Strength*.78,v*.49);
            }
            ENDCG
        }
    }
    FallBack Off
}