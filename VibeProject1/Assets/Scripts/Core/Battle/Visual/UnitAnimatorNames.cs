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
        // 걷기(정비창 이동 아이콘)와 달리기(전투 이동)는 다른 상태다(설계 154 - 한 칸에 달리기를 넣어 걷기가 누락됐던 것을 나눔).
        public const string Walk = "Walk";
        public const string Run = "Run";
        // 기본 공격 클립 - 그림 방향은 라이브러리 항목에 따로 적는다(설계 127). 이름은 설계 126 에셋·타이밍 읽기와 같게 유지.
        public const string Attack = "Attack";
        // 방향별 전용 클립(선택, 설계 127 공격 → 129 대기·걷기까지). 없으면 대체 규칙(UnitDirectionalClipRule)으로 다른 클립을 쓴다.
        public const string IdleLeft = "Idle_Left";
        public const string IdleRight = "Idle_Right";
        public const string WalkLeft = "Walk_Left";
        public const string WalkRight = "Walk_Right";
        public const string RunLeft = "Run_Left";
        public const string RunRight = "Run_Right";
        public const string AttackLeft = "Attack_Left";
        public const string AttackRight = "Attack_Right";
        // 공격 클립의 타격 Event 함수 이름 - 시뮬레이션은 이 Event 시각을 값으로만 읽는다(§5.4).
        public const string HitEvent = "Hit";

        private const string LeftSuffix = "_Left";
        private const string RightSuffix = "_Right";

        // 공용 컨트롤러 상태 전체 - 내보내기가 get-or-create한다.
        public static readonly string[] States = { Idle, Walk, Run, Attack, IdleLeft, IdleRight, WalkLeft, WalkRight, RunLeft, RunRight, AttackLeft, AttackRight };

        // (상태, 방향 칸) → 해시. 재생마다 문자열을 만들지 않게 미리 계산해 둔다.
        private static readonly int[,] Hashes = BuildHashes();

        // 공격 계열(한 번 재생·Hit Event 필수·타이밍 일치 대상).
        public static bool IsAttack(string state) => state == Attack || state == AttackLeft || state == AttackRight;

        // 방향 전용 칸(_Left·_Right)인지 - 내보내기가 "같은 상태 기본 클립 필수"를 검사할 때 쓴다.
        public static bool IsDirectional(string state) => state != BaseOf(state);

        // "Walk_Left" → "Walk". 기본 상태는 그대로.
        public static string BaseOf(string state)
        {
            if (state.EndsWith(LeftSuffix)) return state.Substring(0, state.Length - LeftSuffix.Length);
            if (state.EndsWith(RightSuffix)) return state.Substring(0, state.Length - RightSuffix.Length);
            return state;
        }

        public static string NameOf(UnitAnimState state) => state switch
        {
            UnitAnimState.Walk => Walk,
            UnitAnimState.Run => Run,
            UnitAnimState.Attack => Attack,
            _ => Idle,
        };

        // "Walk_Left"·"Walk" → Walk. 내보내기 창이 동작 이름으로 그 상태의 그림 방향 칸을 찾을 때 쓴다.
        public static UnitAnimState AnimStateOf(string state) => BaseOf(state) switch
        {
            Walk => UnitAnimState.Walk,
            Run => UnitAnimState.Run,
            Attack => UnitAnimState.Attack,
            _ => UnitAnimState.Idle,
        };

        public static string StateOf(UnitAnimState state, UnitDirectionalClip clip) => clip switch
        {
            UnitDirectionalClip.Left => NameOf(state) + LeftSuffix,
            UnitDirectionalClip.Right => NameOf(state) + RightSuffix,
            _ => NameOf(state),
        };

        public static int HashOf(UnitAnimState state, UnitDirectionalClip clip) => Hashes[(int)state, (int)clip];

        private static int[,] BuildHashes()
        {
            var states = (UnitAnimState[])System.Enum.GetValues(typeof(UnitAnimState));
            var clips = (UnitDirectionalClip[])System.Enum.GetValues(typeof(UnitDirectionalClip));
            var hashes = new int[states.Length, clips.Length];
            foreach (var state in states)
                foreach (var clip in clips)
                    hashes[(int)state, (int)clip] = Animator.StringToHash(StateOf(state, clip));
            return hashes;
        }

        // 공용 컨트롤러 각 상태의 Motion(빈 클립) 이름 - Override Controller가 이 이름으로 캐릭터 클립을 끼운다.
        public static string PlaceholderClipName(string state) => "UnitBase_" + state;
    }
}
