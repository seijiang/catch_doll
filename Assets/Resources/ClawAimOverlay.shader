Shader "CatchDoll/ClawAimOverlay"
{
    // 抓取落点/瞄准叠加线（LineRenderer 专用）：无光照、始终绘制在最上层（ZTest Always），
    // 让落点环/中心准星/竖直指引在俯瞰中不被娃娃堆、爪体或前景遮挡；只由顶点色（LineRenderer 颜色）决定颜色与透明度。
    // 不使用任何贴图/光照/阴影，不写深度；HUD（UGUI Screen Space Overlay）仍在它之上。
    Properties
    {
        _MainTex ("纹理(默认白)", 2D) = "white" {}
        _Tint ("整体色调", Color) = (1,1,1,1)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Overlay" "IgnoreProjector"="True" "DisableBatching"="True" }
        Pass
        {
            Name "ClawAimOverlay"
            Tags { "LightMode"="UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            ZTest Always
            Cull Off
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);

            CBUFFER_START(UnityPerMaterial)
            float4 _MainTex_ST;
            half4 _Tint;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
                half4 color : COLOR;
            };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                half4 color : COLOR;
            };

            Varyings vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.uv = TRANSFORM_TEX(input.uv, _MainTex);
                output.color = input.color;
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                half4 tex = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, input.uv);
                half4 vc = input.color * tex * _Tint;
                return half4(vc.rgb, saturate(vc.a));
            }
            ENDHLSL
        }
    }
    Fallback "Sprites/Default"
}
