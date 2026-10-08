Shader "Souls/Warden Sunset Sky"
{
    Properties
    {
        _Zenith ("Smoke above", Color) = (0.27,0.24,0.32,1)
        _Horizon ("Burning horizon", Color) = (0.72,0.32,0.16,1)
        _Ground ("Below the city", Color) = (0.12,0.075,0.1,1)
        _Exposure ("Exposure", Float) = 1
    }
    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" }
        Cull Off ZWrite Off
        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            float4 _Zenith, _Horizon, _Ground;
            float _Exposure;
            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 ray : TEXCOORD0; };
            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.ray = input.positionOS.xyz;
                return output;
            }
            float Hash(float3 p) { return frac(sin(dot(p, float3(127.1,311.7,74.7))) * 43758.5453); }
            float Noise(float3 p)
            {
                float3 cell = floor(p), f = frac(p);
                f = f * f * (3 - 2 * f);
                return lerp(lerp(lerp(Hash(cell), Hash(cell + float3(1,0,0)), f.x),
                                 lerp(Hash(cell + float3(0,1,0)), Hash(cell + float3(1,1,0)), f.x), f.y),
                            lerp(lerp(Hash(cell + float3(0,0,1)), Hash(cell + float3(1,0,1)), f.x),
                                 lerp(Hash(cell + float3(0,1,1)), Hash(cell + float3(1,1,1)), f.x), f.y), f.z);
            }
            half4 Frag(Varyings input) : SV_Target
            {
                float3 ray = normalize(input.ray);
                float height = saturate(ray.y);
                float3 colour = lerp(_Horizon.rgb, _Zenith.rgb, smoothstep(0, 0.72, height));
                colour = lerp(_Ground.rgb, colour, smoothstep(-0.22, 0.04, ray.y));
                float3 p = ray * float3(7,18,7) + float3(_Time.y * 0.006, 0, 0);
                float smoke = Noise(p) * 0.65 + Noise(p * 2.1) * 0.35;
                float veil = smoothstep(0.38, 0.72, smoke) * smoothstep(-0.04, 0.18, ray.y);
                colour = lerp(colour, _Zenith.rgb * 0.48, veil * 0.62);
                float sun = dot(ray, normalize(float3(0.35,0.18,0.8)));
                colour += float3(1,0.43,0.12) * pow(saturate(sun), 90) * 0.32;
                colour = lerp(colour, float3(1,0.76,0.39), smoothstep(0.9992, 0.9997, sun) * 0.8);
                return half4(colour * _Exposure, 1);
            }
            ENDHLSL
        }
    }
}
