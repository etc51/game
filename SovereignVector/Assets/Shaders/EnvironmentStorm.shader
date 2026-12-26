Shader "SovereignVector/Environment/Storm"
{
    Properties
    {
        _BaseColor("Phase color", Color) = (0.94,0.64,0.29,1)
        _RiskColor("Danger sector", Color) = (0.94,0.42,0.38,1)
        _Severity("Severity", Range(0,1)) = 0.7
        _Confidence("Confidence", Range(0,1)) = 0.8
        _Phase("0 forecast, 1 active, 2 decaying, 3 resolved", Float) = 0
        _Opacity("Opacity", Range(0,1)) = 0.7
        _Elapsed("Elapsed seconds", Float) = 0
        _MotionEnabled("Motion enabled", Float) = 1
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

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                half4 _RiskColor;
                float _Severity;
                float _Confidence;
                float _Phase;
                float _Opacity;
                float _Elapsed;
                float _MotionEnabled;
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
                float2 p = input.uv * 2.0 - 1.0;
                float radius = length(p);
                float angle = atan2(p.y, p.x);
                float spin = _Elapsed * 0.18 * _MotionEnabled;
                half wave = 0.5 + 0.5 * sin(angle * 3.0 - radius * 19.0 + spin);
                half spiral = smoothstep(0.48, 0.78, wave);
                spiral *= smoothstep(0.12, 0.25, radius) * (1.0 - smoothstep(0.78, 1.0, radius));
                half ring = smoothstep(0.80, 0.87, radius) * (1.0 - smoothstep(0.94, 1.0, radius));
                half resolved = step(2.5, _Phase);
                spiral *= 1.0 - resolved;

                half sector = smoothstep(0.20, 0.75, 0.5 + 0.5 * sin(angle - 0.8));
                half risk = sector * spiral * _Severity;
                half3 rgb = lerp(_BaseColor.rgb, _RiskColor.rgb, risk);
                rgb *= lerp(1.0, 0.80, _NightFactor);
                half spiralAlpha = spiral * lerp(0.24, 0.58, _Severity);
                half ringAlpha = ring * lerp(0.45, 0.80, _Confidence);
                half alpha = (spiralAlpha + ringAlpha) * _Opacity;
                clip(alpha - 0.003);
                return half4(rgb, alpha);
            }
            ENDHLSL
        }
    }
}
