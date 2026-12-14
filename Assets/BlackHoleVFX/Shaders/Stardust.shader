Shader "BlackHoleVFX/Stardust"
{
    Properties
    {
        _Brightness ("Brightness", Range(0,4)) = 1
        _Glint ("Glint", Range(0,1)) = 0
    }
    SubShader
    {
        Tags { "Queue"="Transparent+1" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Blend One One
        ColorMask RGB
        Cull Off ZWrite Off Lighting Off
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            half _Brightness, _Glint;
            // 给星尘和星芒共用的粒子面片传递颜色与坐标。
            struct ParticleData
            {
                float4 pos : SV_POSITION;
                half4 color : COLOR;
                float2 uv : TEXCOORD0;
            };

            // 读取粒子系统中设置的颜色渐变和透明度。
            ParticleData vert(appdata_full v)
            {
                ParticleData o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.color = v.color * _Brightness;
                o.color.a = v.color.a;
                o.uv = v.texcoord.xy * 2 - 1;
                return o;
            }

            // 使用柔和亮点与十字星芒，拉伸粒子时沿速度方向形成光丝。
            half4 frag(ParticleData i) : SV_Target
            {
                half2 q = abs(i.uv);
                half d = dot(q,q);
                half halo = exp2(-5.0h*d)*0.32h;
                half star = exp2(-70.0h*q.x*q.y - 2.8h*(q.x+q.y));
                half light = exp2(-lerp(17.0h,70.0h,_Glint)*d) + halo + _Glint*star;
                return half4(i.color.rgb * i.color.a * light * saturate(1-d),0);
            }
            ENDCG
        }
    }
}
