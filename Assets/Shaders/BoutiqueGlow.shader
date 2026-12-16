Shader "CatchDoll/BoutiqueGlow"
{
    // 午夜玻璃珍品店·叠加发光（娃娃高形态光环、传送门光柱、光尘）。
    // 只做加法混合的 Unlit：不写深度、不投影、不接收光照，避免影响娃娃/场景的既有受光与物理。
    Properties
    {
        _Tint ("光色", Color) = (1,1,1,1)
        _Intensity ("强度", Range(0,4)) = 1
        _UseVertexColor ("使用顶点色(0关/1开)", Range(0,1)) = 0
        _UvFade ("纵向淡出(0关/1开)", Range(0,1)) = 0
        _UvFadePower ("淡出指数", Range(0.2,4)) = 1.4
        _BottomFade ("底部淡出", Range(0,1)) = 0.08
        _Flicker ("细微闪烁", Range(0,1)) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent" "IgnoreProjector"="True" }
        Pass
        {
            Name "BoutiqueGlow"
            Tags { "LightMode"="UniversalForward" }
            Blend SrcAlpha One
            ZWrite Off
            ZTest LEqual
            Cull Off
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"

            CBUFFER_START(UnityPerMaterial)
            half4 _Tint;
            half _Intensity;
            half _UseVertexColor;
            half _UvFade;
            half _UvFadePower;
            half _BottomFade;
            half _Flicker;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
                half4 color : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                half4 color : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.uv = input.uv;
                output.color = input.color;
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                half4 vc = lerp(half4(1.0, 1.0, 1.0, 1.0), input.color, _UseVertexColor);
                // 顶点色按 sRGB 十六进制写入（与 PlushFabric 一致），这里转线性；_Tint 由颜色属性转好线性。
                half3 rgb = SRGBToLinear(vc.rgb) * _Tint.rgb;
                half alpha = vc.a * _Tint.a;
                // 光柱：顶部渐隐，底部略收，避免硬边截断。
                half topFade = lerp(1.0, pow(saturate(1.0 - input.uv.y), _UvFadePower), _UvFade);
                half bottomFade = lerp(1.0, smoothstep(0.0, _BottomFade, input.uv.y), _UvFade);
                alpha *= topFade * bottomFade;
                half flicker = 1.0 + (frac(sin((_Time.y * 1.7 + input.uv.x * 3.7) * 12.9898) * 43758.5453) - 0.5) * _Flicker;
                rgb *= _Intensity * flicker;
                // Blend SrcAlpha One：输出 rgb*alpha 会二次乘 alpha，这里只输出 rgb 与 alpha。
                return half4(rgb, saturate(alpha));
            }
            ENDHLSL
        }
    }
    Fallback Off
}
