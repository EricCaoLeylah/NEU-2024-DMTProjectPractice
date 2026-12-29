Shader "JustDanceLab/CoachGlassFill"
{
    Properties
    {
        [HDR] _NeonColor ("Glass Tint", Color) = (0.1, 0.9, 0.96, 1)
        _Milkiness ("Milky Frost Mix", Range(0, 1)) = 0.09
        _TopLight ("Top Light", Range(0, 1)) = 0.09
        _NoiseScale ("Frost Grain Scale", Float) = 58
        _NoiseStrength ("Frost Grain Strength", Range(0, 1)) = 0.14
        _SheenStrength ("Gloss Sheen Strength", Range(0, 1)) = 0.34
        _RimStrength ("Inner Rim Light", Range(0, 1)) = 0.42
        _RimWidth ("Inner Rim Width (UV)", Range(0.005, 0.3)) = 0.07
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

        Blend SrcAlpha OneMinusSrcAlpha, One OneMinusSrcAlpha
        ZWrite Off
        Cull Off

        Pass
        {
            Name "CoachGlassFill"
            Tags { "LightMode" = "SRPDefaultUnlit" }

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _NeonColor;
                float _Milkiness;
                float _TopLight;
                float _NoiseScale;
                float _NoiseStrength;
                float _SheenStrength;
                float _RimStrength;
                float _RimWidth;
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
                half4 tint = _NeonColor * input.color;
                half3 glass = lerp(tint.rgb, half3(1.0, 1.0, 1.0), _Milkiness);
                float2 uv = input.uv;

                // 上浅下深的染色玻璃 + 云狀磨砂底纹 + 细颗粒。
                half3 color = glass * lerp(1.0 - _TopLight, 1.035, saturate(uv.y));
                float grain = ValueNoise(input.positionWS.xy * _NoiseScale + uv * 6.17);
                color *= 1.0 + (grain - 0.5) * _NoiseStrength;
                float cloud = ValueNoise(input.positionWS.xy * _NoiseScale * 0.23 + uv * 3.1);
                color *= lerp(0.91, 1.09, cloud);

                // 一条斜向柔光，像磨砂玻璃表面的反射。
                float band = uv.x * 0.62 + uv.y * 0.78;
                float sheen = exp(-pow((band - 0.94) / 0.13, 2.0));
                color += half3(1.0, 1.0, 1.0) * _SheenStrength * 0.26 * sheen;

                // 胸腹填充区域的四边内缘亮线；与外侧粗轮廓叠出玻璃板厚度。
                float edge = min(min(uv.x, 1.0 - uv.x), min(uv.y, 1.0 - uv.y));
                float rim = 1.0 - smoothstep(0.0, _RimWidth, edge);
                color += half3(1.0, 1.0, 1.0) * _RimStrength * 0.32 * rim;

                half alpha = tint.a;
                return half4(color, saturate(alpha));
            }
            ENDHLSL
        }
    }
}
