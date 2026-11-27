using System;
using UnityEngine;

namespace Game.Core
{
    /// <summary>
    /// 스프라이트 애니메이션 한 동작(설계 123 §5.1). 프레임마다 표시 시간이 달라 카툰 타이밍(핵심 포즈 머무름·중간 생략)을 그대로 담는다.
    /// 같은 프레임을 여러 번 쓰는 타이밍은 Frames에 같은 스프라이트를 반복해 담는다.
    /// Loop=false는 공격처럼 한 번 재생 후 복귀하는 동작, EventFrames는 클립 프레임 배열 인덱스(0부터)로 적은 "칼이 닿는 프레임"이다
    /// (설계 123 §4에서 미리 둔 칸, 설계 124에서 사용 시작).
    /// </summary>
    [Serializable]
    public class UnitSpriteClip
    {
        [SerializeField] private string name;
        [SerializeField] private Sprite[] frames;
        [SerializeField] private float[] frameSeconds;
        [SerializeField] private bool loop = true;
        [SerializeField] private int[] eventFrames = Array.Empty<int>();

        public string Name => name;
        public Sprite[] Frames => frames;
        public float[] FrameSeconds => frameSeconds;
        public bool Loop => loop;
        public int[] EventFrames => eventFrames;
        public int FrameCount => frames == null ? 0 : frames.Length;

        public float TotalSeconds
        {
            get
            {
                var total = 0f;
                if (frameSeconds != null)
                    foreach (var s in frameSeconds) total += s;
                return total;
            }
        }

        /// <summary>
        /// 첫 이벤트 프레임(공격의 타격 프레임)이 시작되기까지 걸리는 시간 - 시뮬레이션이 이 값만큼 피해를 늦춰 화면의 타격 프레임과
        /// 맞춘다(설계 124 §4 A안). 이벤트가 없거나 범위 밖이면 0(즉시 피해, 그림 없는 유닛과 같음).
        /// </summary>
        public float SecondsUntilFirstEvent
        {
            get
            {
                if (eventFrames == null || eventFrames.Length == 0 || frameSeconds == null) return 0f;
                var index = eventFrames[0];
                if (index <= 0 || index >= frameSeconds.Length) return 0f;
                var total = 0f;
                for (var i = 0; i < index; i++) total += frameSeconds[i];
                return total;
            }
        }

        public UnitSpriteClip(string name, Sprite[] frames, float[] frameSeconds, bool loop, int[] eventFrames = null)
        {
            if (frames == null || frameSeconds == null || frames.Length != frameSeconds.Length)
                throw new ArgumentException("frames와 frameSeconds 길이가 같아야 한다");
            this.name = name;
            this.frames = frames;
            this.frameSeconds = frameSeconds;
            this.loop = loop;
            this.eventFrames = eventFrames ?? Array.Empty<int>();
        }
    }

    /// <summary>클립 이름 상수 - 동작은 고정 필드가 아니라 이름으로 찾는다(설계 123 §4).</summary>
    public static class UnitSpriteClipNames
    {
        public const string Idle = "Idle";
        // 이동 상태 이름 - 실제 그림은 달리기(설계 125 §5.3). 이름은 import.txt·세트 데이터 호환을 위해 유지.
        public const string Walk = "Walk";
        public const string Attack = "Attack";
    }
}
