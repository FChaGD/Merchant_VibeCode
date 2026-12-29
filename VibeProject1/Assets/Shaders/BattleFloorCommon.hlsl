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

#endif
