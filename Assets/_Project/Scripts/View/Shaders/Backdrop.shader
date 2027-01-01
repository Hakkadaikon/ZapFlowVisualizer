// 背景: 深い紫の、ごく弱い濃淡
Shader "ZapFlow/Backdrop"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Background" "Queue" = "Background" }
        Pass
        {
            Cull Front ZWrite Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Common.hlsl"
            float4 Frag(Varyings i) : SV_Target
            {
                float2 q = (i.clip.xy / _ScreenParams.xy - float2(.38, .5)) * float2(1.25, 1.5);
                float glow = exp(-dot(q, q) * 6.);
                float up = smoothstep(-.9, .6, normalize(i.local).y);
                float3 c = lerp(float3(.0042, .0032, .0075), float3(.0125, .0095, .021), up) + float3(.066, .038, .128) * glow;
                return float4(c + Grain(i.clip.xy) * .0016, 1);
            }
            ENDHLSL
        }
    }
}
