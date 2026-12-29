// 전투 바닥 스플랫 셰이더(Docs/설계/121번 §5). 칸 단위로 그림을 바꿔 끼우면 칸 경계가 직선으로 드러나서(설계 120 인게임 A4),
// 꼭짓점 판정(스플랫)을 하드웨어 쌍선형 보간으로 펴고 픽셀마다 재질을 섞는다. 섞는 순서 = 기획 119 §11.3 고정 순서(잔디 → 흙).
// 좌표는 전부 "맵 칸 좌표"(잘라내기 시작 칸을 더한 값) - 같은 맵을 다른 위치로 잘라 써도 같은 자리는 같은 모습이다.
// 오프셋·변형이 바뀌는 곳(육각 꼭짓점·흙 칸)에서 화면 미분이 튀면 밉맵 선이 생기므로 미분은 오프셋 전 좌표로 구해 SampleGrad로 넘긴다.
Shader "Game/BattleFloorSplat"
{
    Properties
    {
        [NoScaleOffset] _Splat ("Splat (R 얼룩, B 흙)", 2D) = "black" {}
        [NoScaleOffset] _GrassArr ("Grass", 2DArray) = "" {}
        [NoScaleOffset] _DirtArr ("Dirt", 2DArray) = "" {}
        [NoScaleOffset] _EdgeNoise ("Edge Noise (R 흙, G 얼룩)", 2D) = "gray" {}
        [NoScaleOffset] _MainTex ("Single Mode Texture", 2D) = "white" {}
        _MainTex_Rect ("Single Mode UV Rect (xy 최소, zw 크기)", Vector) = (0, 0, 1, 1)
        _BaseColor ("Single Mode Tint", Color) = (1, 1, 1, 1)
        _Origin ("Crop Origin (칸)", Vector) = (0, 0, 0, 0)
        _MapVerts ("Map Vertex Count", Float) = 46
        _Seed ("Map Seed", Float) = 0
        _Counts ("Variant Counts (잔디, 흙)", Vector) = (5, 3, 0, 0)
        _HexScale ("Hex Size (칸)", Float) = 0.6
        _HexSharp ("Hex Sharpness", Float) = 6
        _DirtAmp ("Dirt Edge Noise", Float) = 0.6
        _DirtWidth ("Dirt Edge Width (칸)", Float) = 0.01171875
        _DirtRim ("Dirt Rim Darkness", Float) = 0.25
        _NoiseRange ("Noise Range", Float) = 1
        _ToneDark ("Dark Tone (linear)", Vector) = (1, 1, 1, 1)
        _ToneLight ("Light Tone (linear)", Vector) = (1, 1, 1, 1)
        _ToneCut ("Tone Cuts (어두운 쪽, 밝은 쪽, 윤곽 흔들기)", Vector) = (-1, 2, 0, 0)
        _GrassBrightness ("Grass Brightness (linear)", Float) = 1
        [NoScaleOffset] _TrailMap ("Trail (B = 눌린 세기)", 2D) = "black" {}
        _Trail ("Trail (1 / 한 변 칸 수, 풀 전용, 풀 전용, 어두워지는 정도)", Vector) = (0, 0, 0, 0)
        [NoScaleOffset] _CloudMap ("Cloud Rank", 2D) = "white" {}
        _Cloud ("Cloud (칸당 uv, 어둡기, 어두움 문턱, 중간 문턱)", Vector) = (0, 0, 0, 0)
        _CloudOffset ("Cloud Offset (uv)", Vector) = (0, 0, 0, 0)
        _CloudAxis ("Cloud Axes (x축 xy, y축 zw)", Vector) = (1, 0, 0, 1)
        _TrailEdge ("Trail Edge Width", Float) = 0.15
        [Toggle(_FLOOR_SINGLE)] _FloorSingle ("Single Texture Mode", Float) = 0
    }

    SubShader
    {
        // 2D Renderer는 스프라이트와 같은 투명 정렬 단계에서 sortingOrder로 그린다 - 바닥(−30000)이 유닛보다 항상 먼저.
        Tags { "RenderType" = "Opaque" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" }
        Cull Off
        ZWrite Off
        Blend Off

        Pass
        {
            Tags { "LightMode" = "Universal2D" }

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.5
            #pragma shader_feature_local _FLOOR_SINGLE
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "BattleFloorCommon.hlsl"

            TEXTURE2D(_Splat); SAMPLER(sampler_Splat);
            TEXTURE2D_ARRAY(_GrassArr); SAMPLER(sampler_GrassArr);
            TEXTURE2D_ARRAY(_DirtArr); SAMPLER(sampler_DirtArr);
            TEXTURE2D(_EdgeNoise); SAMPLER(sampler_EdgeNoise);
            TEXTURE2D(_TrailMap); SAMPLER(sampler_TrailMap);
            TEXTURE2D(_CloudMap); SAMPLER(sampler_CloudMap);
            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_Rect;
                float4 _BaseColor;
                float4 _Origin;
                float _MapVerts;
                float _Seed;
                float4 _Counts;
                float _HexScale;
                float _HexSharp;
                float _DirtAmp;
                float _DirtWidth;
                float _DirtRim;
                float _NoiseRange;
                float4 _ToneDark;
                float4 _ToneLight;
                float4 _ToneCut;
                float _GrassBrightness;
                float4 _Trail;
                float _TrailEdge;
                float4 _Cloud;
                float4 _CloudOffset;
                float4 _CloudAxis;
                float _FloorSingle;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 cell : TEXCOORD0; };

            Varyings Vert(Attributes input)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                o.cell = input.uv + _Origin.xy; // 메시 UV = 잘라낸 범위 칸 좌표(0 ~ n)
                return o;
            }

            uint Salt(uint material) { return (uint)_Seed * 16u + material * 3u; }

            // 육각(기울인 삼각 격자) 무작위 샘플링 - 꼭짓점 3개마다 무작위 오프셋·변형으로 읽어 무게중심 가중치^날카로움으로 섞는다. 회전 없음(잎 방향 유지).
            #define HEX_SAMPLE(arr, count, cell, dx, dy, salt, result) \
            { \
                float2 p = (cell) / _HexScale; \
                float2 sk = float2(p.x - 0.57735027 * p.y, 1.15470054 * p.y); \
                float2 b = floor(sk); float2 f = sk - b; float z = 1.0 - f.x - f.y; \
                int2 v0, v1, v2; float3 w; \
                if (z > 0) { v0 = (int2)b; v1 = (int2)b + int2(0, 1); v2 = (int2)b + int2(1, 0); w = float3(z, f.y, f.x); } \
                else { v0 = (int2)b + int2(1, 1); v1 = (int2)b + int2(1, 0); v2 = (int2)b + int2(0, 1); w = float3(-z, 1.0 - f.y, 1.0 - f.x); } \
                w = pow(max(w, 1e-5), _HexSharp); w /= (w.x + w.y + w.z); \
                int2 vs[3] = { v0, v1, v2 }; \
                result = 0; \
                [unroll] for (int k = 0; k < 3; k++) \
                { \
                    float2 off = float2(Hash(vs[k], salt), Hash(vs[k], salt + 1u)); \
                    float idx = min(floor(Hash(vs[k], salt + 2u) * (count)), (count) - 1.0); \
                    result += SAMPLE_TEXTURE2D_ARRAY_GRAD(arr, sampler##arr, (cell) + off, idx, dx, dy).rgb * w[k]; \
                } \
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float2 cell = i.cell;
                float2 dx = ddx(cell);
                float2 dy = ddy(cell);

                // 구름 그늘은 흙까지 덮는다. 경계는 화면 1픽셀 폭으로만 잇는다.
                float cloud = SAMPLE_TEXTURE2D_LOD(_CloudMap, sampler_CloudMap, CloudUv(cell - _Origin.xy, _Cloud.x, _CloudAxis, _CloudOffset.xy), 0).r;
                float lit = 1.0 - CloudShade(cloud, _Cloud.zw, max(fwidth(cloud), 1e-5)) * _Cloud.y;

            #if defined(_FLOOR_SINGLE)
                float2 uv = _MainTex_Rect.xy + frac(cell) * _MainTex_Rect.zw;
                float3 single = SAMPLE_TEXTURE2D_GRAD(_MainTex, sampler_MainTex, uv, dx * _MainTex_Rect.zw, dy * _MainTex_Rect.zw).rgb;
                return half4(single * _BaseColor.rgb * lit, 1);
            #else
                float4 splat = SAMPLE_TEXTURE2D_LOD(_Splat, sampler_Splat, (cell + 0.5) / _MapVerts, 0);
                float2 noise = (SAMPLE_TEXTURE2D_GRAD(_EdgeNoise, sampler_EdgeNoise, cell, dx, dy).rg - 0.5) * 2.0 * _NoiseRange;

                float3 col;
                HEX_SAMPLE(_GrassArr, _Counts.x, cell, dx, dy, Salt(0u), col);
                // 풀과 같은 식으로 얼룩 색을 정한다. 경계는 화면 1픽셀 폭으로만 잇는다 - 계단 현상 방지.
                float patch = PatchValue(splat.r, noise.g, _ToneCut.z);
                col *= PatchTone(patch, _ToneDark.rgb, _ToneLight.rgb, _ToneCut.xy, max(fwidth(patch), 1e-5)) * _GrassBrightness;
                // 풀이 누우면 드러나는 바닥도 풀과 같은 식으로 어둡게 한다 - 바닥색이 풀과 같아 풀만 바꾸면 눌린 자리가 안 보인다. 흙은 아래에서 덮으므로 그대로다.
                float strength = SAMPLE_TEXTURE2D_LOD(_TrailMap, sampler_TrailMap, (cell - _Origin.xy) * _Trail.x, 0).b;
                col *= 1.0 - PressMark(strength, noise.g, _TrailEdge) * _Trail.w;

                // 흙: 또렷한 곡선 + 경계 안쪽 어두운 테두리. 균열 구조를 지키려고 일반 반복, 변형은 칸 해시(흙 3종은 가장자리가 같아 이음매 없음).
                float sd = DirtSigned(splat.b, noise.r, _DirtAmp);
                float aDirt = saturate(sd / _DirtWidth + 0.5);
                [branch] if (_Counts.y > 0.5 && aDirt > 0.001)
                {
                    float idx = min(floor(Hash((int2)floor(cell), Salt(3u)) * _Counts.y), _Counts.y - 1.0);
                    float3 dirt = SAMPLE_TEXTURE2D_ARRAY_GRAD(_DirtArr, sampler_DirtArr, cell, idx, dx, dy).rgb;
                    float rimWidth = _DirtWidth * 1.5;
                    float rim = saturate(1.0 - abs(sd - rimWidth) / rimWidth);
                    col = lerp(col, dirt * (1.0 - _DirtRim * rim), aDirt);
                }
                return half4(col * lit, 1);
            #endif
            }
            ENDHLSL
        }
    }
}
