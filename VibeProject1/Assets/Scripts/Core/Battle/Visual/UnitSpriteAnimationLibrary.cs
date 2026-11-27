using System;
using System.Collections.Generic;
using UnityEngine;

namespace Game.Core
{
    /// <summary>
    /// 유닛 종류 문자열 → 애니메이션 세트(설계 123 §5.1). 키는 아군 직업("Warrior")과 적 타입("Marauder")을 함께 쓴다(설계 124 §5.2) -
    /// 필드 이름 mercenaryClass는 직렬화 호환 때문에 그대로 둔다. 그림이 아직 없는 종류는 null을 돌려
    /// 표시 쪽이 기존 도형 표시로 대체하게 한다. 뒷모습은 생성 전이라 Front만 둔다 - 방향 전환 도입 시 Back 칸을 추가한다.
    /// </summary>
    [CreateAssetMenu(menuName = "Game/Unit Sprite Animation Library")]
    public class UnitSpriteAnimationLibrary : ScriptableObject
    {
        [Serializable]
        public class Entry
        {
            [SerializeField] private string mercenaryClass;
            [SerializeField] private UnitSpriteAnimationSet front;

            public string MercenaryClass => mercenaryClass;
            public UnitSpriteAnimationSet Front => front;

            public Entry(string mercenaryClass, UnitSpriteAnimationSet front)
            {
                this.mercenaryClass = mercenaryClass;
                this.front = front;
            }
        }

        [SerializeField] private List<Entry> entries = new();

        public IReadOnlyList<Entry> Entries => entries;

        public UnitSpriteAnimationSet Find(string mercenaryClass)
        {
            if (string.IsNullOrEmpty(mercenaryClass)) return null;
            foreach (var entry in entries)
                if (entry != null && entry.MercenaryClass == mercenaryClass) return entry.Front;
            return null;
        }

        public void SetEntries(List<Entry> newEntries) => entries = newEntries ?? new List<Entry>();
    }
}
