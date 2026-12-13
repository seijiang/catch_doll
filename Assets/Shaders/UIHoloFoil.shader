Shader "CatchDoll/UIHoloFoil"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        _RarityColor ("Foil Color", Color) = (0.83,0.72,0.51,1)
        _HoloIntensity ("Foil Strength", Range(0,2)) = 0.35
        _ShimmerSpeed ("Sweep Speed", Range(0,5)) = 0.32
        _Tilt ("Pointer Tilt", Vector) = (0,0,0,0)
        _StencilComp ("Stencil Comparison", Float) = 8
        _Stencil ("Stencil ID", Float) = 0
        _StencilOp ("Stencil Operation", Float) = 0
        _StencilWriteMask ("Stencil Write Mask", Float) = 255
        _StencilReadMask ("Stencil Read Mask", Float) = 255
        _ColorMask ("Color Mask", Float) = 15
        [Toggle(UNITY_UI_ALPHACLIP)] _UseUIAlphaClip ("Use Alpha Clip", Float) = 0
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "IgnoreProjector"="True" "RenderType"="Transparent" "PreviewType"="Plane" "CanUseSpriteAtlas"="True" }
        Stencil { Ref [_Stencil] Comp [_StencilComp] Pass [_StencilOp] ReadMask [_StencilReadMask] WriteMask [_StencilWriteMask] }
        Cull Off
        Lighting Off
        ZWrite Off
        ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha
        ColorMask [_ColorMask]
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_local _ UNITY_UI_CLIP_RECT
            #pragma multi_compile_local _ UNITY_UI_ALPHACLIP
            #include "UnityCG.cginc"
            #include "UnityUI.cginc"
            struct appdata_t { float4 vertex : POSITION; float4 color : COLOR; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct v2f { float4 vertex : SV_POSITION; fixed4 color : COLOR; float2 uv : TEXCOORD0; float4 localPosition : TEXCOORD1; UNITY_VERTEX_OUTPUT_STEREO };
            sampler2D _MainTex;
            fixed4 _Color, _RarityColor, _TextureSampleAdd;
            float _HoloIntensity, _ShimmerSpeed;
            float4 _Tilt, _ClipRect;
            v2f vert(appdata_t v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.localPosition = v.vertex;
                o.vertex = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                o.color = v.color * _Color;
                return o;
            }
            fixed4 frag(v2f i) : SV_Target
            {
                float2 uv = i.uv;
                float phase = frac(_Time.y * _ShimmerSpeed * 0.13 + _Tilt.x * 0.09 - _Tilt.y * 0.06);
                float sweep = pow(saturate(1 - abs(uv.x * 0.65 + uv.y * 0.35 - phase * 1.8 + 0.4) * 9), 3);
                float rim = 1 - smoothstep(0.005, 0.027, min(min(uv.x, 1 - uv.x), min(uv.y, 1 - uv.y)));
                float engraving = pow(saturate(cos((uv.x * 0.8 + uv.y) * 140)), 18) * 0.025;
                fixed4 sprite = tex2D(_MainTex, uv) + _TextureSampleAdd;
                fixed4 c;
                c.rgb = lerp(_RarityColor.rgb, float3(1,0.97,0.89), sweep * 0.65) * i.color.rgb;
                // 只有扫光与压纹产生透明度，禁止整张白色覆盖图窗。
                c.a = sprite.a * i.color.a * saturate((sweep * 0.6 + rim * 0.35 + engraving) * _HoloIntensity);
                #ifdef UNITY_UI_CLIP_RECT
                c.a *= UnityGet2DClipping(i.localPosition.xy, _ClipRect);
                #endif
                #ifdef UNITY_UI_ALPHACLIP
                clip(c.a - 0.001);
                #endif
                return c;
            }
            ENDCG
        }
    }
}
