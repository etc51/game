Shader "SovereignVector/Space/Body"
{
    Properties
    {
        _BaseMap("NASA albedo", 2D) = "black" {}
        _NightMap("NASA night", 2D) = "black" {}
        _BaseColor("Tint", Color) = (1,1,1,1)
        _NightBlend("Night blend", Range(0,1)) = 0
        _HasNight("Has night map", Float) = 0
        _LightDirection("Incoming light", Vector) = (-0.5,0.4,-0.8,0)
        _RimColor("Rim", Color) = (0.30,0.61,0.76,1)
        _RimStrength("Rim strength", Range(0,0.5)) = 0.18
        _Opacity("Opacity", Range(0,1)) = 1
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

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);
            TEXTURE2D(_NightMap);
            SAMPLER(sampler_NightMap);

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                half4 _RimColor;
                float4 _LightDirection;
                float _NightBlend;
                float _HasNight;
                float _RimStrength;
                float _Opacity;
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
                float radiusSquared = dot(p, p);
                clip(1.0 - radiusSquared);
                float3 normal = normalize(float3(p.x, p.y, sqrt(max(0.0001, 1.0 - radiusSquared))));
                float longitude = atan2(normal.x, normal.z) / (2.0 * 3.14159265) + 0.5;
                float latitude = asin(clamp(normal.y, -1.0, 1.0)) / 3.14159265 + 0.5;
                float2 sphericalUv = float2(longitude, latitude);

                half3 albedo = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, sphericalUv).rgb;
                half3 night = SAMPLE_TEXTURE2D(_NightMap, sampler_NightMap, sphericalUv).rgb;
                albedo = lerp(albedo, night, saturate(_NightBlend * _HasNight));

                float incidence = dot(normal, normalize(-_LightDirection.xyz));
                half terminator = smoothstep(-0.20, 0.24, incidence);
                half illumination = lerp(0.14, 1.0, terminator);
                half rim = pow(saturate(1.0 - normal.z), 3.0) * _RimStrength;
                half3 rgb = albedo * _BaseColor.rgb * illumination + _RimColor.rgb * rim;
                half edge = 1.0 - smoothstep(0.94, 1.0, radiusSquared);
                half alpha = edge * _Opacity * _BaseColor.a;
                clip(alpha - 0.003);
                return half4(rgb, alpha);
            }
            ENDHLSL
        }
    }
}
