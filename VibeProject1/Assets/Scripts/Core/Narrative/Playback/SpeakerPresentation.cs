using System;
using UnityEngine;

namespace Game.Core
{
    /// <summary>
    /// 화자 표시(설계 88 §5.2). 이름은 캐릭터 테이블·외부 인물 순으로 찾고(조회 함수는 소유자가 넘긴다), 못 찾으면 Id를 그대로 보여 준다 - 빈 이름 칸보다
    /// 대본 오류를 드러내기 쉽다. 색은 Placeholder 스탠딩용으로 Id에서 결정한다(같은 인물 = 같은 색).
    /// </summary>
    public sealed class SpeakerPresentation
    {
        private const float Saturation = 0.45f;
        private const float Brightness = 0.85f;

        /// <summary>그림 키 값 '그림 없이 이름만'(설계 140 §5.4) - 자리를 비우고 말풍선 이름만 보인다.</summary>
        public const string NoPortrait = "None";

        private readonly Func<string, string> nameOf;
        /// <summary>사물 그림 대상 접두사(설계 141 §7) - `stand center item:아이템Id`·`wagon:마차종류Id`. 말하지 않는 그림이라 이름이 없다.</summary>
        public const string ItemPrefix = "item:";
        public const string WagonPrefix = "wagon:";

        private readonly Func<string, string> portraitKeyOf;
        private readonly Func<string, Sprite> spriteOf;

        public SpeakerPresentation(Func<string, string> nameOf, Func<string, string> portraitKeyOf = null, Func<string, Sprite> spriteOf = null)
        {
            this.nameOf = nameOf;
            this.portraitKeyOf = portraitKeyOf;
            this.spriteOf = spriteOf;
        }

        public static bool IsObject(string id) => id != null && (id.StartsWith(ItemPrefix, StringComparison.Ordinal) || id.StartsWith(WagonPrefix, StringComparison.Ordinal));

        /// <summary>직접 그릴 그림(사물 아이콘). 없으면 null.</summary>
        public Sprite SpriteOf(string speakerId) => string.IsNullOrEmpty(speakerId) ? null : spriteOf?.Invoke(speakerId);

        /// <summary>인물 그림 키. 빈칸이면 Placeholder 색 사각형.</summary>
        public string PortraitKeyOf(string speakerId)
            => string.IsNullOrEmpty(speakerId) ? string.Empty : portraitKeyOf?.Invoke(speakerId) ?? string.Empty;

        public bool HasNoPortrait(string speakerId) => PortraitKeyOf(speakerId) == NoPortrait;

        public string NameOf(string speakerId)
        {
            if (string.IsNullOrEmpty(speakerId) || IsObject(speakerId)) return string.Empty;
            var name = nameOf?.Invoke(speakerId);
            return string.IsNullOrEmpty(name) ? speakerId : name;
        }

        // string.GetHashCode는 실행마다 달라질 수 있어 FNV-1a로 직접 계산한다 - 같은 인물이 상행마다 다른 색이 되지 않게.
        public static Color ColorOf(string speakerId)
        {
            unchecked
            {
                uint hash = 2166136261;
                foreach (var c in speakerId ?? string.Empty)
                {
                    hash ^= c;
                    hash *= 16777619;
                }
                return Color.HSVToRGB(hash % 360 / 360f, Saturation, Brightness);
            }
        }
    }
}
