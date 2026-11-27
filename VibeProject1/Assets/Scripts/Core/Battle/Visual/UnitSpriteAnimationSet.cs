using System.Collections.Generic;
using UnityEngine;

namespace Game.Core
{
    /// <summary>
    /// 한 캐릭터·한 모습(앞/뒤)의 클립 묶음(설계 123 §5.1). 내용은 가져오기 메뉴(UnitAnimationImporter)가 ArtSource 타이밍 파일로부터
    /// 다시 만든다 - 인스펙터에서 직접 고치면 다음 가져오기에 덮어써지므로 타이밍은 ArtSource 쪽에서 고친다.
    /// </summary>
    [CreateAssetMenu(menuName = "Game/Unit Sprite Animation Set")]
    public class UnitSpriteAnimationSet : ScriptableObject
    {
        [SerializeField] private List<UnitSpriteClip> clips = new();

        public IReadOnlyList<UnitSpriteClip> Clips => clips;

        public UnitSpriteClip Find(string clipName)
        {
            if (string.IsNullOrEmpty(clipName)) return null;
            foreach (var clip in clips)
                if (clip != null && clip.Name == clipName) return clip;
            return null;
        }

        /// <summary>공격 클립에서 판정용 타이밍 값만 뽑는다 - 진영 생성부가 시뮬레이션 유닛에 넘긴다. 세트·공격 클립이 없으면 기본값(즉시 피해).</summary>
        public static UnitAttackTiming AttackTimingOf(UnitSpriteAnimationSet set)
        {
            var clip = set != null ? set.Find(UnitSpriteClipNames.Attack) : null;
            return clip == null ? default : new UnitAttackTiming(clip.SecondsUntilFirstEvent, clip.TotalSeconds);
        }

        public void SetClips(List<UnitSpriteClip> newClips) => clips = newClips ?? new List<UnitSpriteClip>();
    }
}
