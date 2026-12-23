#include "UnityCG.cginc"
// Upgrade NOTE: excluded shader from OpenGL ES 2.0 because it uses non-square matrices
#pragma exclude_renderers gles

UNITY_INSTANCING_BUFFER_START(PhoenixData)
    UNITY_DEFINE_INSTANCED_PROP(float4, _Flight)
UNITY_INSTANCING_BUFFER_END(PhoenixData)

// 实例以出池时间为零点，场景预览时直接显示平飞状态。
float PhoenixTime()
{
    float2 flight = UNITY_ACCESS_INSTANCED_PROP(PhoenixData, _Flight).xy;
    return flight.y > 0 ? max(0, _Time.y - flight.x) : _Time.y + 2.1;
}

#ifndef PHOENIX_MIST
sampler2D _Poses;
float4 _Poses_TexelSize;

struct PhoenixInput
{
    float4 vertex : POSITION;
    float3 normal : NORMAL;
    float4 tangent : TANGENT;
    float2 uv : TEXCOORD0;
    float4 bone : TEXCOORD2;
    float4 weight : TEXCOORD3;
    UNITY_VERTEX_INPUT_INSTANCE_ID
};

// 每根骨骼存三行仿射变换，纵向双线性插值恢复相邻姿势。
float3x4 PhoenixBone(float id, float y)
{
    float x = (id*3 + 0.5) * _Poses_TexelSize.x;
    return float3x4(tex2Dlod(_Poses,float4(x,y,0,0)),
                    tex2Dlod(_Poses,float4(x+_Poses_TexelSize.x,y,0,0)),
                    tex2Dlod(_Poses,float4(x+2*_Poses_TexelSize.x,y,0,0)));
}

// 俯冲结束后以原控制器三倍速播放翼拍，重复最后三分之一秒。
void PhoenixSkin(inout PhoenixInput v)
{
    // 录制时首个样本已经执行了一帧动画。
    float frame = max(0, PhoenixTime()*60 - 1);
    frame = frame < 122 ? frame : 122 + frac((frame-122)/20)*20;
    float y = (frame+0.5)*_Poses_TexelSize.y;
    float3x4 skin = PhoenixBone(v.bone.x,y)*v.weight.x;
    if (v.weight.y>0) skin += PhoenixBone(v.bone.y,y)*v.weight.y;
    if (v.weight.z>0) skin += PhoenixBone(v.bone.z,y)*v.weight.z;
    if (v.weight.w>0) skin += PhoenixBone(v.bone.w,y)*v.weight.w;
    v.vertex.xyz = mul(skin, v.vertex);
    v.normal = normalize(mul((float3x3)skin, v.normal));
    v.tangent.xyz = normalize(mul((float3x3)skin, v.tangent.xyz));
}
#endif