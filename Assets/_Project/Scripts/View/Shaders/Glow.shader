// 光の筋と芯。筋は円柱の長さ方向に、先頭 _Head まで光る
Shader "ZapFlow/Glow"
{
    Properties
    {
        [HDR] _Color ("色", Color) = (1, 1, 1, 1)
        _Head ("先頭の位置", Range(0, 1.2)) = 1.2
        _Tail ("尾の強さ", Range(0, 4)) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent" }
        Pass
        {
            Blend One One ZWrite Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Common.hlsl"
            CBUFFER_START(UnityPerMaterial)
            float4 _Color; float _Head; float _Tail;
            CBUFFER_END
            float4 Frag(Varyings i) : SV_Target
            {
                float x = i.local.y * .5 + .5;
                float lit = smoothstep(_Head + .004, _Head - .004, x);
                float tail = exp(-max(_Head - x, 0) * 8.) * _Tail;
                return float4((_Color.rgb * (1 + tail) + tail * .4) * lit + float3(.05, .04, .075) * (1 - lit), 1);
            }
            ENDHLSL
        }
    }
}
