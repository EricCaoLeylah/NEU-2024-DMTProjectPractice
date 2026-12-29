Shader "JustDanceLab/CoachGlassInk"
{
    Properties
    {
        [HDR] _NeonColor ("Glass Tint", Color) = (0.1, 0.9, 0.96, 1)
        _SphereMode ("Sphere Mode (0 stroke, 1 head)", Float) = 0
        _Milkiness ("Milky Frost Mix", Range(0, 1)) = 0.12
        _NoiseScale ("Frost Grain Scale", Float) = 48
        _NoiseStrength ("Frost Grain Strength", Range(0, 1)) = 0.10
        _SheenStrength ("Gloss Sheen Strength", Range(0, 1)) = 0.30
        _RimStrength ("Glass Edge Light", Range(0, 1)) = 0.30
        _Opacity ("Opacity", Range(0, 1)) = 1
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent"
            "Queue" = "Transparent"
            "RenderPipeline" = "UniversalPipeline"
            "IgnoreProjector" = "True"
        }

        // RGB: 普通透明混合；Alpha: 单独累计覆盖率，让 RT 保存正确的预乘颜色。
        Blend SrcAlpha OneMinusSrcAlpha, One OneMinusSrcAlpha
        ZWrite Off
        Cull Off

        Pass
        {
            Name "CoachGlassInk"
            Tags { "LightMode" = "SRPDefaultUnlit" }

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _NeonColor;
                float _SphereMode;
                float _Milkiness;
                float _NoiseScale;
                float _NoiseStrength;
                float _SheenStrength;
                float _RimStrength;
                float _Opacity;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                half4 color : COLOR;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                half4 color : COLOR;
                float2 uv : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
            };

            float Hash21(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            float ValueNoise(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                float a = Hash21(i);
                float b = Hash21(i + float2(1.0, 0.0));
                float c = Hash21(i + float2(0.0, 1.0));
                float d = Hash21(i + float2(1.0, 1.0));
                return lerp(lerp(a, b, f.x), lerp(c, d, f.x), f.y);
            }

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.color = input.color;
                output.uv = input.uv;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                half3 baseColor = _NeonColor.rgb * input.color.rgb;
                half alpha = _NeonColor.a * input.color.a * _Opacity;
                half3 glass = lerp(baseColor, half3(1.0, 1.0, 1.0), _Milkiness);
                float grain = ValueNoise(input.positionWS.xy * _NoiseScale + input.uv * 5.31);

                if (_SphereMode > 0.5)
                {
                    // 圆头做成磨砂玻璃珠：上亮下深、左上柔和高光、边缘一圈玻璃厚度光。
                    float2 d = input.uv * 2.0 - 1.0;
                    float r2 = saturate(dot(d, d));
                    float r = sqrt(r2);
                    float z = sqrt(saturate(1.0 - r2));
                    half3 color = glass * lerp(0.68, 1.08, saturate(d.y * 0.5 + 0.5));
                    color *= lerp(0.92, 1.0, z);

                    float2 lightDir = d - float2(-0.32, 0.42);
                    float highlight = exp(-dot(lightDir, lightDir) / 0.085);
                    color += half3(1.0, 1.0, 1.0) * _SheenStrength * 0.72 * highlight;

                    float rim = pow(saturate(r), 2.8) * saturate(0.65 - d.y * 0.55);
                    color += half3(1.0, 1.0, 1.0) * _RimStrength * 0.42 * rim;
                    color *= 1.0 + (grain - 0.5) * _NoiseStrength;
                    return half4(color, saturate(alpha));
                }

                // 四肢和躯干轮廓：染色磨砂玻璃条，带细颗粒、轻微明暗和斜向光泽。
                float diagonal = dot(input.positionWS.xy, float2(0.74, 0.92));
                float sheen = pow(saturate(0.5 + 0.5 * sin(diagonal * 6.2 + 0.35)), 7.0);
                half3 stroke = glass * (0.96 + (grain - 0.5) * _NoiseStrength);
                stroke += half3(1.0, 1.0, 1.0) * _SheenStrength * 0.30 * sheen;
                float sideLight = saturate(input.positionWS.y * 0.32 + 0.60);
                stroke *= lerp(0.88, 1.06, sideLight);
                return half4(stroke, saturate(alpha));
            }
            ENDHLSL
        }
    }
}
