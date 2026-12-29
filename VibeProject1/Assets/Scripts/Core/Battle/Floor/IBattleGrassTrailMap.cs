using System;
using System.Collections.Generic;
using UnityEngine;

namespace Game.Core
{
    /// <summary>풀을 누르는 것 하나 - 유닛은 발 위치에 몸 반경 0, 마차·시설은 몸 중심에 몸 반경(Docs/설계/168번 §5).</summary>
    public readonly struct GrassPusher
    {
        public readonly Vector2 Position;
        public readonly float BodyRadius;

        public GrassPusher(Vector2 position, float bodyRadius)
        {
            Position = position;
            BodyRadius = bodyRadius;
        }
    }

    /// <summary>지금 화면에서 풀을 누르고 있는 것들. 등록·해제 상태를 따로 두지 않고 매 프레임 현재 목록을 채워 준다 - 해제를 빠뜨려 자국이 남는 일이 없다.</summary>
    public interface IGrassPusherSource
    {
        void CollectPushers(List<GrassPusher> into);
    }

    /// <summary>
    /// 지나간 자국 지도(Docs/설계/168번 §2.1). 향후 최적화에서 GPU 방식으로 구현체만 바꿀 수 있게, 칸 배열·칸 번호는 여기 드러내지 않는다 -
    /// GPU 방식에는 CPU에서 읽을 칸이 없다. 텍스처 약속: R·G = 눕는 방향 × 세기(−1~1), B = 눌린 세기(0~1), 전장 왼쪽 아래가 (0,0), 한 변이 전장 한 변.
    /// 세기를 따로 두는 이유: 걸어온 길 양쪽은 반대로 누워 있어, 칸 사이를 보간하면 R·G가 상쇄되어 길 한가운데가 안 눌린 것처럼 보인다.
    /// </summary>
    public interface IBattleGrassTrailMap : IDisposable
    {
        Texture Texture { get; }

        /// <summary>전장에 맞춰 비운다.</summary>
        /// <param name="reach">몸 가장자리에서 풀이 눕는 폭(m).</param>
        /// <param name="recoverSeconds">완전히 누운 풀이 다시 서는 시간.</param>
        void Reset(Vector2 fieldMin, float fieldSize, float reach, float recoverSeconds);

        void Advance(IReadOnlyList<GrassPusher> pushers, float deltaTime);
    }
}
