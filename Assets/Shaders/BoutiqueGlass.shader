Shader "CatchDoll/BoutiqueGlass"
{
    // 午夜玻璃珍品店·黄铜框玻璃：低透明度墨绿玻璃 + 掠射角反光 + 斜向暖色光带。
    // 不写深度、不投影；仅用于玻璃幕墙与顶棚、陈列罩的视觉，不参与任何碰撞或物理。
    Properties
    {
        _Tint ("玻璃底色", Color) = (0.07, 0.16, 0.14, 1)
        _Alpha ("中心不透明度", Range(0,1)) = 0.10
        _Fresnel ("边缘反光", Range(0,2)) = 0.55
        _FresnelAlpha ("边缘不透明度", Range(0,1)) = 0.30
        _Sheen ("反光色", Color) = (0.94, 0.86, 0.68, 1)
        _Streak ("斜向光带", Range(0,1)) = 0.35
        _Glow ("暖色泛光", Range(0,1)) = 0.18
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent" "IgnoreProjector"="True" }
        Pass
        {
            Name "BoutiqueGlass"
            Tags { "LightMode"="UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            ZTest LEqual
            Cull Back
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
            half4 _Tint;
            half _Alpha;
            half _Fresnel;
            half _FresnelAlpha;
            half4 _Sheen;
            half _Streak;
            half _Glow;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                VertexPositionInputs pos = GetVertexPositionInputs(input.positionOS.xyz);
                output.positionCS = pos.positionCS;
                output.positionWS = pos.positionWS;
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                half3 n = normalize(input.normalWS);
                half3 v = GetWorldSpaceNormalizeViewDir(input.positionWS);
                half fres = pow(1.0 - saturate(abs(dot(n, v))), 3.0);
                // 斜向光带：把世界坐标投到一条斜向坐标上，形成缓慢移动的玻璃反光条。
                float band = frac(input.positionWS.x * 0.045 + input.positionWS.y * 0.085 + input.positionWS.z * 0.03);
                half streak = smoothstep(0.70, 0.90, band) * (1.0 - smoothstep(0.90, 1.0, band));
                half3 col = _Tint.rgb * (0.85 + 0.35 * fres) + _Sheen.rgb * (fres * _Fresnel * 0.55 + streak * _Streak * 0.20 + _Glow * 0.16);
                half alpha = saturate(_Alpha + fres * _FresnelAlpha + streak * _Streak * 0.045);
                return half4(col, alpha * _Tint.a);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
