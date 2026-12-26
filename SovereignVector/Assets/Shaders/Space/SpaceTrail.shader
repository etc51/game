Shader "SovereignVector/Space/Trail"
{
    Properties
    {
        _BaseColor("Vector color", Color) = (0.384,0.839,0.910,1)
        _Opacity("Opacity", Range(0,1)) = 1
        _DashEnabled("Dashed", Float) = 0
        _DashScale("Dash scale", Float) = 10
        _FadeTail("Fade tail", Float) = 0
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
                float _Opacity;
                float _DashEnabled;
                float _DashScale;
                float _FadeTail;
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
                half dash = lerp(1.0, step(phase, 0.62), _DashEnabled);
                half tail = smoothstep(0.0, 0.22, input.uv.x) * lerp(1.0, input.uv.x, 0.35);
                half fade = lerp(1.0, tail, _FadeTail);
                half4 color = _BaseColor * input.color;
                color.a *= _Opacity * dash * fade;
                clip(color.a - 0.003);
                return color;
            }
            ENDHLSL
        }
    }
}
