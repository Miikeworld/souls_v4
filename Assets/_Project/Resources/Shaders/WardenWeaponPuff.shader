Shader "Souls/WardenWeaponPuff"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct Attributes { float4 positionOS:POSITION; float2 uv:TEXCOORD0; half4 color:COLOR; };
            struct Varyings { float4 positionCS:SV_POSITION; float2 uv:TEXCOORD0; half4 color:COLOR; };
            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.uv = input.uv; output.color = input.color;
                return output;
            }
            half4 Frag(Varyings input):SV_Target
            {
                float2 p = input.uv * 2.0 - 1.0;
                float2 cell = floor(input.uv * 24.0);
                float grain = frac(sin(dot(cell, float2(12.9898, 78.233))) * 43758.5453);
                float shape = 1.0 - length(p * float2(0.92, 1.08)) + (grain - 0.5) * 0.13;
                half alpha = smoothstep(0.0, 0.6, shape) * input.color.a;
                return half4(input.color.rgb * (0.75 + grain * 0.25), alpha);
            }
            ENDHLSL
        }
    }
}
