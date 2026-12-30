// 전투 바닥에 서 있는 풀(Docs/설계/165번 §4). 메시는 모서리와 포기 번호만 담고, 위치·크기·그림은 맵 칸 좌표 + 시드로 여기서 정한다 -
// 전투마다 포기 데이터를 만들지 않고, 같은 맵의 같은 자리는 항상 같은 모습이 된다. 줄 번호는 오브젝트 높이에서 구한다(줄마다 재질 값을 주면 묶음이 깨진다).
Shader "Game/BattleGrass"
{
    Properties
    {
        [NoScaleOffset] _ClumpArr ("Clumps", 2DArray) = "" {}
        [NoScaleOffset] _Splat ("Splat (R 얼룩, B 흙)", 2D) = "black" {}
        [NoScaleOffset] _EdgeNoise ("Edge Noise (R 흙, G 얼룩, B 바람)", 2D) = "gray" {}
        _KindCount ("Layers (일반, 넓은 잎·키 큰 풀, 꽃)", Vector) = (4, 2, 5, 0)
        _KindRatio ("Ratio (넓은 잎·키 큰 풀, 꽃)", Vector) = (0.02, 0.01, 0, 0)
        _PointHeightRange ("Point Height Min, Max (m)", Vector) = (0.22, 0.3, 0, 0)
        _ClumpAspect ("Clump Width / Height", Float) = 2
        _ClumpTop ("Clump Top Width Ratio", Range(0.1, 1)) = 0.6
        _Grid ("칸당 포기 수, 칸당 줄 수, 칸 크기(m)", Vector) = (5, 16, 2, 0)
        _HeightRange ("Height Min, Max (m)", Vector) = (0.12, 0.2, 0, 0)
        _Jitter ("Jitter X, Y (m)", Vector) = (0.2, 0.0625, 0, 0)
        _FloorMin ("Floor Min (world)", Vector) = (0, 0, 0, 0)
        _Origin ("Crop Origin (칸)", Vector) = (0, 0, 0, 0)
        _MapVerts ("Map Vertex Count", Float) = 1
        _Seed ("Map Seed", Float) = 0
        _DirtAmp ("Dirt Edge Noise", Float) = 0.6
        _NoiseRange ("Noise Range", Float) = 1
        _ToneDark ("Dark Tone (linear)", Vector) = (1, 1, 1, 1)
        _ToneLight ("Light Tone (linear)", Vector) = (1, 1, 1, 1)
        _ToneCut ("Tone Cuts (어두운 쪽, 밝은 쪽, 윤곽 흔들기)", Vector) = (-1, 2, 0, 0)
        _WindLean ("Wind Lean (방향 xy, 세기)", Vector) = (1, 0, 0, 0)
        _WindShape ("Wind Shape (앞뒤 기울기, 흔들림 세기, 흔들림 회/초, 초당 장 수)", Vector) = (0, 0, 0, 0)
        _WindScale ("Wind Noise Scale (큰 물결, 작은 물결, 반짝임 비교 시간)", Vector) = (0.05, 0.1, 0, 0)
        _WindFlow ("Wind Noise Flow per Second (큰 xy, 작은 zw)", Vector) = (0, 0, 0, 0)
        _WindTime ("Wind Time (s)", Float) = 0
        _Glint ("Wind Glint (밝기, 반짝이는 포기 비율, 눕는 속도 문턱, 문턱 폭)", Vector) = (0, 0, 0, 1)
        [NoScaleOffset] _TrailMap ("Trail (RG = 눕는 방향 x 세기, B = 눌린 세기)", 2D) = "black" {}
        _Trail ("Trail (1 / 한 변 칸 수, 눕는 정도, 납작해지는 정도, 어두워지는 정도)", Vector) = (0, 0, 0, 0)
        [NoScaleOffset] _CloudMap ("Cloud Rank", 2D) = "white" {}
        _Cloud ("Cloud (칸당 uv, 어둡기, 어두움 문턱, 중간 문턱)", Vector) = (0, 0, 0, 0)
        _CloudOffset ("Cloud Offset (uv)", Vector) = (0, 0, 0, 0)
        _CloudAxis ("Cloud Axes (x축 xy, y축 zw)", Vector) = (1, 0, 0, 1)
        _TrailEdge ("Trail Edge Width", Float) = 0.15
        _TrailKeep ("Pressed Min Height Ratio (풀, 꽃)", Vector) = (0.5, 0.6, 0, 0)
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" "DisableBatching" = "True" }
        Cull Off
        ZWrite Off
        Blend One OneMinusSrcAlpha

        Pass
        {
            Tags { "LightMode" = "Universal2D" }

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.5
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "BattleFloorCommon.hlsl"

            TEXTURE2D_ARRAY(_ClumpArr); SAMPLER(sampler_ClumpArr);
            TEXTURE2D(_Splat); SAMPLER(sampler_Splat);
            TEXTURE2D(_EdgeNoise); SAMPLER(sampler_EdgeNoise);
            TEXTURE2D(_TrailMap); SAMPLER(sampler_TrailMap);
            TEXTURE2D(_CloudMap); SAMPLER(sampler_CloudMap);

            CBUFFER_START(UnityPerMaterial)
                float4 _Grid;
                float4 _HeightRange;
                float4 _PointHeightRange;
                float4 _KindCount;
                float4 _KindRatio;
                float4 _Jitter;
                float4 _FloorMin;
                float4 _Origin;
                float _ClumpAspect;
                float _ClumpTop;
                float _MapVerts;
                float _Seed;
                float _DirtAmp;
                float _NoiseRange;
                float4 _ToneDark;
                float4 _ToneLight;
                float4 _ToneCut;
                float4 _WindLean;
                float4 _WindShape;
                float4 _WindScale;
                float4 _WindFlow;
                float _WindTime;
                float4 _Glint;
                float4 _Trail;
                float _TrailEdge;
                float4 _Cloud;
                float4 _CloudOffset;
                float4 _CloudAxis;
                float4 _TrailKeep;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 uv : TEXCOORD0; nointerpolation half4 tint : TEXCOORD1; nointerpolation half3 leafTone : TEXCOORD2; };

            // 바람 세기(0~1, Docs/설계/168번 §3). 크기·속도·방향이 조금씩 다른 물결 두 장을 겹쳐 같은 무늬가 되풀이되지 않게 한다.
            // 두 장을 섞은 값은 0.5 근처에 몰려 있어, 그 구간을 0~1로 펴야 잔잔한 곳과 센 곳이 나뉜다.
            float WindGust(float2 root, float time)
            {
                float a = SAMPLE_TEXTURE2D_LOD(_EdgeNoise, sampler_EdgeNoise, root * _WindScale.x - _WindFlow.xy * time, 0).b;
                float b = SAMPLE_TEXTURE2D_LOD(_EdgeNoise, sampler_EdgeNoise, root * _WindScale.y - _WindFlow.zw * time, 0).b;
                return smoothstep(0.38, 0.62, a * 0.6 + b * 0.4);
            }

            // 포기가 지금 보여줄 바람 시각 - 초당 장 수로 끊고, 포기마다 바뀌는 순간을 어긋나게 한다(Docs/설계/168번 §4). 기울기와 반짝임이 같은 시각을 써야 한다.
            float WindFrameTime(float random)
            {
                float frameOffset = frac(random * 113.3);
                return _WindShape.w > 0.0 ? (floor(_WindTime * _WindShape.w + frameOffset) - frameOffset) / _WindShape.w : _WindTime;
            }

            // 바람에 막 눕는 포기의 반짝임(Docs/설계/169번 §5). 센 곳 전체가 아니라 세지는 순간만, 그중 일부 포기만 - 넓은 면이 밝아지면 구름처럼 보인다.
            float WindGlint(float2 root, float random, float time, float gust)
            {
                float rise = gust - WindGust(root, time - _WindScale.z);
                return _Glint.x * step(frac(random * 89.7), _Glint.y) * saturate((rise - _Glint.z) / _Glint.w);
            }

            // 포기의 기울기(화면 가로, 앞뒤. 위쪽이 +) - 바람과 상시 흔들림(Docs/설계/168번 §4).
            // 시드당 무작위 값 16자리를 다 써서, 포기별 박자·빠르기·끊기는 순간은 높이 무작위 값에 서로 다른 큰 수를 곱한 소수부로 얻는다.
            float2 WindLean(float random, float time, float gust)
            {
                float rate = 0.8 + 0.4 * frac(random * 37.9);
                float sway = sin(TWO_PI * (time * _WindShape.z * rate + frac(random * 61.7))) * _WindShape.y;
                return _WindLean.xy * (gust * _WindLean.z + sway);
            }

            // 지나간 자국을 바람과 섞는다(Docs/설계/168번 §5) - 세게 눌린 풀일수록 바람에 흔들리지 않는다. 저프레임을 타지 않아 유닛과 어긋나 보이지 않는다.
            float2 PressLean(float3 trail, float2 wind)
            {
                return lerp(wind, 0.0, saturate(trail.b) * step(1e-4, _Trail.y)) + trail.xy * _Trail.y;
            }

            // 기울기 → 풀 끝이 놓이는 곳(풀 높이 대비 가로, 세로). 풀 길이를 유지한 채 눕힌다 - 안쪽으로 기울 때 늘이면 유닛 몸통을 가린다.
            float2 LeanTip(float2 lean)
            {
                lean *= min(1.0, 0.9 / max(length(lean), 1e-4));
                float up = _WindShape.x > 0.0 ? max(0.1, sqrt(1.0 - dot(lean, lean)) + lean.y * _WindShape.x) : 1.0;
                return float2(lean.x, up);
            }

            Varyings Vert(Attributes input)
            {
                Varyings o;
                float2 corner = input.positionOS.xy;
                float3 rowOrigin = TransformObjectToWorld(float3(0, 0, 0));

                // 맵 전체 기준 포기 번호 - 잘라 쓰는 위치가 달라도 같은 자리는 같은 번호가 된다.
                int2 local = int2((int)round(input.positionOS.z), (int)round((rowOrigin.y - _FloorMin.y) / _Grid.z * _Grid.y - 0.5));
                int2 id = local + (int2)round(_Origin.xy * _Grid.xy);
                uint salt = (uint)_Seed * 16u; // 0~9는 바닥 셰이더가 쓴다(Salt). 여기서 10~15를 다 쓴다 - 더 필요하면 16을 두 셰이더에서 함께 늘린다

                // 종류 - 그림 배열은 일반 → 넓은 잎·키 큰 풀 → 꽃 순서다(Docs/설계/166번 §4).
                float pick = Hash(id, salt + 15u);
                bool isFlower = pick < _KindRatio.y;
                bool isLeaf = !isFlower && pick < _KindRatio.x + _KindRatio.y;
                bool isPoint = isFlower || isLeaf;
                float firstLayer = isFlower ? _KindCount.x + _KindCount.y : isLeaf ? _KindCount.x : 0.0;
                float layerCount = isFlower ? _KindCount.z : isLeaf ? _KindCount.y : _KindCount.x;
                float2 heightRange = isPoint ? _PointHeightRange.xy : _HeightRange.xy;

                // 위가 좁은 사다리꼴 - 잎 묶음의 위쪽 모서리는 비어 있어 사각형으로 그리면 투명한 곳을 칠하는 비용이 크다(설계 165 §7.5).
                // 포인트 풀은 위쪽까지 그림이 차 있어 자르지 않는다 - 전체의 3%라 비용이 작다.
                corner.x = 0.5 + (corner.x - 0.5) * lerp(1.0, isPoint ? 1.0 : _ClumpTop, corner.y);

                float2 jitter = (float2(Hash(id, salt + 10u), Hash(id, salt + 11u)) * 2.0 - 1.0) * _Jitter.xy;
                float2 root = _FloorMin.xy + (local + 0.5) / _Grid.xy * _Grid.z + jitter;

                float2 cell = (root - _FloorMin.xy) / _Grid.z + _Origin.xy;
                float4 splat = SAMPLE_TEXTURE2D_LOD(_Splat, sampler_Splat, (cell + 0.5) / _MapVerts, 0);
                float2 noise = (SAMPLE_TEXTURE2D_LOD(_EdgeNoise, sampler_EdgeNoise, cell, 0).rg - 0.5) * 2.0 * _NoiseRange;

                float random = Hash(id, salt + 12u);
                float height = lerp(heightRange.x, heightRange.y, random);
                float width = height * _ClumpAspect;
                // 뿌리는 고정하고 끝만 민다. 세기는 풀 높이 대비라 키 큰 풀이 더 많이 움직인다.
                float3 trail = SAMPLE_TEXTURE2D_LOD(_TrailMap, sampler_TrailMap, (cell - _Origin.xy) * _Trail.x, 0).rgb;
                float windTime = WindFrameTime(random);
                float gust = WindGust(root, windTime);
                float2 tip = LeanTip(PressLean(trail, WindLean(random, windTime, gust)));
                // 기울기만으로는 안쪽으로 누운 풀의 화면 높이가 거의 그대로라 눌린 자리가 드러나지 않는다 - 높이를 따로 낮춘다.
                float press = PressMark(trail.b, noise.g, _TrailEdge);
                // 기울기와 겹치면 앞쪽 풀이 1픽셀까지 줄어 사라져 보인다 - 눌린 만큼 최소 높이를 보장한다.
                tip.y = max(tip.y * (1.0 - press * _Trail.z), press * (isFlower ? _TrailKeep.y : _TrailKeep.x));
                tip *= height * corner.y;
                float3 world = float3(root.x + (corner.x - 0.5) * width + tip.x, root.y + tip.y, rowOrigin.z);
                o.positionCS = TransformWorldToHClip(world);
                // 뿌리가 흙 위면 네 꼭짓점을 화면 밖 한 점으로 모아 그리지 않는다.
                if (DirtSigned(splat.b, noise.r, _DirtAmp) > 0) o.positionCS = float4(2, 2, 2, 1);

                float flip = Hash(id, salt + 13u) < 0.5 ? corner.x : 1.0 - corner.x;
                float variant = firstLayer + min(floor(Hash(id, salt + 14u) * layerCount), layerCount - 1.0);
                o.uv = float3(flip, corner.y, variant);
                // 뿌리 위치로 포기 전체의 색을 하나로 정한다 - 색 경계가 풀잎 윤곽이 된다.
                // 꽃잎은 자리마다 달라 보이지 않게 원래 색이고, 꽃 밑의 풀과 줄기만 주변 풀과 같은 색을 받는다(기획 173 §13).
                half3 tone = PatchTone(PatchValue(splat.r, noise.g, _ToneCut.z), _ToneDark.rgb, _ToneLight.rgb, _ToneCut.xy, 1e-5);
                o.tint.rgb = isFlower ? 1.0 : tone;
                o.leafTone = isFlower ? tone : 1.0;
                o.tint.rgb *= 1.0 - press * _Trail.w;
                // 구름 그늘도 뿌리 위치로 한 단계만 - 그늘 경계가 풀잎 윤곽이 된다.
                float cloud = SAMPLE_TEXTURE2D_LOD(_CloudMap, sampler_CloudMap, CloudUv(cell - _Origin.xy, _Cloud.x, _CloudAxis, _CloudOffset.xy), 0).r;
                float shade = CloudShade(cloud, _Cloud.zw, 1e-5);
                o.tint.rgb *= 1.0 - shade * _Cloud.y;
                // 햇빛을 받아 반짝이는 것이라 그늘·눌린 풀·꽃은 빠진다.
                o.tint.a = isFlower ? 0.0 : WindGlint(root, random, windTime, gust) * (1.0 - shade) * (1.0 - press);
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                half4 c = SAMPLE_TEXTURE2D_ARRAY(_ClumpArr, sampler_ClumpArr, i.uv.xy, i.uv.z);
                half3 col = c.rgb * i.tint.rgb * (1.0 + i.tint.a * smoothstep(0.35, 0.8, i.uv.y)); // 잎 끝만
                // 초록이 가장 센 픽셀만 풀·줄기로 본다. 일반 풀과 넓은 잎은 leafTone이 1이라 그대로다.
                half leaf = saturate((c.g - max(c.r, c.b)) / max(c.g, 1e-4) * 4.0);
                col *= lerp(1.0, i.leafTone, leaf);
                return half4(col * c.a, c.a);
            }
            ENDHLSL
        }
    }
}
