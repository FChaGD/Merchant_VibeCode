using UnityEngine;

namespace Game.Core
{
    /// <summary>
    /// 캐릭터 Override Controller의 공격 클립에서 시뮬레이션 타격 값을 읽는다(설계 126 §5.4). 채택 뒤 재생 구성의 정본이 Unity 클립이므로
    /// Animation 창에서 Hit Event나 프레임 시간을 옮기면 판정도 따라온다. 시뮬레이션은 Animator·Event 콜백이 아니라 이 값만 받는다
    /// (설계 124 A안 - 판정이 표시 계층에 묶이지 않게).
    /// </summary>
    public static class UnitAttackTimingReader
    {
        public static UnitAttackTiming Read(RuntimeAnimatorController controller)
        {
            var clip = FindAttackClip(controller);
            if (clip == null) return default;

            var hitDelay = 0f;
            foreach (var e in clip.events)
            {
                if (e.functionName != UnitAnimatorNames.HitEvent) continue;
                hitDelay = e.time;
                break;
            }
            return new UnitAttackTiming(hitDelay, clip.length);
        }

        // 공격 슬롯이 자리표시 그대로면 공격 그림이 없는 종류 - 그림 없는 유닛과 같이 즉시 피해·이동 정지 없음.
        private static AnimationClip FindAttackClip(RuntimeAnimatorController controller)
        {
            if (controller == null) return null;
            var placeholder = UnitAnimatorNames.PlaceholderClipName(UnitAnimatorNames.Attack);
            var clip = controller is AnimatorOverrideController aoc ? aoc[placeholder] : null;
            return clip == null || clip.name == placeholder ? null : clip;
        }
    }
}
