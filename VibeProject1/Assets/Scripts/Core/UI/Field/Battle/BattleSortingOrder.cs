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

        // 카메라 거리 방식(Docs/설계/172번 §6)에서 유닛·마차·풀이 함께 쓰는 순서 값. 바닥(-30000)보다 위, 공격 표현·게이지보다 아래면 된다.
        private const int SharedOrder = 0;
        // 전장 끝(45m)에서도 카메라(z -10) 앞에 머무는 범위로 줄인다.
        private const float DepthPerMeter = 0.02f;
        /// <summary>순서 값 1(발 높이 1cm)에 해당하는 거리 - 그림자를 몸 바로 뒤에 둘 때 쓴다.</summary>
        public const float DepthStep = DepthPerMeter / OrderPerMeter;

        public static int FromFootY(float footY) => -Mathf.RoundToInt(footY * OrderPerMeter);

        /// <summary>
        /// 발 높이에 맞는 순서 값과 z. byDepth면 순서 값은 모두 같고 z로 앞뒤가 정해진다 - 파츠 유닛은 순서 값이 바뀔 때마다 엔진이 파츠 전체를 다시 정렬해서,
        /// 1cm 움직일 때마다 값을 바꾸면 유닛 수만큼 비용이 든다. 한 화면에서는 모두 같은 방식을 써야 한다.
        /// </summary>
        public static (int Order, float Z) At(float footY, bool byDepth) => byDepth ? (SharedOrder, footY * DepthPerMeter) : (FromFootY(footY), 0f);
    }
}
