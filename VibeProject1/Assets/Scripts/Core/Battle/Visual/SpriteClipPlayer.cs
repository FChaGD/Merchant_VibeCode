namespace Game.Core
{
    /// <summary>
    /// 클립 재생 위치만 계산하는 순수 클래스(설계 123 §5.4) - MonoBehaviour와 분리해 타이밍을 EditMode로 검증하고,
    /// 표시 쪽은 기존 Update 하나에서 Advance만 부른다(유닛당 Update 추가 없음).
    /// </summary>
    public class SpriteClipPlayer
    {
        private float elapsed;

        public UnitSpriteClip Current { get; private set; }
        public int FrameIndex { get; private set; }

        /// <summary>한 번 재생 클립(공격)이 끝까지 재생됐는지 - 표시 쪽이 이를 보고 대기·걷기로 돌아간다(설계 124 §5.3). 반복 클립은 항상 false.</summary>
        public bool IsFinished => Current != null && !Current.Loop && elapsed >= Current.TotalSeconds;

        /// <summary>같은 클립이어도 처음부터 다시 재생한다 - 상태 전환 시 동작 시작 포즈부터 보이게 하기 위함.</summary>
        public void Play(UnitSpriteClip clip)
        {
            Current = clip;
            elapsed = 0f;
            FrameIndex = 0;
        }

        public void Stop()
        {
            Current = null;
            elapsed = 0f;
            FrameIndex = 0;
        }

        public UnityEngine.Sprite Advance(float deltaTime)
        {
            if (Current == null || Current.FrameCount == 0) return null;

            var total = Current.TotalSeconds;
            elapsed += deltaTime;
            if (total <= 0f)
            {
                FrameIndex = 0;
                return Current.Frames[0];
            }

            if (Current.Loop)
            {
                elapsed %= total;
            }
            else if (elapsed >= total)
            {
                elapsed = total;
                FrameIndex = Current.FrameCount - 1;
                return Current.Frames[FrameIndex];
            }

            var t = elapsed;
            var seconds = Current.FrameSeconds;
            for (var i = 0; i < seconds.Length; i++)
            {
                if (t < seconds[i])
                {
                    FrameIndex = i;
                    return Current.Frames[i];
                }
                t -= seconds[i];
            }
            FrameIndex = Current.FrameCount - 1;
            return Current.Frames[FrameIndex];
        }
    }
}
