// 지하철 객차용 — UV 없이 표면 위치로 질감을 입히는 트라이플래너 셰이더 (10/25)
// URP Lit과 같은 이름의 속성(_BaseColor, _Metallic, _Smoothness, _EmissionColor)을 써서 셰이더만 바꿔도 기존 색·광택이 유지됨.
// 얼룩(Map 07)으로 색을 살짝 어둡게, 긁힘(Map 05)으로 광택을 깎고, 바닥 등은 상세 텍스처(Metro Floor)를 입힘.
// 긁힘 크기를 가로·세로 다르게 주면(가로 작게, 세로 크게) 스테인리스 '헤어라인' 결처럼 보임.
// 오브젝트 기준 좌표라 문이 움직여도 질감이 문에 붙어서 같이 움직임.
Shader "Subway/TriplanarGrime"
{
    Properties
    {
        _BaseColor ("Base Color", Color) = (1,1,1,1)
        _BaseMap ("Base Map (호환용, 사용 안 함)", 2D) = "white" {}
        _Metallic ("Metallic", Range(0,1)) = 0
        _Smoothness ("Smoothness", Range(0,1)) = 0.5
        [HDR] _EmissionColor ("Emission", Color) = (0,0,0,1)

        [Header(Dirt Map 07)]
        _GrimeTex ("얼룩 텍스처", 2D) = "black" {}
        _GrimeScale ("얼룩 크기 (m)", Float) = 1.5
        _GrimeStrength ("얼룩 진하기", Range(0,1)) = 0.25

        [Header(Scratches Map 05)]
        _ScratchTex ("긁힘 텍스처", 2D) = "black" {}
        _ScratchSize ("긁힘 크기 (가로 m, 세로 m)", Vector) = (0.6, 0.6, 0, 0)
        _ScratchAlbedo ("긁힘 밝기", Range(0,1)) = 0.1
        _ScratchSmooth ("긁힘이 광택을 깎는 정도", Range(0,1)) = 0.3
        _ScratchBoost ("긁힘 대비 (텍스처가 어두워서 키움)", Range(1,6)) = 2.5

        [Header(Brushed stainless procedural)]
        _BrushStrength ("헤어라인 결 세기 (스테인리스)", Range(0,1)) = 0
        _BrushDensity ("헤어라인 결 촘촘함 (1m당 줄 수)", Range(20,600)) = 220

        [Header(Detail floor etc)]
        _DetailTex ("상세 텍스처 (바닥 등)", 2D) = "white" {}
        _DetailScale ("상세 크기 (m)", Float) = 1
        _DetailStrength ("상세 세기", Range(0,1)) = 0

        _TriBlend ("면 경계 선명도", Range(1,16)) = 6
    }

    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" }

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode"="UniversalForward" }

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BLENDING
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BOX_PROJECTION
            #pragma multi_compile _ _FORWARD_PLUS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fog
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_GrimeTex);   SAMPLER(sampler_GrimeTex);
            TEXTURE2D(_ScratchTex); SAMPLER(sampler_ScratchTex);
            TEXTURE2D(_DetailTex);  SAMPLER(sampler_DetailTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseColor;
                float4 _BaseMap_ST;
                half _Metallic;
                half _Smoothness;
                half4 _EmissionColor;
                float4 _GrimeTex_ST;
                float _GrimeScale;
                half _GrimeStrength;
                float4 _ScratchTex_ST;
                float4 _ScratchSize;
                half _ScratchAlbedo;
                half _ScratchSmooth;
                half _ScratchBoost;
                half _BrushStrength;
                float _BrushDensity;
                float4 _DetailTex_ST;
                float _DetailScale;
                half _DetailStrength;
                half _TriBlend;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS   : TEXCOORD1;
                float3 posObj     : TEXCOORD2;   // 오브젝트 기준 위치 (m)
                float3 normalOS   : TEXCOORD3;
                float  fogFactor  : TEXCOORD4;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings vert(Attributes v)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_TRANSFER_INSTANCE_ID(v, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                VertexPositionInputs p = GetVertexPositionInputs(v.positionOS.xyz);
                o.positionCS = p.positionCS;
                o.positionWS = p.positionWS;
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                float4x4 m = GetObjectToWorldMatrix();
                float3 scale = float3(length(m._m00_m10_m20), length(m._m01_m11_m21), length(m._m02_m12_m22));
                o.posObj = v.positionOS.xyz * scale;      // 오브젝트 크기 단위를 m로 맞춤
                o.normalOS = v.normalOS;
                o.fogFactor = ComputeFogFactor(p.positionCS.z);
                return o;
            }

            // 세 방향 투영을 면 방향(법선)에 따라 섞음. size = (가로, 세로) m
            half4 Tri(TEXTURE2D_PARAM(tex, samp), float3 p, float3 w, float2 size)
            {
                float2 s = max(size, 0.001);
            #if defined(SHADER_API_MOBILE)
                // 퀘스트(모바일): 면이 가장 많이 향한 한 방향만 투영 → 텍스처 읽기 3번 → 1번 (10/27: 바닥을 내려다볼 때 프레임 저하)
                float2 uv = (w.y >= w.x && w.y >= w.z) ? float2(p.x / s.x, p.z / s.x)
                          : (w.x >= w.z ? float2(p.z / s.x, p.y / s.y) : float2(p.x / s.x, p.y / s.y));
                return SAMPLE_TEXTURE2D(tex, samp, uv);
            #endif
                half4 x = SAMPLE_TEXTURE2D(tex, samp, float2(p.z / s.x, p.y / s.y));
                half4 y = SAMPLE_TEXTURE2D(tex, samp, float2(p.x / s.x, p.z / s.x));
                half4 z = SAMPLE_TEXTURE2D(tex, samp, float2(p.x / s.x, p.y / s.y));
                return x * w.x + y * w.y + z * w.z;
            }

            float Hash1(float n) { return frac(sin(n * 127.1) * 43758.5453); }
            // 1차원 값 노이즈 — 세로로 길게 이어지는 가는 결
            float Lines(float x)
            {
                float i0 = floor(x); float f = frac(x);
                float a = Hash1(i0), b = Hash1(i0 + 1.0);
                return lerp(a, b, f * f * (3.0 - 2.0 * f));
            }
            // 헤어라인: 가로 방향 좌표로만 변하는 무늬(=세로 결). 멀리서 깜빡이지 않게 화면상 촘촘해지면 흐리게
            float Brushed(float3 p, float3 w)
            {
                float d = _BrushDensity;
                float hx = p.z, hz = p.x;                    // X를 보는 면은 z, Z를 보는 면은 x 방향으로 결이 바뀜
                float vary = Lines(p.y * 1.7 + 13.0) * 0.5;  // 세로로도 아주 천천히 변화
                float bx = Lines(hx * d + vary * 3.0) * 0.6 + Lines(hx * d * 2.7) * 0.4;
                float bz = Lines(hz * d + vary * 3.0) * 0.6 + Lines(hz * d * 2.7) * 0.4;
                float fx = saturate(1.0 - fwidth(hx * d) * 0.7);
                float fz = saturate(1.0 - fwidth(hz * d) * 0.7);
                float b = (bx - 0.5) * fx * (w.x + w.y * 0.0) + (bz - 0.5) * fz * (w.z + w.y);
                return b;                                   // -0.5 ~ 0.5
            }

            half4 frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);

                float3 w = pow(abs(normalize(i.normalOS)), _TriBlend);
                w /= max(w.x + w.y + w.z, 1e-4);

                half dirt = Tri(TEXTURE2D_ARGS(_GrimeTex, sampler_GrimeTex), i.posObj, w, _GrimeScale.xx).r;
                half scr  = saturate(Tri(TEXTURE2D_ARGS(_ScratchTex, sampler_ScratchTex), i.posObj, w, _ScratchSize.xy).r * _ScratchBoost);
                half3 det = Tri(TEXTURE2D_ARGS(_DetailTex, sampler_DetailTex), i.posObj, w, _DetailScale.xx).rgb;

                half3 albedo = _BaseColor.rgb * lerp(half3(1,1,1), det, _DetailStrength);
                albedo *= 1.0h - _GrimeStrength * dirt;
                albedo = saturate(albedo + scr * _ScratchAlbedo * 0.5h);
                half smooth = _Smoothness * (1.0h - _ScratchSmooth * scr) * (1.0h - 0.5h * _GrimeStrength * dirt);
                if (_BrushStrength > 0.001h)
                {
                    half br = (half)Brushed(i.posObj, w);
                    albedo = saturate(albedo * (1.0h + br * 0.6h * _BrushStrength));
                    smooth = saturate(smooth * (1.0h - (br + 0.5h) * 0.35h * _BrushStrength));
                }

                SurfaceData s = (SurfaceData)0;
                s.albedo = albedo;
                s.metallic = _Metallic;
                s.specular = half3(0,0,0);
                s.smoothness = smooth;
                s.occlusion = 1.0h;
                s.emission = _EmissionColor.rgb;
                s.alpha = 1.0h;
                s.normalTS = half3(0,0,1);

                InputData d = (InputData)0;
                d.positionWS = i.positionWS;
                d.positionCS = i.positionCS;
                d.normalWS = normalize(i.normalWS);
                d.viewDirectionWS = GetWorldSpaceNormalizeViewDir(i.positionWS);
                d.shadowCoord = TransformWorldToShadowCoord(i.positionWS);
                d.fogCoord = i.fogFactor;
                d.bakedGI = SampleSH(d.normalWS);
                d.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.positionCS);
                d.shadowMask = half4(1,1,1,1);

                half4 c = UniversalFragmentPBR(d, s);
                c.rgb = MixFog(c.rgb, d.fogCoord);
                c.a = 1;
                return c;
            }
            ENDHLSL
        }

        UsePass "Universal Render Pipeline/Lit/SHADOWCASTER"
        UsePass "Universal Render Pipeline/Lit/DEPTHONLY"
        UsePass "Universal Render Pipeline/Lit/DEPTHNORMALS"
    }
    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
