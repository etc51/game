Shader "SovereignVector/Environment/Current"
{
    Properties
    {
        _BaseColor("Base", Color) = (1,1,1,1)
        _StrokeColor("Moving stroke", Color) = (0.45,0.90,0.86,1)
        _MotionTime("Motion time", Float) = 0
        _MotionEnabled("Motion enabled", Float) = 1
        _Speed("Visual speed", Float) = 0.02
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
                half4 _StrokeColor;
                float _MotionTime;
                float _MotionEnabled;
                float _Speed;
                float _NightFactor;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
                half4 color : COLOR;
            };

            struct Varying
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                half4 color : COLOR;
            };

            Varying Vert(Attributes input)
            {
                Varying output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.uv = input.uv;
                output.color = input.color;
                return output;
            }

            half4 Frag(Varying input) : SV_Target
            {
                half isRibbon = step(0.0, input.uv.y);
                half across = abs(saturate(input.uv.y) * 2.0 - 1.0);
                half edge = lerp(1.0, 1.0 - smoothstep(0.65, 1.0, across), isRibbon);
                half phase = frac(input.uv.x - _MotionTime * _Speed * _MotionEnabled);
                half dash = smoothstep(0.72, 0.78, phase) * (1.0 - smoothstep(0.94, 1.0, phase));
                dash *= isRibbon * _MotionEnabled;

                half4 baseColor = _BaseColor * input.color;
                half3 rgb = lerp(baseColor.rgb, _StrokeColor.rgb, dash * 0.72);
                rgb *= lerp(1.0, 0.70, _NightFactor);
                half alpha = saturate(baseColor.a * edge + dash * 0.25);
                clip(alpha - 0.003);
                return half4(rgb, alpha);
            }
            ENDHLSL
        }
    }
}
