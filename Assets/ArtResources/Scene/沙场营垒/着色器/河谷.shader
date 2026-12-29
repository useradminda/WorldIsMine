Shader "WorldIsMine/沙场/河谷"
{
 Properties {
  _MainTex ("原场景图集",2D)="white"{}
  _Wear ("战痕与环境遮蔽",2D)="gray"{}
  _Cloud ("云层",2D)="gray"{}
  _Shore ("两岸距离",2D)="black"{}
  [Space(12)]
  _GroundMix ("地面调色强度 (0 恢复原色)",Range(0,1))=1
  _RoadTint ("中央土路叠色",Color)=(1,.975,1,1)
  _GrassTint ("两侧草地叠色",Color)=(.89,1,1,1)
  _GroundWarmth ("地面冷暖 (左冷右暖)",Range(-1,1))=-0.48
  _GroundSaturation ("地面饱和度",Range(0,1.8))=1.08
  _GroundBrightness ("地面亮度",Range(0.5,1.5))=1.03
  _GroundContrast ("地面对比度",Range(0.6,1.5))=1.04
  [Space(12)]
  _WaveSpeed ("向岸推进速度",Range(0,3))=1.15
  _WaveStrength ("水纹强度",Range(0,1.5))=1
  _Power ("地表战痕",Range(0,1.5))=1
  _Autumn ("枯草色调",Range(0,1))=.74
  _ShadowStrength ("地表投影浓度",Range(0,1))=.55
  _Daylight ("晴日色调", Range(0,1))=1
  _Mist ("远山薄雾",Range(0,1))=.46
 }
 SubShader {
  Tags {"RenderType"="Opaque"}
  Pass {
   Tags { "LightMode"="ForwardBase" }
   CGPROGRAM
   #pragma multi_compile_fwdbase nolightmap nodirlightmap nodynlightmap novertexlight
   #pragma target 3.0
   #pragma vertex vert
   #pragma fragment frag
   #include "UnityCG.cginc"
   #include "AutoLight.cginc"
   #include "沙场主光.cginc"
   sampler2D _MainTex,_Wear,_Cloud,_Shore;
   half _WaveSpeed,_WaveStrength,_Daylight;
   half _Power,_Autumn,_Mist,_ShadowStrength;
   half4 _RoadTint,_GrassTint;
   half _GroundMix,_GroundWarmth,_GroundSaturation,_GroundBrightness,_GroundContrast;
   struct v2f {
    float4 pos:SV_POSITION;
    float2 uv:TEXCOORD0;
    float3 p:TEXCOORD1;
    half3 sunlight:TEXCOORD2;
    SHADOW_COORDS(3)
   };
   // 把战痕固定在战场坐标，拖动镜头时不跟随屏幕移动。
   v2f vert(appdata_base v){
    v2f o;
    o.pos=UnityObjectToClipPos(v.vertex);
    o.p=mul(unity_ObjectToWorld,v.vertex).xyz;
    o.uv=v.texcoord.xy;
    half facing=dot(UnityObjectToWorldNormal(v.normal),_WorldSpaceLightPos0.xyz);
    o.sunlight=CampSunlight(facing);
    TRANSFER_SHADOW(o);
    return o;
   }
   // 分支外预取坐标的屏幕导数，避免为取得隐式梯度而在陆地预采样水纹。
   inline half SampleWaterMap(sampler2D map,float2 uv,float2 scale,float2 dx,float2 dy){
    return tex2Dgrad(map,uv,dx*scale,dy*scale).r;
   }
   // 以到实际岸线的距离作为波纹相位，数值从河心向岸边递减。
   half3 RiverWaves(half3 color,float3 p,float2 dx,float2 dy){
    float2 uv=float2(p.z/240+.5,(abs(p.x)-38)/80+step(p.x,0)*.5);
    float shore=SampleWaterMap(_Shore,uv,float2(1.0/240,1.0/80),dx,dy)*24;
    float t=_Time.y*_WaveSpeed;
    float2 flow=float2(p.z,abs(p.x));
    half drift=SampleWaterMap(_Cloud,flow*float2(.024,.075)+t*float2(-.028,.036),float2(.024,.075),dx,dy);
    half ripple=SampleWaterMap(_Cloud,flow*float2(.041,.255)+t*float2(.025,.21),float2(.041,.255),dx,dy);
    // 河心按大方向流动，近岸随岸线弯曲，在小岛前自然分流。
    float phase=shore+t+(drift-.5)*1.64+(ripple-.5)*.37;
    float wave=abs(frac(phase/4.8)-.5);
    half crest=1-smoothstep(.013,.068,wave);
    half swell=1-smoothstep(.01,.205,wave);
    half foam=smoothstep(.34,.69,ripple*.65+drift*.35);
    half nearBank=1-smoothstep(1,12,shore);
    half edge=1-smoothstep(.06,.46,shore);
    half front=crest*(.26+.74*foam)*(.32+.68*nearBank);
    half sparkle=smoothstep(.68,.87,ripple)*(.25+.75*drift);
    half3 water=color+half3(.045,.098,.107)*(nearBank+.64*(drift-.5)+.89*(ripple-.5)+.39*swell);
    half white=front*.68+edge*(.12+.34*foam+.33*swell)+.25*sparkle;
    water=lerp(water,half3(.88,1,.94),saturate(white));
    return lerp(color,water,_WaveStrength);
   }
   // 复用军道和草地的渐变边界，在投影前调色，保留原来的明暗纹理。
   inline half3 GradeGround(half3 color,half road,half coverage){
    half3 tint=lerp(_GrassTint.rgb,_RoadTint.rgb,road);
    half3 balance=1.0h+_GroundWarmth*half3(.12h,.04h,-.32h);
    half3 graded=color*tint*balance;
    half luminance=dot(graded,half3(.299h,.587h,.114h));
    graded=lerp(luminance.xxx,graded,_GroundSaturation);
    graded=((graded-.5h)*_GroundContrast+.5h)*_GroundBrightness;
    return lerp(color,graded,coverage*_GroundMix);
   }
   // 地面与远景共用图集，按地形高度、位置和原色分区处理。
   half4 frag(v2f i):SV_Target {
    half3 c=tex2D(_MainTex,i.uv).rgb;
    half l=dot(c,half3(.32,.55,.13));
    float3 p=i.p;
    half meadow=saturate((c.g-c.r+.02)*5)*saturate((c.g-c.b)*6);
    half earth=1-smoothstep(24,34,abs(p.x));
    half3 olive=half3(1.09,1.015,.404)*l+half3(.039,.028,.036);
    half3 field=lerp(c,olive,meadow*_Autumn*(.82-.16*_Daylight));
    half floorLevel=1-smoothstep(.18,1.6,abs(p.y+.445));
    half mud=earth*floorLevel;
    field=lerp(field,l*half3(1.08,.835,.608)+half3(.035,.026,.018),mud*.43);
    half weight=(1-smoothstep(68,79,abs(p.z)))*floorLevel;
    float2 dx=ddx(p.zx),dy=ddy(p.zx);
    half shadow=0;
    // 水面、天幕和高处建筑无需读取道路遮罩。
    UNITY_BRANCH
    if(weight>0){
      float2 scale=1.0/float2(160,120);
      half ink=tex2Dgrad(_Wear,p.zx*scale+.5,dx*scale,dy*scale).r;
      shadow=(ink-.502)*_Power*weight;
    }
    field+=half3(.018,.010,.006);
    field=field*half3(1,.98,.92)+shadow*half3(.89,.79,.64);
    field+=half3(.006,.009,.017);
    field=field*half3(1.086,1.072,1.026)+half3(.016,.01,.005);
    field=lerp(field,half3(.14,.104,.095),.16*saturate(-shadow*3));
    field+=.052*mud*saturate(1-abs(p.x)*.045);
    // 河水呈灰青色，远处保留原山脊的明暗层次。
    half water=saturate((c.b-c.r)*4)*saturate((c.g-c.r)*5)*saturate(-p.y-.75);
    half3 river=lerp(half3(.04,.231,.298),half3(.72,1.02,.937),l);
    field=lerp(field,river,water*.67);
    half dist=smoothstep(62,75,-p.x);
    UNITY_BRANCH
    if(p.x< -62 || i.uv.x< -1) {
      // 把远景画片与天幕投到同一参考平面，避免移动时出现接缝。
      float3 cam=_WorldSpaceCameraPos;
      float3 plane=cam+(p-cam)*((cam.x+80)/max(.1,cam.x-p.x));
      float2 st=plane.zy;
      float2 d=(st-float2(-5,6.1))*float2(1,.94);
      float r=length(d);
      half clouds=tex2D(_Cloud,st*float2(.017,.098)+float2(.004*_Time.y,0)).r;
      // 提亮天顶，保留暖色地平线和烽烟轮廓。
      half clearSky=smoothstep(2-5*_Daylight,27-5*_Daylight,st.y+(6-3*_Daylight)*clouds);
      half3 zenith=lerp(half3(.395,.558,.726),half3(.275,.697,.973),_Daylight);
      half3 dusk=lerp(half3(1,.845,.606)+_Daylight*half3(0,.032,.038),zenith,clearSky);
      dusk+=half3(.236,.205,.158)*(clouds-.41)+half3(.146,.131,.088)*saturate(1-r*.054);
      dusk=lerp(dusk,half3(1,1,.91),1-smoothstep(3.15,3.47,r));
      half sky=smoothstep(.46,.88,l)*saturate((c.b-c.r+.055)*5);
      sky=max(sky,smoothstep(4,10.5,p.y));
      half3 ridge=lerp(half3(.21,.271,.325),half3(.938,.795,.600),l)+.048;
      ridge=lerp(ridge,lerp(half3(.175,.331,.447),half3(1,.858,.663),l)+.05,_Daylight);
      half3 horizon=lerp(ridge,dusk,sky);
      field=lerp(field,horizon,dist*saturate(.51+_Mist));
      if(i.uv.x< -1||p.y>10.5)field=dusk;
      // 河面保留破碎的暖色倒影。
      half ripple=tex2D(_Cloud,p.zx*float2(.038,.61)+float2(0,.027*_Time.y)).r;
      half glint=saturate(1-abs(p.z+5+(ripple-.5)*5)*.096)*smoothstep(62,68,-p.x);
      field+=half3(.27,.176,.075)*glint*smoothstep(.37,.85,ripple)*saturate(-p.y-1.95);
    }else if(abs(p.z)>56 && p.y>3){
      // 仅将蓝瓦按所属阵营染色。
      half tile=saturate(6*(c.b-c.r))*saturate(6*(c.b-c.g));
      half3 roof=p.z<0?half3(.13,.025,.023)+l*half3(1.19,.59,.43):half3(.05,.09,.15)+l*half3(.41,.78,1.15);
      field=lerp(field,roof,tile);
    }
    // 给地表和城墙留出环境亮度，远山与天幕保持独立配色。
    half3 light=half3(.735,.742,.756)+i.sunlight*half3(.745,.716,.675);
    // 主要提升背光面的亮度，避免向阳一面过曝。
    light+=half3(.112,.12,.104)*_Daylight*(1-saturate(i.sunlight*1.16));
    field*=lerp(light,half3(1,1,1),dist);
    field+=_Daylight*(1-dist)*field*saturate(1-field)*half3(.102,.135,.074);
    // 限定在战场地表，避开河水、远山和天幕所在的区域。
    // 进入城门后停止调整铺砖，保留城墙两侧草坪的调色。
    half nearRoad=1-smoothstep(56,63,abs(p.z));
    half groundMask=floorLevel*max(nearRoad,meadow)*(1-smoothstep(55,61,abs(p.x)))*step(0,i.uv.x);
    field=GradeGround(field,earth*(1-meadow),groundMask);
    // 保留原有接触阴影和角色投影。
    half occlusion=(1-SHADOW_ATTENUATION(i))*floorLevel;
    field*=1-_ShadowStrength*occlusion;
    // 两段河滩的水面高度各自固定，排除崖壁、地表和天幕。
    half level=abs(p.y+(p.x>0?2.08962:2.98206));
    UNITY_BRANCH
    if(_WaveStrength>0 && level<.004 && abs(p.x)>38 && i.uv.x>=0 && abs(p.z)<116){
      // 两片河面沿相反方向展开。水纹强度为零时跳过全部三次纹理采样。
      float2 axis=float2(1,sign(p.x));
      field=RiverWaves(field,p,dx*axis,dy*axis);
    }
    return half4(saturate(field),1);
   }
   ENDCG
  }
  // 为内置管线的屏幕空间阴影提供场景深度。
  UsePass "Legacy Shaders/VertexLit/SHADOWCASTER"
 }
}
