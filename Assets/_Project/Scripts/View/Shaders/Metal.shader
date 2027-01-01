// 磨いた金属とガラス。映り込みは計算で作るので、反射用の絵も影も要らない
Shader "ZapFlow/Metal"
{
    Properties
    {
        _Tint ("色", Color) = (.56, .57, .6, 1)
        _Clear ("透け具合", Range(0, 1)) = 0
        [Enum(UnityEngine.Rendering.BlendMode)] _Dst ("合成先", Float) = 0
        [Toggle] _ZWrite ("奥行きを書く", Float) = 1
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" }
        Pass
        {
            Blend One [_Dst] ZWrite [_ZWrite]
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Common.hlsl"
            CBUFFER_START(UnityPerMaterial)
            float4 _Tint; float _Clear; float _Dst; float _ZWrite;
            CBUFFER_END
            float4 Frag(Varyings i) : SV_Target
            {
                float3 n = normalize(i.normal), v = normalize(_WorldSpaceCameraPos - i.world);
                float facing = saturate(dot(n, v)), fresnel = pow(1. - facing, 4.);
                float3 c = Studio(reflect(-v, n)) * lerp(_Tint.rgb, 1, fresnel);
                c = lerp(c, c * (.25 + fresnel * 1.2) + _Tint.rgb * .03, _Clear);
                return float4(c, lerp(1, .15 + fresnel * .6, _Clear));
            }
            ENDHLSL
        }
    }
}
