using UnityEngine;

namespace Game.Core
{
    /// <summary>
    /// 공격 궤적 재생 박자(설계 155 §5.5) - 전투 이펙트 뷰와 에디터 파츠 미리보기 창이 같이 쓴다. 한쪽만 바꿔 미리보기와 게임이 어긋나지 않게 한 곳에 둔다.
    /// 그림을 장당 FrameSeconds씩 보여 주고, 마지막 장은 FrameSeconds 동안 머문 뒤 FadeSeconds 동안 사라진다.
    /// </summary>
    public static class UnitAttackEffectPlayback
    {
        public const float FrameSeconds = 0.06f;
        public const float FadeSeconds = 0.1f;

        /// <summary>타격부터 완전히 사라질 때까지(초).</summary>
        public static float Duration(int count) => count > 0 ? count * FrameSeconds + FadeSeconds : 0f;

        /// <summary>타격 뒤 지난 시간의 그림 번호와 투명도. 타격 전·재생 끝·그림 없음이면 번호 -1.</summary>
        public static (int index, float alpha) Sample(int count, float elapsed)
        {
            if (count <= 0 || elapsed < 0f || elapsed >= Duration(count)) return (-1, 0f);
            var index = Mathf.Min((int)(elapsed / FrameSeconds), count - 1);
            var fade = (elapsed - count * FrameSeconds) / FadeSeconds;
            return (index, 1f - Mathf.Clamp01(fade));
        }
    }
}
