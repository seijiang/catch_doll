Shader "CatchDoll/PlushFabric"
{
    // 附加灯循环按 URP 14 Forward 路径编写（当前 HighFidelity/Balanced/Performant 渲染器均为 m_RenderingMode=0）。
    // 如要切到 Forward+，需补 _FORWARD_PLUS 变体并构造 InputData；BuildDelivery 会在渲染器非 Forward 时拒绝构建。
    Properties
    {
        _BaseColor ("织物色调", Color) = (1,1,1,1)
        _FiberStrength ("绒面强度", Range(0,1)) = 0.3
        _FuzzStrength ("绒边强度", Range(0,2)) = 1
        _SheenStrength ("微高光强度", Range(0,1)) = 0.4
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
        Pass
        {
            Name "PlushForward"
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            // URP 14 Forward 关键词组合：主光阴影（含级联）、附加灯逐像素/逐顶点、附加灯阴影、软阴影、雾。
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fragment _ _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
            half4 _BaseColor;
            half _FiberStrength;
            half _FuzzStrength;
            half _SheenStrength;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                half4 color : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half3 normalWS : TEXCOORD1;
                half3 vertexLight : TEXCOORD2;
                half4 color : COLOR;
                half fogFactor : TEXCOORD3;
                float3 local : TEXCOORD4;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                VertexPositionInputs positionInputs = GetVertexPositionInputs(input.positionOS.xyz);
                output.positionCS = positionInputs.positionCS;
                output.positionWS = positionInputs.positionWS;
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.color = input.color;
                output.local = input.positionOS.xyz;
                // 非重要附加灯（Per Vertex 模式）在顶点阶段算好；逐像素模式下为空。
                #if defined(_ADDITIONAL_LIGHTS_VERTEX)
                    output.vertexLight = VertexLighting(positionInputs.positionWS, output.normalWS);
                #else
                    output.vertexLight = half3(0.0, 0.0, 0.0);
                #endif
                output.fogFactor = ComputeFogFactor(positionInputs.positionCS.z);
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                half3 normalWS = normalize(input.normalWS);
                half3 viewDirWS = GetWorldSpaceNormalizeViewDir(input.positionWS);

                // 顶点色按 sRGB 十六进制写入（见 PlushMeshFactory），线性管线下在这里转线性；_BaseColor 由 Unity 按颜色属性转换。
                half3 albedo = SRGBToLinear(input.color.rgb) * _BaseColor.rgb;

                // 主光：轻微包裹漫反射，明暗交界更柔和、像短绒；主光阴影沿用 URP 软阴影。
                float4 shadowCoord = TransformWorldToShadowCoord(input.positionWS);
                Light mainLight = GetMainLight(shadowCoord);
                half mainNdotL = dot(normalWS, mainLight.direction);
                half mainWrap = saturate((mainNdotL + 0.18) / 1.18);
                half3 directLight = mainLight.color * (mainWrap * mainLight.shadowAttenuation);

                // 附加灯：粉/青霓虹点光与冷色补光（URP 14：_ADDITIONAL_LIGHTS 逐像素遍历 + 附加灯阴影）。
                half3 additionalSheen = half3(0.0, 0.0, 0.0);
                #if defined(_ADDITIONAL_LIGHTS)
                    uint pixelLightCount = GetAdditionalLightsCount();
                    half4 shadowMask = half4(1.0, 1.0, 1.0, 1.0);
                    LIGHT_LOOP_BEGIN(pixelLightCount)
                        Light addLight = GetAdditionalLight(lightIndex, input.positionWS, shadowMask);
                        half addNdotL = dot(normalWS, addLight.direction);
                        half addWrap = saturate((addNdotL + 0.18) / 1.18);
                        half addAttenuation = addLight.distanceAttenuation * addLight.shadowAttenuation;
                        directLight += addLight.color * (addWrap * addAttenuation);
                        half3 addHalfDir = normalize(addLight.direction + viewDirWS);
                        half addSheen = pow(saturate(dot(normalWS, addHalfDir)), 14.0) * 0.10 * addAttenuation;
                        additionalSheen += addLight.color * addSheen;
                    LIGHT_LOOP_END
                #endif
                directLight += input.vertexLight;

                // 环境：场景三色环境光打底，再用很低的靛紫底光兜底，保证暗面仍保有颜色而不是死黑或灰白。
                half3 ambient = max(SampleSH(normalWS), half3(0.285, 0.30, 0.355));
                half3 color = albedo * (ambient + directLight * .86);

                // 短绒跟随娃娃旋转，像素足迹大于绒束时逐渐消隐，远景不闪烁。
                float3 p = input.local;
                float3 footprint = fwidth(p);
                float pixelSize = max(footprint.x, max(footprint.y, footprint.z));
                float3 grain = frac(floor(p * float3(106, 68, 103)) * float3(.1031, .1030, .0973));
                grain += dot(grain, grain.yzx + 33.33);
                half fiber = frac((grain.x + grain.y) * grain.z) - .5;
                half fade = 1 - smoothstep(.004, .022, pixelSize);
                color *= 1 + fiber * _FiberStrength * .96 * fade;

                // 在后脑和后背压一道带短针脚的中缝，保持正脸干净。
                float seam = abs(p.x);
                half stitch = smoothstep(.30, .44, abs(frac(p.y * 20) - .5));
                half back = smoothstep(.22, .33, p.z) * (1 - smoothstep(.008, .033, pixelSize));
                color *= 1 - back * (1 - smoothstep(.001, .013, seam)) * (.21 + stitch * .32);

                // 柔和菲涅尔绒边：掠射角处把布面自身颜色与受光色轻轻托起，让娃娃在深色夜景里有毛茸茸的轮廓光。
                half rim = 1.0 - saturate(dot(normalWS, viewDirWS));
                half3 fuzz = (albedo * .63 + .37) * (ambient + directLight * .44 + .18);
                color += fuzz * (rim * rim * _FiberStrength * _FuzzStrength * 1.65);

                // 微高光：宽而弱，带一点底色，避免高光变成塑料镜面。
                half3 halfDir = normalize(mainLight.direction + viewDirWS);
                half sheen = pow(saturate(dot(normalWS, halfDir)), 16.0) * mainLight.shadowAttenuation * _SheenStrength * 0.16;
                color += (mainLight.color * sheen + additionalSheen) * lerp(half3(1.0, 1.0, 1.0), albedo, .68);
                color *= input.color.a;

                color = MixFog(color, input.fogFactor);
                return half4(color, 1.0);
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
