Shader "WorldIsMine/Effects/DoorDebris"
{
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" }
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            struct Varying { float4 pos : SV_POSITION; half4 color : COLOR; };
            // 粒子网格按棱面明暗分色，让远景中的碎瓦和石块也有立体感。
            Varying vert(appdata_full v)
            {
                Varying o;
                o.pos = UnityObjectToClipPos(v.vertex);
                float3 n = UnityObjectToWorldNormal(v.normal);
                half light = dot(n,normalize(float3(0.55,1.0,-0.4)));
                o.color = v.color;
                o.color.rgb *= 0.45h + 0.34h*step(-0.2h,light) + 0.49h*step(0.4h,light);
                return o;
            }
            // 输出粒子与碎块网格共同决定的颜色。
            half4 frag(Varying i) : SV_Target { return i.color; }
            ENDCG
        }
    }
}