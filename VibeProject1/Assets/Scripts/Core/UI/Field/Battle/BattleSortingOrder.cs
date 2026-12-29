using UnityEngine;

namespace Game.Core
{
    /// <summary>
    /// 전투 월드 오브젝트의 앞뒤 순서 단일 출처(Docs/설계/165번 §5). 화면 아래쪽일수록 앞에 그린다.
    /// 몸 중심이 아니라 발(그림 아래 끝)을 쓴다 - 풀은 뿌리 기준이라, 중심으로 비교하면 유닛 키의 절반만큼 앞뒤가 어긋난다.
    /// </summary>
    public static class BattleSortingOrder
    {
        private const float OrderPerMeter = 100f;

        /// <summary>유닛·풀보다 항상 위에 보여야 하는 표시(공격 표현 층, 합류 예정, 배틀 테스트 범위선). 체력 게이지(30000)보다는 아래.</summary>
        public const int WorldOverlay = 29000;

        public static int FromFootY(float footY) => -Mathf.RoundToInt(footY * OrderPerMeter);
    }
}
