Shader "WorldIsMine/特效/黄色闪电落雷"
{
    Properties
    {
        [HideInInspector] _CastData ("起点、预留、朝向", Vector) = (-0.16,0,1,0)
        [NoScaleOffset] _Frames ("旧版粒子曲线", 2D) = "black" {}
        [NoScaleOffset] _Wave ("上冲", 2D) = "white" {}
        [NoScaleOffset] _Spark ("飞散", 2D) = "white" {}
        [NoScaleOffset] _Light ("飞散亮度", 2D) = "white" {}
        [NoScaleOffset] _Burst ("地面扩散", 2D) = "white" {}
        [NoScaleOffset] _Bolt ("主雷序列", 2D) = "white" {}
        [NoScaleOffset] _Fork ("分叉序列", 2D) = "white" {}
        [NoScaleOffset] _Arc ("电弧序列", 2D) = "white" {}
        [NoScaleOffset] _Wind ("风环", 2D) = "white" {}
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Blend SrcAlpha OneMinusSrcAlpha
        ColorMask RGB
        Cull Off
        ZWrite Off
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.5
            #pragma multi_compile_instancing
            #pragma multi_compile_particles
            #pragma multi_compile_fog
            #include "UnityCG.cginc"

            UNITY_INSTANCING_BUFFER_START(Cast)
                UNITY_DEFINE_INSTANCED_PROP(float4, _CastData)
            UNITY_INSTANCING_BUFFER_END(Cast)
            sampler2D _Frames, _Wave, _Spark, _Light, _Burst, _Bolt, _Fork, _Arc, _Wind;
            float4 _Frames_TexelSize;
            #ifdef SOFTPARTICLES_ON
                UNITY_DECLARE_DEPTH_TEXTURE(_CameraDepthTexture);
            #endif

            struct Input
            {
                float4 vertex : POSITION;
                float4 uv : TEXCOORD0; // 原图坐标、曲线起始行、粒子类型
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 pos : SV_POSITION;
                float4 uv : TEXCOORD0;
                half4 color : TEXCOORD3;
                float edge : TEXCOORD4;
                UNITY_FOG_COORDS(1)
                #ifdef SOFTPARTICLES_ON
                    float4 screen : TEXCOORD2;
                #endif
            };

            // 在局部水平面转动特效，保留原版每次施法的方向变化。
            float3 RotateCast(float3 p, float2 dir)
            {
                p.xz = p.xz * dir.x + float2(-p.z, p.x) * dir.y;
                return p;
            }

            // 曲线图按粒子分组，四行依次为中心及缩放、轴及宽度、颜色、溶解及序列帧偏移。
            float4 SampleRow(float frame, float row)
            {
                return tex2Dlod(_Frames, float4((float2(frame,row)+0.5)*_Frames_TexelSize.xy,0,0));
            }

            // 合并旧版九层粒子，镜头变化时重建主雷、分叉和朝向镜头的风环。
            Varyings vert(Input v)
            {
                UNITY_SETUP_INSTANCE_ID(v);
                Varyings o = (Varyings)0;
                float4 cast = UNITY_ACCESS_INSTANCED_PROP(Cast, _CastData);
                float t = cast.x < 0 ? -cast.x : _Time.y - cast.x;
                o.pos = float4(2,2,2,1);
                if (t < 0 || t >= 0.71) return o;
                float frame = t * 120;
                float row = v.uv.z;
                float kind = v.uv.w;
                o.color = SampleRow(frame, row+2);
                if (o.color.a <= 0) return o;

                // 序列图逐格切换，避免相邻闪电帧在图集内滑动。
                float4 data = SampleRow(floor(frame+0.5), row+3);
                if (data.x >= 1) return o;
                float4 pose = SampleRow(frame, row);
                float3 center = float3(0,1,0) + RotateCast(pose.xyz, cast.zw);
                float3 p;
                if (kind == 1 || kind == 3 || kind == 7)
                {
                    float4 axis = SampleRow(frame, row+1);
                    float3 along = RotateCast(axis.xyz, cast.zw);
                    float3 eye = ObjSpaceViewDir(float4(center,1));
                    float3 side = cross(eye, along);
                    side *= rsqrt(max(dot(side, side), 1e-10));
                    p = center + along * v.vertex.x + side * (axis.w * v.vertex.y);
                }
                else if (kind == 4 || kind == 5)
                {
                    float2 xy = v.vertex.xy * pose.w;
                    if (kind == 4) xy.y = v.vertex.y * SampleRow(frame,row+1).x;
                    float3 right = normalize(mul((float3x3)unity_WorldToObject, UNITY_MATRIX_V[0].xyz));
                    float3 up = normalize(mul((float3x3)unity_WorldToObject, UNITY_MATRIX_V[1].xyz));
                    p = center + right * xy.x + up * xy.y;
                }
                else
                {
                    p = center + RotateCast(v.vertex.xyz * pose.w, cast.zw);
                }
                o.pos = UnityObjectToClipPos(float4(p,1));
                o.uv = float4(v.uv.xy + data.zw + float2(0,data.y), data.x, kind);
                o.edge = v.uv.y;
                UNITY_TRANSFER_FOG(o, o.pos);
                #ifdef SOFTPARTICLES_ON
                    o.screen = ComputeScreenPos(o.pos);
                    o.screen.z = -UnityObjectToViewPos(p).z;
                #endif
                return o;
            }

            // 复用原版的贴图通道与混合方式，移除无效的噪声、扭曲和遮罩采样。
            half4 frag(Varyings i) : SV_Target
            {
                half4 col = i.color;
                float2 uv = i.uv.xy;
                float dissolve = i.uv.z;
                float kind = i.uv.w;
                UNITY_BRANCH
                if (kind < 2.5)
                {
                    half2 mask;
                    if (kind < 0.5) mask = tex2D(_Wave, uv).gb;
                    else if (kind < 1.5)
                    {
                        mask = tex2D(_Spark, uv).gb;
                        half4 light = tex2D(_Light, uv * float2(2,1));
                        col.rgb *= lerp(0.6415094h, 1.0h, smoothstep(0,1,light.r));
                        col.a *= light.a;
                    }
                    else mask = tex2D(_Burst, uv).gb;
                    col.a *= smoothstep(0, kind < 1.5 ? 0.2 : 1, mask.x-dissolve)
                        * saturate(mask.y * (kind < 1.5 ? 10 : 5));
                }
                else if (kind < 3.5)
                    col.a *= step(dissolve + 0.00001, tex2D(_Fork,uv).g);
                else if (kind < 4.5 || kind > 7.5)
                {
                    col.a *= smoothstep(0,1,tex2D(_Arc,uv).g-dissolve);
                    if (kind < 4.5) col.rgb *= half3(0.113356,1.310247,2.670157);
                }
                else if (kind < 6.5)
                    col.a *= smoothstep(0,0.26,tex2D(_Wind,uv).g-dissolve) * smoothstep(0,0.4,i.edge);
                else
                {
                    half4 bolt = tex2D(_Bolt,uv);
                    col.rgb *= smoothstep(0,1,bolt.r);
                    col.a *= bolt.a * smoothstep(0,1,1-dissolve);
                }
                #ifdef SOFTPARTICLES_ON
                    float depth = LinearEyeDepth(SAMPLE_DEPTH_TEXTURE_PROJ(_CameraDepthTexture, UNITY_PROJ_COORD(i.screen)));
                    col.a *= saturate(depth - i.screen.z);
                #endif
                UNITY_APPLY_FOG(i.fogCoord, col);
                return col;
            }
            ENDCG
        }
    }
}
