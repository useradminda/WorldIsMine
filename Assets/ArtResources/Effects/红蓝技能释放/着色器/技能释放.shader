Shader "WorldIsMine/特效/红蓝技能释放"
{
    Properties
    {
        [HideInInspector] _CastData ("起点、阵营、朝向", Vector) = (-0.16,0,1,0)
        [NoScaleOffset] _Frames ("旧版粒子曲线", 2D) = "black" {}
        [NoScaleOffset] _Wave ("上冲", 2D) = "white" {}
        [NoScaleOffset] _Spark ("飞散", 2D) = "white" {}
        [NoScaleOffset] _Light ("飞散亮度", 2D) = "white" {}
        [NoScaleOffset] _Burst ("地面扩散", 2D) = "white" {}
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
            sampler2D _Frames, _Wave, _Spark, _Light, _Burst;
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
                half4 color : COLOR0;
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

            // 旧版每粒子按每秒一百二十次采样，四行分别存几何和溶解、拉伸轴和半宽、红色、蓝色。
            Varyings vert(Input v)
            {
                UNITY_SETUP_INSTANCE_ID(v);
                Varyings o = (Varyings)0;
                float4 cast = UNITY_ACCESS_INSTANCED_PROP(Cast, _CastData);
                float t = cast.x < 0 ? -cast.x : _Time.y - cast.x;
                o.pos = float4(2,2,2,1);
                if (t < 0 || t >= 0.71) return o;
                float2 coord = float2(t * 120 + 0.5, v.uv.z + 0.5);
                float4 pose = tex2Dlod(_Frames, float4(coord * _Frames_TexelSize.xy,0,0));
                float2 tint = coord + float2(0, 2 + cast.y);
                o.color = tex2Dlod(_Frames, float4(tint * _Frames_TexelSize.xy,0,0));
                if (o.color.a <= 0 || pose.w >= 1) return o;
                float3 origin = float3(0,1,0);
                float3 p;
                if (v.uv.w == 1)
                {
                    // 按当前视线构建拉伸粒子的横轴，视角改变时仍能看到光片的正面。
                    float4 axis = tex2Dlod(_Frames, float4((coord + float2(0,1)) * _Frames_TexelSize.xy,0,0));
                    float3 center = origin + RotateCast(pose.xyz, cast.zw);
                    float3 along = RotateCast(axis.xyz, cast.zw);
                    float3 eye = ObjSpaceViewDir(float4(center,1));
                    float3 side = cross(eye, along);
                    side *= rsqrt(max(dot(side, side), 1e-10));
                    p = center + along * v.vertex.x + side * (axis.w * v.vertex.y);
                }
                else
                {
                    p = origin + RotateCast(v.vertex.xyz * pose.x, cast.zw);
                }
                o.pos = UnityObjectToClipPos(float4(p,1));
                o.uv = float4(v.uv.xy, pose.w, v.uv.w);
                UNITY_TRANSFER_FOG(o, o.pos);
                #ifdef SOFTPARTICLES_ON
                    o.screen = ComputeScreenPos(o.pos);
                    o.screen.z = -UnityObjectToViewPos(p).z;
                #endif
                return o;
            }

            // 沿用三层原图及原材质的遮罩、颜色曲线和溶解阈值。
            half4 frag(Varyings i) : SV_Target
            {
                half4 col = i.color;
                half2 mask;
                half limit = 0.2h;
                half gain = 10;
                UNITY_BRANCH
                if (i.uv.w < 0.5)
                    mask = tex2D(_Wave, i.uv.xy).gb;
                else if (i.uv.w < 1.5)
                {
                    mask = tex2D(_Spark, i.uv.xy).gb;
                    half4 light = tex2D(_Light, i.uv.xy);
                    col.rgb *= lerp(0.6415094h, 1.0h, smoothstep(0, 1, light.r));
                    col.a *= light.a;
                }
                else
                {
                    mask = tex2D(_Burst, i.uv.xy).gb;
                    limit = 1;
                    gain = 5;
                }
                col.a *= smoothstep(0, limit, mask.x - i.uv.z) * saturate(mask.y * gain);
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
