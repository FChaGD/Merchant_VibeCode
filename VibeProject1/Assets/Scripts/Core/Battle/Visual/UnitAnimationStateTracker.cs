namespace Game.Core
{
    // Run은 뒤에 붙인다 - 정수 값을 인덱스로 쓰는 곳(해시 표·방향 칸 유무 배열)이 기존 값 그대로 동작하게(설계 154).
    public enum UnitAnimState { Idle, Walk, Attack, Run }

    /// <summary>
    /// 유닛 뷰가 Animator에 지시할 상태를 정하는 순수 판단(설계 126 §5.3). 공용 컨트롤러에 전이를 두지 않고 코드가 상태를 정하므로,
    /// 그 규칙(공격 우선·공격 끝 복귀·취소, 설계 124 §5.3·125 §5.2)을 MonoBehaviour·Animator와 떼어 EditMode로 검증한다.
    /// 공격 끝은 Animator 상태를 매 프레임 조회하지 않고 공격 클립 길이로 판단한다 - 시뮬레이션의 공격 중 시간과 같은 값이다.
    /// 메서드의 반환값 true = 상태가 바뀌어 처음부터 재생해야 함.
    /// </summary>
    public class UnitAnimationStateTracker
    {
        private bool moving;
        private float attackRemaining;

        public UnitAnimState Current { get; private set; } = UnitAnimState.Idle;

        public void Reset()
        {
            moving = false;
            attackRemaining = 0f;
            Current = UnitAnimState.Idle;
        }

        /// <summary>이동 여부가 바뀔 때마다 부른다. 공격 중에는 기억만 하고 공격이 끝날 때 반영한다(공격 동작 우선).</summary>
        public bool SetMoving(bool isMoving)
        {
            moving = isMoving;
            return Current != UnitAnimState.Attack && SwitchTo(MovementState);
        }

        /// <summary>공격 그림이 있는 유닛만 부른다(공격 길이 0이면 호출부가 거른다). 공격 중이어도 처음부터 다시.</summary>
        public bool StartAttack(float attackSeconds)
        {
            attackRemaining = attackSeconds;
            Current = UnitAnimState.Attack;
            return true;
        }

        /// <summary>공격 중 도주로 예비 동작이 취소됐을 때(설계 125 §5.2).</summary>
        public bool CancelAttack()
        {
            if (Current != UnitAnimState.Attack) return false;
            attackRemaining = 0f;
            Current = MovementState;
            return true;
        }

        public bool Tick(float deltaTime)
        {
            if (Current != UnitAnimState.Attack) return false;
            attackRemaining -= deltaTime;
            if (attackRemaining > 0f) return false;
            attackRemaining = 0f;
            Current = MovementState;
            return true;
        }

        // 전투 이동은 달리기(기획 122 §8.7, 설계 154). 걷기는 정비창 이동 아이콘만 쓴다.
        private UnitAnimState MovementState => moving ? UnitAnimState.Run : UnitAnimState.Idle;

        private bool SwitchTo(UnitAnimState state)
        {
            if (Current == state) return false;
            Current = state;
            return true;
        }
    }
}
