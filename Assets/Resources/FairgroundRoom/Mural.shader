Shader "CatchDoll/FairgroundMural"
{
    Properties { _BaseMap("窗景", 2D) = "white" {} _Gain("透光量", Range(0,1)) = 0.82 }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);
            CBUFFER_START(UnityPerMaterial)
                half _Gain;
            CBUFFER_END
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };
            Varyings Vert(float3 positionOS : POSITION, float2 uv : TEXCOORD0)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(positionOS);
                o.uv = uv;
                return o;
            }
            half4 Frag(Varyings i) : SV_Target
            {
                half3 rgb = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).rgb;
                half side = smoothstep(0, .17, min(i.uv.x, 1-i.uv.x));
                half top = smoothstep(.03, .93, i.uv.y);
                half3 tint = lerp(rgb, half3(.50,.79,.95), .16);
                return half4(tint * (_Gain * (.70 + .11 * side + .19 * top)),1);
            }
            ENDHLSL
        }
    }
}
