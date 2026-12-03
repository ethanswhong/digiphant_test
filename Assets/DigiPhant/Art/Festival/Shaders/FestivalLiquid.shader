Shader "DigiPhant/Festival Liquid"
{
    Properties
    {
        _Tint ("Liquid color", Color) = (0.12, 0.76, 0.72, 1)
        _Falling ("Falling water", Range(0, 1)) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        Cull Off
        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Tint;
                float _Falling;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; float3 positionWS : TEXCOORD1; };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.uv = input.uv;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float time = _Time.y;
                float2 p = input.positionWS.xz * 2.75;
                float ripples = sin(p.x * 2.7 + p.y * 3.5 + sin(p.y * 2 - time) - time * 2.1)
                    + sin(p.x * 3.2 - p.y * 2.6 + time * 1.3);
                float pool = ripples * .47 + sin(length(input.uv - .53) * 78 - time * 2.7) * .85;
                float streaks = sin(input.uv.x * 76 + sin(input.uv.y * 9 - time * 2))
                    + sin(input.uv.x * 34 + input.uv.y * 12 - time * 5);
                float pattern = lerp(pool, streaks, _Falling);
                float glint = smoothstep(.92, 1.78, pattern);
                float bands = smoothstep(.0, 1.2, pattern) * .26;
                float3 color = _Tint.rgb * (.73 + bands) + glint * float3(.73, .83, .79);
                return half4(color, 1);
            }
            ENDHLSL
        }
    }
}
