using System;
using System.Collections.Generic;

namespace Game.Core
{
    /// <summary>AnimationClip 스프라이트 키 하나 - 원본 프레임 번호(1부터)와 키 시각(초).</summary>
    public readonly struct UnitClipKey
    {
        public int SourceFrame { get; }
        public float Time { get; }

        public UnitClipKey(int sourceFrame, float time)
        {
            SourceFrame = sourceFrame;
            Time = time;
        }
    }

    /// <summary>
    /// 카툰 타이밍(원본 프레임:표시 시간 목록)을 AnimationClip 키 배열로 바꾸는 규칙(설계 126 §5.2). 에디터 내보내기가 쓰지만
    /// 키·타격 시각 계산은 순수 규칙이라 Game.Core에 두고 EditMode로 검증한다(테스트 어셈블리가 에디터 어셈블리를 참조하지 않는다).
    /// - 마지막 프레임도 자기 시간만큼 보여야 하므로 클립 끝에 같은 프레임 키를 한 번 더 둔다 - 안 두면 클립 길이가
    ///   마지막 프레임 시간만큼 짧아져 공격 길이(시뮬레이션의 이동 정지 시간)가 줄어든다.
    /// - Unity는 스프라이트(오브젝트 참조) 커브의 마지막 키를 한 프레임(1/frameRate) 더 보여 주는 것으로 클립 길이를 잡는다
    ///   (2026-11-29 테스트로 확인: 끝 키 0.8초 → length 0.8167). 그래서 끝 키를 "전체 길이 - 1프레임"에 둬 clip.length = 타이밍 합계로 맞춘다.
    /// - 타격 시각은 타격 프레임이 타이밍에서 처음 나오는 위치의 시작 - 같은 원본 프레임을 여러 번 쓰는 타이밍이 있다.
    /// </summary>
    public sealed class UnitClipTimeline
    {
        public IReadOnlyList<UnitClipKey> Keys { get; }
        public float Length { get; }
        // 타격 프레임이 없으면 -1.
        public float HitTime { get; }

        private UnitClipTimeline(IReadOnlyList<UnitClipKey> keys, float length, float hitTime)
        {
            Keys = keys;
            Length = length;
            HitTime = hitTime;
        }

        /// <param name="hitSourceFrame">타격 원본 프레임 번호, 0이면 없음. 타이밍에 없는 번호면 ArgumentException - 조용히 즉시 피해로 돌아가지 않게.</param>
        /// <param name="frameRate">클립 frameRate - 끝 키 보정에 쓴다.</param>
        public static UnitClipTimeline Build(IReadOnlyList<(int frame, float seconds)> seq, int hitSourceFrame, float frameRate)
        {
            if (seq == null || seq.Count == 0) throw new ArgumentException("타이밍이 비어 있다");

            var keys = new List<UnitClipKey>(seq.Count + 1);
            var time = 0f;
            var hitTime = -1f;
            foreach (var (frame, seconds) in seq)
            {
                if (hitSourceFrame > 0 && hitTime < 0f && frame == hitSourceFrame) hitTime = time;
                keys.Add(new UnitClipKey(frame, time));
                time += seconds;
            }
            if (hitSourceFrame > 0 && hitTime < 0f) throw new ArgumentException($"타격 프레임 {hitSourceFrame}이 타이밍에 없다");

            if (frameRate <= 0f) throw new ArgumentException("frameRate는 0보다 커야 한다");
            // 마지막 프레임 시간이 한 프레임 이하면 끝 키 없이도 그 한 프레임만큼 보인다.
            var endKeyTime = time - 1f / frameRate;
            if (endKeyTime > keys[keys.Count - 1].Time) keys.Add(new UnitClipKey(seq[seq.Count - 1].frame, endKeyTime));
            return new UnitClipTimeline(keys, time, hitTime);
        }
    }
}
