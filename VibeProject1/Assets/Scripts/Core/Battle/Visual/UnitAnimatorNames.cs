using UnityEngine;

namespace Game.Core
{
    /// <summary>
    /// 유닛 공용 Animator Controller의 상태·자리표시 클립·Event 이름(설계 126 §5.1). 상태 사이 전이는 두지 않고 코드가 상태를 정하므로
    /// 상태 이름이 곧 재생 지시 키다 - 내보내기·뷰·타격 값 읽기가 같은 이름을 써야 해서 한곳에 모은다.
    /// </summary>
    public static class UnitAnimatorNames
    {
        public const string Idle = "Idle";
        // 이동 상태 - 실제 그림은 달리기(설계 125 §5.3). 이름은 설계 123부터 쓰던 값을 유지.
        public const string Walk = "Walk";
        public const string Attack = "Attack";
        // 공격 클립의 타격 Event 함수 이름 - 시뮬레이션은 이 Event 시각을 값으로만 읽는다(§5.4).
        public const string HitEvent = "Hit";

        public static readonly int IdleHash = Animator.StringToHash(Idle);
        public static readonly int WalkHash = Animator.StringToHash(Walk);
        public static readonly int AttackHash = Animator.StringToHash(Attack);

        // 공용 컨트롤러 각 상태의 Motion(빈 클립) 이름 - Override Controller가 이 이름으로 캐릭터 클립을 끼운다.
        public static string PlaceholderClipName(string state) => "UnitBase_" + state;
    }
}
