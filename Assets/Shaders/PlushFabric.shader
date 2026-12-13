Shader "CatchDoll/PlushFabric"
{
    Properties
    {
        _BaseColor ("织物色调", Color) = (1,1,1,1)
        _FiberStrength ("绒面强度", Range(0,1)) = 0.3
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
        Pass
        {
            Name "织物光照"
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            CBUFFER_START(UnityPerMaterial)
            half4 _BaseColor;
            half _FiberStrength;
            CBUFFER_END
            struct Attributes { float4 positionOS: POSITION; float3 normalOS: NORMAL; half4 color: COLOR; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS: SV_POSITION; float3 positionWS: TEXCOORD0; half3 normalWS: TEXCOORD1; half4 color: COLOR; UNITY_VERTEX_INPUT_INSTANCE_ID UNITY_VERTEX_OUTPUT_STEREO };
            Varyings vert(Attributes input)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(input); UNITY_TRANSFER_INSTANCE_ID(input,o); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                VertexPositionInputs p = GetVertexPositionInputs(input.positionOS.xyz);
                o.positionCS = p.positionCS; o.positionWS = p.positionWS; o.normalWS = TransformObjectToWorldNormal(input.normalOS); o.color = input.color;
                return o;
            }
            half4 frag(Varyings i): SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                half3 normal = normalize(i.normalWS);
                Light main = GetMainLight(TransformWorldToShadowCoord(i.positionWS));
                half diffuse = saturate(dot(normal, main.direction));
                half3 ambient = max(SampleSH(normal), half3(0.17,0.18,0.20));
                half3 base = i.color.rgb * _BaseColor.rgb;
                half fiber = frac(sin(dot(floor(i.positionWS * 340), float3(12.9898,78.233,41.35))) * 43758.5453);
                base *= 1 + (fiber - 0.5) * _FiberStrength * 0.16;
                half rim = pow(1 - saturate(dot(normal, normalize(GetWorldSpaceViewDir(i.positionWS)))), 3);
                half3 lit = base * (ambient + main.color * diffuse * main.shadowAttenuation * 0.75) + base * rim * _FiberStrength * 0.16;
                return half4(lit, 1);
            }
            ENDHLSL
        }
        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }
            ZWrite On ZTest LEqual ColorMask 0
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct A { float4 p:POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
            float4 vert(A i):SV_POSITION { UNITY_SETUP_INSTANCE_ID(i); return TransformObjectToHClip(i.p.xyz); }
            half4 frag():SV_Target { return 0; }
            ENDHLSL
        }
    }
}
