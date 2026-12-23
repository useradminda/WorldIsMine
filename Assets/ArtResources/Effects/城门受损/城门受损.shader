Shader "WorldIsMine/Effects/CityDoorDamageShader"
{
    Properties
    {
        _DamageMask ("焦痕、主裂纹、细裂纹、剥落", 2D) = "black" {}
        _MainTex ("主纹理", 2D) = "white" {}
        _Color ("基础颜色", Color) = (1, 1, 1, 1)
        _ShadowColor ("卡渲阴影颜色", Color) = (0.45, 0.45, 0.55, 1)
        _ToonSteps ("卡渲分段数", Range(1, 6)) = 3
        _AmbientStrength ("环境光强度", Range(0, 2)) = 0.45
        _SpecularColor ("高光颜色", Color) = (1, 1, 1, 1)
        _SpecularStrength ("高光强度", Range(0, 1)) = 0.15
        _SpecularSize ("高光范围", Range(1, 128)) = 32
        _SlashColor ("闪白颜色", Color) = (1, 1, 1, 1)
        _FlashStrength ("闪白强度", Range(0, 1)) = 0
        [Toggle] _EnableOutline ("开启描边", Float) = 0
        _OutlineColor ("描边颜色", Color) = (0, 0, 0, 1)
        _OutlineWidth ("描边宽度", Range(0, 0.1)) = 0.02
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" }
        LOD 200
        Cull Back

        Pass
        {
            Tags { "LightMode" = "ForwardBase" }

            CGPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fwdbase

            #include "UnityCG.cginc"
            #include "Lighting.cginc"
            #include "AutoLight.cginc"

            sampler2D _MainTex, _DamageMask;
            float4 _BurnCenters[6];
            half _DamageStage;
            float4 _MainTex_ST;
            fixed4 _Color;
            fixed4 _ShadowColor;
            half _ToonSteps;
            half _AmbientStrength;
            fixed4 _SpecularColor;
            half _SpecularStrength;
            half _SpecularSize;
            fixed4 _SlashColor;
            half _FlashStrength;
            half _EnableOutline;
            fixed4 _OutlineColor;
            half _OutlineWidth;

            struct appdata
            {
                float4 vertex : POSITION;
                float3 normal : NORMAL;
                float2 uv : TEXCOORD0;
            };

            struct v2f
            {
                // AutoLight.cginc 的 TRANSFER_SHADOW 宏要求裁剪空间字段名为 pos。
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 worldPos : TEXCOORD1;
                float3 worldNormal : TEXCOORD2;
                SHADOW_COORDS(3)
                float3 localPos : TEXCOORD4;
                half3 localNormal : TEXCOORD5;
            };

            // 保留建筑照明和阴影所需坐标，传递模型空间投射信息。
            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.localPos = v.vertex.xyz;
                o.localNormal = v.normal;
                o.uv = TRANSFORM_TEX(v.uv, _MainTex);
                o.worldPos = mul(unity_ObjectToWorld, v.vertex).xyz;
                o.worldNormal = UnityObjectToWorldNormal(v.normal);
                TRANSFER_SHADOW(o);
                return o;
            }

            // 三向投射使用模型坐标，使裂纹随城门抖动，避开合并贴图的切缝。
            half4 DamageSample(float3 pos, half3 w)
            {
                half4 x = tex2D(_DamageMask, pos.yz);
                half4 y = tex2D(_DamageMask, pos.zx);
                half4 z = tex2D(_DamageMask, pos.xy);
                return x*w.x + y*w.y + z*w.z;
            }

            // 六个火源各自扩散，交叠处取较强的痕迹，避免相乘后丢失瓦片明暗。
            half3 DamageSurface(half3 color, float3 pos, half3 normal)
            {
                float influence = -10;
                [unroll] for (int k = 0; k < 6; k++)
                {
                    float4 mark = _BurnCenters[k];
                    float d = distance(pos, mark.xyz);
                    influence = max(influence, mark.w - d);
                }
                half3 weights = normal * normal;
                weights *= weights;
                weights /= max(dot(weights,half3(1,1,1)),0.0001);
                float3 uv = pos * 0.08333 + float3(0.12,0.61,0.32);
                half4 mask = DamageSample(uv, weights);
                half edge = influence + (mask.r - 0.5h) * 2.3h;
                half coverage = smoothstep(-0.12h,0.35h,edge);
                half soot = smoothstep(0.24h,1.95h,edge);
                half3 brown = color * half3(0.69h,0.48h,0.38h);
                half3 charred = color * half3(0.30h,0.235h,0.205h) + half3(0.042h,0.029h,0.027h);
                color = lerp(color,lerp(brown,charred,soot),coverage * (0.64h + 0.36h * soot));
                // 主裂纹先出现，细缝和剥落在后续受损阶段逐步展开。
                half reach = smoothstep(-1.3h,-0.18h,edge);
                half chip = smoothstep(0.48h,0.82h,mask.a) * saturate(_DamageStage-1.0h) * reach;
                color = lerp(color,color*0.52h + half3(0.16h,0.104h,0.055h),chip * 0.68h);
                half secondary = saturate((_DamageStage-1.0h)*0.56h);
                half width = 0.56h - _DamageStage*0.074h;
                half crack = max(mask.g,mask.b*secondary);
                half4 offsetMask = DamageSample(uv + float3(0.007,0.005,-0.006),weights);
                half rim = max(offsetMask.g,offsetMask.b*secondary);
                half split = smoothstep(width-0.18h,width+0.20h,crack);
                color += saturate(rim-crack)*reach*half3(0.36h,0.28h,0.19h);
                return lerp(color,color*0.12h + half3(0.043h,0.025h,0.022h),split*reach);
            }

            // 先渲染受损建筑表面，再叠加原有受击闪白。
            fixed4 frag(v2f i) : SV_Target
            {
                fixed4 texColor = tex2D(_MainTex, i.uv) * _Color;
                fixed3 normal = normalize(i.worldNormal);

                // 使用 Unity 内置主光源方向，避免逐材质传入光照方向，保持材质合批友好。
                fixed3 lightDir = normalize(UnityWorldSpaceLightDir(i.worldPos));
                fixed ndotl = saturate(dot(normal, lightDir));
                fixed shadow = SHADOW_ATTENUATION(i);

                // 将连续光照量量化为离散层级，形成卡通渲染的明暗分段。
                half steps = max(1.0h, _ToonSteps);
                half toonValue = ceil(ndotl * steps) / steps;
                fixed3 toonLight = lerp(_ShadowColor.rgb, _LightColor0.rgb, toonValue) * shadow;
                fixed3 ambient = ShadeSH9(float4(normal, 1.0)) * _AmbientStrength;
                fixed3 litColor = texColor.rgb * (ambient + toonLight);

                // 简单硬边高光，让城门等建筑材质保留明确的卡渲高光。
                fixed3 viewDir = normalize(_WorldSpaceCameraPos.xyz - i.worldPos);
                fixed3 halfDir = normalize(lightDir + viewDir);
                fixed specular = step(1.0h - _SpecularStrength,
                    pow(saturate(dot(normal, halfDir)), _SpecularSize));
                litColor += _SpecularColor.rgb * specular * _SpecularStrength * shadow;

                litColor = DamageSurface(litColor, i.localPos, i.localNormal);
                litColor = lerp(litColor, _SlashColor.rgb, saturate(_FlashStrength));
                return fixed4(litColor, texColor.a);
            }
            ENDCG
        }

        UsePass "zxf/buildCardShader/OUTLINE"
        UsePass "zxf/buildCardShader/SHADOWCASTER"
    }
    FallBack "zxf/buildCardShader"
}