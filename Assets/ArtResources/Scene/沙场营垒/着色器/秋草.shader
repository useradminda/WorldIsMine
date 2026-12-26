Shader "WorldIsMine/沙场/秋草"{
 Properties { _MainTex("草簇图集",2D)="white"{} }
 SubShader {
  Tags {"Queue"="Transparent" "RenderType"="Transparent"}
  Pass {
   Tags { "LightMode"="ForwardBase" }
   ZWrite Off Blend SrcAlpha OneMinusSrcAlpha
   CGPROGRAM
   #pragma vertex vert
   #pragma fragment frag
   #include "UnityCG.cginc"
   #include "沙场主光.cginc"
   sampler2D _MainTex;
   struct v2f { float4 pos:SV_POSITION; float2 uv:TEXCOORD0; half3 light:TEXCOORD1; };
   // 交叉草片按双面透光处理，避免侧光时暗成一片。
   v2f vert(appdata_base v){
    v2f o;
    o.pos=UnityObjectToClipPos(v.vertex);
    o.uv=v.texcoord.xy;
    half facing=abs(dot(UnityObjectToWorldNormal(v.normal),_WorldSpaceLightPos0.xyz));
    o.light=.86h+CampSunlight(.45h+.55h*facing)*.68h;
    return o;
   }
   // 保留草叶原有的透明度，减少鲜绿色。
   half4 frag(v2f i):SV_Target{
    half4 c=tex2D(_MainTex,i.uv);
    half l=dot(c.rgb,half3(.29,.62,.09));
    return half4(lerp(c.rgb,l*half3(1.22,1.09,.45)+half3(.08,.042,.02),.69)*i.light,c.a);
   }
   ENDCG
  }
 }
}