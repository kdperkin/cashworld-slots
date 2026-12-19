// CashWorld: Galaxy Raid - effect sprites rendered from the Meshy effect models (laser bolt, cash blast, bursts...).
// Drawn on top of the characters, with a brightness boost so they pop (and catch the bloom).
Shader "CashWorld/FxSprite"
{
    Properties
    {
        _MainTex ("Effect", 2D) = "white" {}
        _Tint ("Tint (alpha = fade)", Color) = (1, 1, 1, 1)
        _Bright ("Brightness", Float) = 1.25
        _TintAmount ("Tint amount", Range(0, 1)) = 0
    }
    SubShader
    {
        Tags { "Queue"="Transparent+100" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" "IgnoreProjector"="True" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        ZTest Always
        Cull Off

        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST;
                half4 _Tint;
                half _Bright, _TintAmount;
            CBUFFER_END

            struct A { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct V { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };

            V vert(A a) { V o; o.positionCS = TransformObjectToHClip(a.positionOS.xyz); o.uv = a.uv; return o; }

            half4 frag(V i) : SV_Target
            {
                half4 c = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv);
                half3 rgb = lerp(c.rgb, c.rgb * _Tint.rgb * 1.4, _TintAmount);
                // brighter where the art is already bright: glowing cores, coins, sparks
                half lum = dot(c.rgb, half3(0.3, 0.55, 0.15));
                rgb *= _Bright * (1.0 + smoothstep(0.55, 1.0, lum) * 0.8);
                return half4(rgb, c.a * _Tint.a);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
