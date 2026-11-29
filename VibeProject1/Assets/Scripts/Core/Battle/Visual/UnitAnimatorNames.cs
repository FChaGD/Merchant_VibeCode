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
        // 기본 공격 클립 - 그림 방향은 라이브러리 항목에 따로 적는다(설계 127). 이름은 설계 126 에셋·타이밍 읽기와 같게 유지.
        public const string Attack = "Attack";
        // 대상 방향별 전용 공격 클립(선택, 설계 127). 없으면 대체 규칙(UnitAttackDirection)으로 다른 공격 클립을 쓴다.
        public const string AttackLeft = "Attack_Left";
        public const string AttackRight = "Attack_Right";
        // 공격 클립의 타격 Event 함수 이름 - 시뮬레이션은 이 Event 시각을 값으로만 읽는다(§5.4).
        public const string HitEvent = "Hit";

        public static readonly int IdleHash = Animator.StringToHash(Idle);
        public static readonly int WalkHash = Animator.StringToHash(Walk);
        public static readonly int AttackHash = Animator.StringToHash(Attack);
        public static readonly int AttackLeftHash = Animator.StringToHash(AttackLeft);
        public static readonly int AttackRightHash = Animator.StringToHash(AttackRight);

        // 공용 컨트롤러 상태 전체 - 내보내기가 get-or-create한다.
        public static readonly string[] States = { Idle, Walk, Attack, AttackLeft, AttackRight };

        // 공격 계열(한 번 재생·Hit Event 필수·타이밍 일치 대상).
        public static bool IsAttack(string state) => state == Attack || state == AttackLeft || state == AttackRight;

        public static string StateOf(UnitAttackClip clip) => clip switch
        {
            UnitAttackClip.Left => AttackLeft,
            UnitAttackClip.Right => AttackRight,
            _ => Attack,
        };

        public static int HashOf(UnitAttackClip clip) => clip switch
        {
            UnitAttackClip.Left => AttackLeftHash,
            UnitAttackClip.Right => AttackRightHash,
            _ => AttackHash,
        };

        // 공용 컨트롤러 각 상태의 Motion(빈 클립) 이름 - Override Controller가 이 이름으로 캐릭터 클립을 끼운다.
        public static string PlaceholderClipName(string state) => "UnitBase_" + state;
    }
}
