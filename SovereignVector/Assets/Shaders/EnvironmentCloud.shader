Shader "SovereignVector/Environment/Cloud"
{
    Properties
    {
        _CloudTex("Coverage mask", 2D) = "white" {}
        _DayColor("Day", Color) = (0.85,0.89,0.90,1)
        _NightColor("Night", Color) = (0.33,0.40,0.46,1)
        _Coverage("Coverage", Range(0,1)) = 0.5
        _Opacity("Opacity", Range(0,1)) = 0.15
        _DriftVector("UV drift per second", Vector) = (0,0,0,0)
        _Elapsed("Elapsed seconds", Float) = 0
        _NightFactor("Night", Range(0,1)) = 0
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Cull Off
        ZWrite Off
        ZTest LEqual
        Blend SrcAlpha OneMinusSrcAlpha

        Pass
        {
            Name "UniversalForward"
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma target 2.0
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_CloudTex);
            SAMPLER(sampler_CloudTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _CloudTex_ST;
                half4 _DayColor;
                half4 _NightColor;
                float _Coverage;
                float _Opacity;
                float4 _DriftVector;
                float _Elapsed;
                float _NightFactor;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
            };

            struct Varying
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            Varying Vert(Attributes input)
            {
                Varying output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.uv = input.uv;
                return output;
            }

            half4 Frag(Varying input) : SV_Target
            {
                float2 offset = _DriftVector.xy * _Elapsed;
                float2 uv = input.uv * _CloudTex_ST.xy + _CloudTex_ST.zw + offset;
                half maskSample = SAMPLE_TEXTURE2D(_CloudTex, sampler_CloudTex, uv).r;
                half cutoff = lerp(0.78, 0.35, saturate(_Coverage));
                half mask = smoothstep(cutoff, cutoff + 0.12, maskSample);
                half3 rgb = lerp(_DayColor.rgb, _NightColor.rgb, _NightFactor);
                half alpha = mask * _Opacity * lerp(1.0, 0.65, _NightFactor);
                clip(alpha - 0.002);
                return half4(rgb, alpha);
            }
            ENDHLSL
        }
    }
}
