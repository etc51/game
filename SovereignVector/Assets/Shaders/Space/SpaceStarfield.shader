Shader "SovereignVector/Space/Starfield"
{
    Properties
    {
        _Opacity("Layer opacity", Range(0,1)) = 1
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
                float _Opacity;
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
                float2 p = input.uv * 2.0 - 1.0;
                half radius = length(p);
                half disc = 1.0 - smoothstep(0.08, 1.0, radius);
                half horizontal = saturate(1.0 - abs(p.x)) * saturate(1.0 - abs(p.y) * 7.0);
                half vertical = saturate(1.0 - abs(p.y)) * saturate(1.0 - abs(p.x) * 7.0);
                half glint = (horizontal + vertical) * 0.16;
                half alpha = (disc + glint) * input.color.a * _Opacity;
                clip(alpha - 0.003);
                return half4(input.color.rgb, alpha);
            }
            ENDHLSL
        }
    }
}
