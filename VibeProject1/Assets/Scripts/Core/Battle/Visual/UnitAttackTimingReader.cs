using System.Collections.Generic;
using UnityEngine;

namespace Game.Core
{
    /// <summary>
    /// 캐릭터 Override Controller의 공격 클립에서 시뮬레이션 타격 값을 읽는다(설계 126 §5.4). 채택 뒤 재생 구성의 정본이 Unity 클립이므로
    /// Animation 창에서 Hit Event나 프레임 시간을 옮기면 판정도 따라온다. 시뮬레이션은 Animator·Event 콜백이 아니라 이 값만 받는다
    /// (설계 124 A안 - 판정이 표시 계층에 묶이지 않게).
    /// 시뮬레이션 값은 기본 공격 클립에서만 읽는다 - 방향별 전용 클립은 타격 시점·길이가 같아야 하고(설계 127 §5.4), 어긋나면 경고용 설명을 낸다.
    /// </summary>
    public static class UnitAttackTimingReader
    {
        // 설계 127 §3 - 방향별 클립 타이밍 비교 허용 오차(초).
        public const float MismatchTolerance = 0.001f;

        // 바인딩·유닛 생성 때만 쓰는 재사용 목록(메인 스레드 전용) - 호출마다 할당하지 않는다.
        private static readonly List<KeyValuePair<AnimationClip, AnimationClip>> overrides = new();

        public static UnitAttackTiming Read(RuntimeAnimatorController controller) => Read(controller, UnitAnimatorNames.Attack);

        /// <summary>특정 공격 슬롯의 타이밍 - 내보내기가 방향별 클립 일치를 검사할 때 쓴다. 시뮬레이션 값은 기본(Read(controller)).</summary>
        public static UnitAttackTiming Read(RuntimeAnimatorController controller, string state) => ReadClip(FindClip(controller, state));

        /// <summary>그 상태 슬롯에 캐릭터 클립이 끼워져 있는지. 자리표시 그대로이거나 공용 컨트롤러에 그 상태가 없으면 false.</summary>
        public static bool HasClip(RuntimeAnimatorController controller, string state) => FindClip(controller, state) != null;

        /// <summary>기본 공격 클립과 방향별 전용 클립의 타격 시점·길이가 다르면 설명 문자열, 같거나 전용 클립이 없으면 null.</summary>
        public static string FindMismatch(RuntimeAnimatorController controller)
        {
            var baseClip = FindClip(controller, UnitAnimatorNames.Attack);
            if (baseClip == null) return null;
            var baseTiming = ReadClip(baseClip);
            foreach (var state in new[] { UnitAnimatorNames.AttackLeft, UnitAnimatorNames.AttackRight })
            {
                var clip = FindClip(controller, state);
                if (clip == null) continue;
                var mismatch = Describe(state, baseTiming, ReadClip(clip));
                if (mismatch != null) return mismatch;
            }
            return null;
        }

        /// <summary>두 타이밍이 허용 오차 안에서 같지 않으면 설명 문자열 - 내보내기 검사와 실행 중 경고가 같은 기준을 쓴다.</summary>
        public static string Describe(string state, UnitAttackTiming baseTiming, UnitAttackTiming other)
        {
            if (Mathf.Abs(baseTiming.HitDelay - other.HitDelay) <= MismatchTolerance && Mathf.Abs(baseTiming.Duration - other.Duration) <= MismatchTolerance)
                return null;
            return $"{state} 타이밍(타격 {other.HitDelay:0.000}초·길이 {other.Duration:0.000}초)이 기본 공격(타격 {baseTiming.HitDelay:0.000}초·길이 {baseTiming.Duration:0.000}초)과 다르다";
        }

        private static UnitAttackTiming ReadClip(AnimationClip clip)
        {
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

        // 슬롯이 자리표시 그대로면 그 클립이 없는 종류 - 기본 공격이 없으면 그림 없는 유닛과 같이 즉시 피해·이동 정지 없음.
        // 이름 인덱서 대신 Override 목록을 훑는다 - 공용 컨트롤러에 없는 상태 이름이어도 조용히 "없음"이 되게.
        private static AnimationClip FindClip(RuntimeAnimatorController controller, string state)
        {
            if (controller is not AnimatorOverrideController aoc) return null;
            var placeholder = UnitAnimatorNames.PlaceholderClipName(state);
            aoc.GetOverrides(overrides);
            AnimationClip found = null;
            foreach (var pair in overrides)
            {
                if (pair.Key == null || pair.Key.name != placeholder) continue;
                found = pair.Value;
                break;
            }
            overrides.Clear();
            return found == null || found.name == placeholder ? null : found;
        }
    }
}
