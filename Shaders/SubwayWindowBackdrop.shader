// 창밖 영상 판 전용 (10/25)
//  · '빈 배경 채우기' 방식: 다른 물체(객차·승강장)가 하나도 그려지지 않은 픽셀에만 그려짐 → 승강장이 멀리 있어도 항상 영상보다 앞에 보이고,
//    출발·도착 때 승강장이 없는 부분은 빈 배경 대신 영상이 보임 (판을 숨겼다 보였다 할 필요 없음)
//  · 판 양끝(가운데 영상 바깥): 같은 영상을 이어 붙이지 않고 가장자리 화면을 가로로 번지게 늘림 + 살짝 어둡게 → 이음매 없이 '속도감 있는 흐림'처럼 보임
Shader "Subway/WindowBackdrop"
{
    Properties
    {
        _BaseMap ("Video (RenderTexture)", 2D) = "black" {}
        _BaseColor ("Tint", Color) = (1,1,1,1)
        [Toggle] _EdgeRepeat ("양끝을 이어 붙이기(끄면 번짐)", Float) = 0
        _EdgeBlur ("양끝 번짐 폭", Range(0, 0.3)) = 0.12
        _EdgeDark ("양끝 어둡게", Range(0, 1)) = 0.45
        _EdgeFade ("어두워지는 거리(영상 폭 배수)", Range(0.1, 4)) = 1.5
        _BottomDark ("아래쪽 연장부 어둡게 (문 앞에서 내려다볼 때)", Range(0, 1)) = 0.6
        _TopDark ("위쪽 연장부 어둡게", Range(0, 1)) = 0.2
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Transparent-499" "IgnoreProjector"="True" }
        Pass
        {
            Name "Backdrop"
            Tags { "LightMode"="SRPDefaultUnlit" }
            ZWrite Off
            ZTest LEqual
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4 _BaseColor;
                half _EdgeRepeat, _EdgeBlur, _EdgeDark, _EdgeFade, _BottomDark, _TopDark;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID UNITY_VERTEX_OUTPUT_STEREO };

            Varyings vert(Attributes v)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_TRANSFER_INSTANCE_ID(v, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                // 깊이를 맨 뒤(먼 평면)로 → 아무것도 없는 픽셀에서만 깊이 검사를 통과
                #if UNITY_REVERSED_Z
                    o.positionCS.z = 0.0;
                #else
                    o.positionCS.z = o.positionCS.w;
                #endif
                o.uv = v.uv * _BaseMap_ST.xy + _BaseMap_ST.zw;
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float u = i.uv.x;
                float vRaw = i.uv.y;
                // 위아래 연장부: 영상 맨 아래/맨 위 줄을 늘려 씀 (세로로 번지게) + 어둡게
                float vOut = vRaw < 0.0 ? -vRaw : max(vRaw - 1.0, 0.0);
                float v = saturate(vRaw);
                if (vOut > 0.0) v = vRaw < 0.0 ? 0.002 + min(vOut, 1.0) * 0.06 : 0.998 - min(vOut, 1.0) * 0.06;
                half3 c;
                if (_EdgeRepeat > 0.5 || (u >= 0.0 && u <= 1.0))
                {
                    c = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, float2(frac(u), v)).rgb;
                }
                else
                {
                    float dOut = u < 0.0 ? -u : u - 1.0;                 // 가운데 영상에서 얼마나 벗어났는지 (영상 폭 단위)
                    float edge = u < 0.0 ? 0.0 : 1.0;
                    float inward = u < 0.0 ? 1.0 : -1.0;
                    float spread = _EdgeBlur * saturate(dOut * 2.0);       // 멀어질수록 더 넓게 번짐
                    half3 acc = 0;
                    [unroll] for (int k = 0; k < 6; k++)
                        acc += SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, float2(edge + inward * (0.002 + spread * k / 5.0), v)).rgb;
                    c = acc / 6.0;
                    c *= lerp(1.0, 1.0 - _EdgeDark, saturate(dOut / max(_EdgeFade, 0.01)));
                }
                if (vOut > 0.0) c *= lerp(1.0, 1.0 - (vRaw < 0.0 ? _BottomDark : _TopDark), saturate(vOut * 2.0));
                return half4(c * _BaseColor.rgb, 1);
            }
            ENDHLSL
        }
    }
}
