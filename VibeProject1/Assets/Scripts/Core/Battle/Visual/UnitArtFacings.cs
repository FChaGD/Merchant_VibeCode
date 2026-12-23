namespace Game.Core
{
    /// <summary>
    /// 상태별 기본 클립 그림 방향(설계 129 §5.1). Override 에셋에는 값을 붙일 수 없어 라이브러리 항목이 들고, 유닛 생성부가 시뮬레이션 유닛을 거쳐 뷰로 넘긴다.
    /// </summary>
    public readonly struct UnitArtFacings
    {
        public readonly UnitArtFacing Idle;
        public readonly UnitArtFacing Walk;
        public readonly UnitArtFacing Attack;
        public readonly UnitArtFacing Run;

        // run은 뒤에 선택 인자로 - 달리기 칸(설계 154) 이전 호출부는 기본값 Front 그대로.
        public UnitArtFacings(UnitArtFacing idle, UnitArtFacing walk, UnitArtFacing attack, UnitArtFacing run = UnitArtFacing.Front)
        {
            Idle = idle;
            Walk = walk;
            Attack = attack;
            Run = run;
        }

        public UnitArtFacing For(UnitAnimState state) => state switch
        {
            UnitAnimState.Walk => Walk,
            UnitAnimState.Run => Run,
            UnitAnimState.Attack => Attack,
            _ => Idle,
        };
    }
}
