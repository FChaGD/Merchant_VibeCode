using UnityEngine;

namespace Game.Core
{
    /// <summary>
    /// 전투 유닛 그림을 그리는 몸체(설계 153 §6.2) - 유닛 뷰가 렌더러 하나(프레임)에 직접 하던 재생·반전·깜빡임·색·정렬·정지를 모았다.
    /// 프레임(스프라이트 1장)과 파츠(렌더러 여러 개)가 같은 조작으로 보이게 해, 방향 규칙·상태 추적·사망/도주 연출 코드를 두 방식이 그대로 공유한다.
    /// 크기(그림 1m 맞춤)는 몸체가 아니라 뷰가 그림 노드에 건다 - 파츠 인스턴스가 그 노드 아래에 붙어 같은 크기를 물려받는다.
    /// </summary>
    internal interface IUnitArtBody
    {
        /// <summary>켜고 컨트롤러를 끼워 1배속으로 둔다. 재생은 Play가 한다.</summary>
        void Show(RuntimeAnimatorController controller);

        /// <summary>그리지 않고 Animator도 끈다(그림 없는 유닛·다른 몸체로 재사용, 풀 반환).</summary>
        void Hide();

        void Play(int stateHash, float normalizedTime);
        float NormalizedTime { get; }
        void SetFlip(bool flip);
        void SetFlash(float amount);
        /// <summary>구름 그늘의 진하기(0 = 밝음). 깜빡임은 어두워지지 않는다.</summary>
        void SetShade(float amount);
        Color Color { get; set; }
        void SetSortingOrder(int order);

        /// <summary>현재 프레임에서 멈춘다(사망·도주·반환).</summary>
        void Freeze();
    }
}
