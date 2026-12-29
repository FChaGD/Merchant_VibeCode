// 바닥(BattleFloorSplat)과 풀(BattleGrass)이 함께 쓰는 식(Docs/설계/165번 §3). 흙 판정이 둘로 갈라지면 풀이 흙 위에 나거나 경계가 빈다.
#ifndef BATTLE_FLOOR_COMMON_INCLUDED
#define BATTLE_FLOOR_COMMON_INCLUDED

// 정수 격자 좌표 + 소금 → [0, 1). 맵 시드는 소금에 섞는다.
float Hash(int2 c, uint salt)
{
    uint h = (uint)c.x * 374761393u + (uint)c.y * 668265263u + salt * 2246822519u;
    h = (h ^ (h >> 13)) * 1274126177u;
    h ^= h >> 16;
    return h * (1.0 / 4294967296.0);
}

// m = w + N·세기·4w(1 − w) - 같은 재질 꼭짓점 사이(w = 0/1)는 노이즈가 0이라 이웃 칸과 경계가 어긋나지 않는다(build_final.py 흙 경계와 같은 식).
float EdgeValue(float w, float noise, float amp) { return w + noise * amp * 4.0 * w * (1.0 - w); }

// 0보다 크면 흙. noise는 경계 노이즈 R을 [-1, 1]로 편 값.
float DirtSigned(float splatDirt, float noise, float amp) { return EdgeValue(splatDirt, noise, amp) - 0.5; }

// 2m 간격 꼭짓점 값을 그대로 보간하면 얼룩 윤곽이 직선으로 꺾인다 - 경계 노이즈로 흔든다. noise는 경계 노이즈 G를 [-1, 1]로 편 값.
float PatchValue(float splatTone, float noise, float amp) { return splatTone + noise * amp; }

// 얼룩 값(0~1) → 기본색에 곱할 색(Docs/설계/167번 §4). cut = (이보다 작으면 어두운 색, 이보다 크면 밝은 색), width = 경계 폭.
float3 PatchTone(float v, float3 dark, float3 light, float2 cut, float width)
{
    float d = saturate((cut.x - v) / width + 0.5);
    float l = saturate((v - cut.y) / width + 0.5);
    return 1.0 + (dark - 1.0) * d + (light - 1.0) * l;
}

// 풀이 눌린 자리의 진하기(0~1, Docs/설계/168번 §14). 눌린 세기를 그대로 쓰면 유닛 그림자처럼 번져 보여서 좁은 폭으로 끊고, 경계 노이즈 G로 윤곽을 흔든다.
// 노이즈 폭(0.12)은 문턱(0.2)보다 작아야 한다 - 크면 눌리지 않은 곳에 얼룩이 생긴다.
float PressMark(float strength, float noise, float edge) { return smoothstep(0.2, 0.2 + max(edge, 1e-3), strength + noise * 0.12); }

// 칸 좌표 → 구름 무늬 좌표. axis = 무늬를 돌리거나 뒤집는 축 두 개(Docs/설계/170번 §4). C# BattleCloudShadow.ToPattern과 같은 변환.
float2 CloudUv(float2 cells, float uvPerCell, float4 axis, float2 offset)
{
    float2 p = cells * uvPerCell;
    return float2(dot(p, axis.xy), dot(p, axis.zw)) + offset;
}

// 구름 그늘의 진하기(0 밝음, 0.5 중간, 1 어두움, Docs/설계/169번 §3). v는 무늬의 순위라 문턱값이 곧 덮는 비율이다. C# BattleCloudShadow.ShadeAt과 같은 판정.
// cut = (이보다 작으면 어두움, 이보다 작으면 중간), width = 경계 폭.
float CloudShade(float v, float2 cut, float width) { return dot(saturate((cut - v) / width + 0.5), 0.5); }

#endif
