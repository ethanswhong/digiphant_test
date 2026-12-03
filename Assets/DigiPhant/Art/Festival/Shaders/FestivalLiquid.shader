Shader "DigiPhant/Festival Liquid"
{
    Properties
    {
        _Tint ("Liquid color", Color) = (0.12, 0.76, 0.72, 1)
        _Falling ("Falling water", Range(0, 1)) = 0
        _Drain ("Drain progress", Range(0, 1)) = 0
        _SipRipple ("Sip ripples", Range(0, 1)) = 0
        _SipPoint ("Sip contact point", Vector) = (0, 0, 0, 0)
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
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Tint;
                float _Falling;
                float _Drain;
                float _SipRipple;
                float4 _SipPoint;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; float3 positionWS : TEXCOORD1; half fog : TEXCOORD2; };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.uv = input.uv;
                output.fog = ComputeFogFactor(output.positionCS.z);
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
                float3 view = normalize(GetWorldSpaceViewDir(input.positionWS));
                float3 normal = normalize(float3(sin(p.x * 1.8 + time) * .16, 1, cos(p.y * 2.1 - time) * .16));
                float fresnel = pow(1 - saturate(dot(view, normal)), 3);
                float shine = pow(saturate(dot(reflect(-normalize(float3(.43, .88, -.31)), normal), view)), 12);
                float rim = smoothstep(.43, .51, length(input.uv - .5));
                float distanceToSip = length(input.positionWS.xz - _SipPoint.xz);
                float ring = pow(saturate(sin(distanceToSip * 37 - time * 14)), 5)
                    * (1 - smoothstep(.16, 1.04, distanceToSip)) * _SipRipple * (1 - _Falling);
                float3 tint = lerp(_Tint.rgb, lerp(_Tint.rgb, float3(.89, .95, 1), .62), _Drain);
                float3 color = tint * (.64 + bands) + glint * float3(.45, .54, .61);
                color += (1 - _Falling) * (fresnel * .30 + shine * .42 + rim * glint * .29 + ring * .62) * float3(.78, .91, 1);
                return half4(MixFog(color, input.fog), 1);
            }
            ENDHLSL
        }
    }
}
