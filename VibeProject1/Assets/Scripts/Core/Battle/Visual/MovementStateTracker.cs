using UnityEngine;

namespace Game.Core
{
    /// <summary>
    /// 위치 변화로 이동/대기를 판정한다(설계 123 §5.4). 시뮬레이션에 "이동 중" 상태가 따로 노출되어 있지 않아 표시 쪽에서 판정한다.
    /// 공격 사이 잠깐 멈추는 순간마다 대기로 바뀌면 걷기가 매번 처음부터 다시 시작돼 깜빡여 보이므로, 대기 복귀만 지연시킨다.
    /// </summary>
    public class MovementStateTracker
    {
        public const float SpeedThreshold = 0.05f;
        public const float StopDelaySeconds = 0.15f;

        private Vector2 lastPosition;
        private float stillSeconds;

        public bool IsMoving { get; private set; }

        public void Reset(Vector2 position)
        {
            lastPosition = position;
            stillSeconds = 0f;
            IsMoving = false;
        }

        /// <returns>이번 호출에서 상태가 바뀌었는지</returns>
        public bool Update(Vector2 position, float deltaTime)
        {
            var distance = (position - lastPosition).magnitude;
            lastPosition = position;
            if (deltaTime <= 0f) return false;

            var wasMoving = IsMoving;
            if (distance / deltaTime > SpeedThreshold)
            {
                stillSeconds = 0f;
                IsMoving = true;
            }
            else if (IsMoving)
            {
                stillSeconds += deltaTime;
                if (stillSeconds >= StopDelaySeconds) IsMoving = false;
            }
            return wasMoving != IsMoving;
        }
    }
}
