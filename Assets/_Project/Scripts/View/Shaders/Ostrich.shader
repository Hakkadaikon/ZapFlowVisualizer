// 背景のダチョウ。背景の紫に近い色で、さりげなく溶け込ませる
Shader "ZapFlow/Ostrich"
{
    Properties { _Mask ("形", 2D) = "black" {} }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent-100" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha ZWrite Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Common.hlsl"
            TEXTURE2D(_Mask); SAMPLER(sampler_Mask);
            float Mask(float2 uv) { return SAMPLE_TEXTURE2D(_Mask, sampler_Mask, uv).r; }
            float4 Frag(Varyings i) : SV_Target
            {
                float mask = Mask(i.uv), up = i.uv.y;
                // 右上の縁だけ、わずかに明るくする
                float rim = mask * saturate(1 - Mask(i.uv + float2(.006, .005))) * smoothstep(.35, .95, up);
                float fade = up > .5 ? lerp(.75, .9, up * 2 - 1) : lerp(.06, .75, up * 2);
                float3 c = lerp(float3(.08, .045, .21), float3(.15, .095, .34), up) + rim * float3(.3, .24, .5);
                return float4(c, mask * fade * .24 + rim * .12);
            }
            ENDHLSL
        }
    }
}
