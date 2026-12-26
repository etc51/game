Shader "SovereignVector/Environment/Line"
{
    Properties
    {
        _BaseColor("Base", Color) = (1,1,1,1)
        _DashEnabled("Dashed", Float) = 0
        _DashScale("Dash scale", Float) = 8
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
                float _DashEnabled;
                float _DashScale;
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
                half phase = frac(input.uv.x * max(1.0, _DashScale));
                half dash = lerp(1.0, step(phase, 0.58), _DashEnabled);
                half4 color = _BaseColor * input.color;
                color.rgb *= lerp(1.0, 0.76, _NightFactor);
                color.a *= dash;
                clip(color.a - 0.003);
                return color;
            }
            ENDHLSL
        }
    }
}
