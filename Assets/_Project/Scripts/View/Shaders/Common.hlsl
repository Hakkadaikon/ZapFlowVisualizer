#ifndef ZAPFLOW_COMMON
#define ZAPFLOW_COMMON
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

struct Attributes { float4 position : POSITION; float3 normal : NORMAL; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
struct Varyings { float4 clip : SV_POSITION; float3 world : TEXCOORD0; float3 normal : TEXCOORD1; float3 local : TEXCOORD2; float2 uv : TEXCOORD3; };

Varyings Vert(Attributes v)
{
    Varyings o;
    UNITY_SETUP_INSTANCE_ID(v);
    o.local = v.position.xyz;
    o.world = TransformObjectToWorld(v.position.xyz);
    o.normal = TransformObjectToWorldNormal(v.normal);
    o.clip = TransformWorldToHClip(o.world);
    o.uv = v.uv;
    return o;
}

// 帯が出ないように足す、ごく細かな揺らぎ
float Grain(float2 pixel) { return frac(sin(dot(pixel, float2(12.9898, 78.233))) * 43758.5453) - .5; }

// 撮影用の照明を模した、細長い光源の映り込み。細い物では1画素の中で向きが大きく変わるので、その分だけ光源をぼかす
float3 Studio(float3 d)
{
    float w = fwidth(d.x) * .75 + fwidth(d.y) * .25;
    float key = smoothstep(.06 + w, .0, abs(d.x + .62)) * .06 / (.06 + w) * smoothstep(-.5, .2, d.y);
    float rim = smoothstep(.035 + w, .0, abs(d.x - .74)) * .035 / (.035 + w) * smoothstep(-.7, .1, d.y);
    float top = smoothstep(.72, .95, d.y);
    float floor = smoothstep(-.3, -1., d.y);
    return float3(.045, .04, .065) + key * float3(1.9, 1.85, 2.) + rim * float3(1.5, 1.1, 2.4) + top * float3(.75, .72, .85) + floor * float3(.10, .05, .22);
}
#endif
