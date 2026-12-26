Shader "WorldIsMine/沙场/烽烟" {
 Properties { _Noise ("烟絮",2D)="white"{} _Amount ("烟尘浓度",Range(0,1.5))=1 }
 SubShader {
  Tags {"Queue"="Transparent-10" "RenderType"="Transparent" "IgnoreProjector"="True"}
  Pass {
   Cull Off ZWrite Off Blend SrcAlpha OneMinusSrcAlpha
   CGPROGRAM
   #pragma target 3.0
   #pragma vertex vert
   #pragma fragment frag
   #include "UnityCG.cginc"
   sampler2D _Noise;
   float _Amount;
   struct input {float4 vertex:POSITION;fixed4 color:COLOR;float4 uv:TEXCOORD0;};
   struct v2f {float4 pos:SV_POSITION;half4 color:COLOR;float4 uv:TEXCOORD0;};
   // 合并的烟片按顶点标记区分烽火、炊烟、飞灰与地表薄尘。
   v2f vert(input v){
    v2f o;
    float3 p=mul(unity_ObjectToWorld,v.vertex).xyz;
    float t=_Time.y;
    float phase=t+v.uv.w;
    o.color=v.color;
    float h=v.uv.y;
    if(v.uv.z>3.5){o.color.a*=.91+.08*sin(t*8);}else if(v.uv.z>2.5){
      float life=frac(phase*.32);
      p.y+=life*3.5;p.z+=life*2+.22*sin(phase*3);
      o.color.a*=saturate(4*life*(1-life));
    }else if(v.uv.z>1.5){
      p.z+=4*sin(.24*phase);o.color.a*=.54+.45*sin(.65*phase);
    }else if(v.uv.z>.5){
      p.y+=h*(.28*sin(phase*8)+.2*cos(phase*13));p.z+=h*.2*sin(phase*6);
    }else{
      p.z+=h*(sin(phase*1.1-3*h)+sin(phase*.6));
    }
    o.pos=mul(UNITY_MATRIX_VP,float4(p,1));o.uv=v.uv;return o;
   }
   // 两层平铺噪声随风上升，两端柔和淡出。
   half4 frag(v2f i):SV_Target{
    float2 uv=i.uv.xy;
    float h=uv.y;
    float mode=i.uv.z;
    float t=_Time.y+i.uv.w;
    half4 c=i.color;
    float2 p=uv*2-1;
    float n=tex2D(_Noise,uv*float2(.8,1.28)-float2(.045,.168)*t).r;
    float m=tex2D(_Noise,uv*float2(1.45,2.13)-float2(.096,.226)*t).r;
    if(mode<.5){
      float w=abs(p.x+.33*(n-.5)+.27*(m-.5))/(.19+.91*h);
      c.a*=(1-smoothstep(.05,.94,w))*(1-smoothstep(.13,1,h))*smoothstep(0,.08,h)*saturate((n+m-.47)*1.44)*_Amount;
      c.rgb+=.17*(m-.5)+h*.12;
    }else if(mode<1.5){
      float fx=1-abs(p.x+.48*h*sin(11*h-7*t))-.92*h+.64*(n+m-1);
      c.rgb=lerp(half3(1,.245,.025),half3(1,.94,.42),smoothstep(.3,.8,fx));
      c.a*=smoothstep(.0,.26,fx)*(1-smoothstep(.72,1,h))*smoothstep(0,.08,h);
    }else if(mode<2.5){
      c.a*=pow(saturate(1-dot(p,p)),2)*saturate((m+n-.64)*2)*_Amount;
    }else if(mode<3.5)c.a*=saturate(1-dot(p,p));else c.a*=pow(saturate(1-dot(p,p)),3);
    return c;
   }
   ENDCG
  }
 }
}