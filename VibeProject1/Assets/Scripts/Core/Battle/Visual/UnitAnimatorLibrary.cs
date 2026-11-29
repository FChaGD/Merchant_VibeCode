using System;
using System.Collections.Generic;
using UnityEngine;

namespace Game.Core
{
    /// <summary>
    /// 유닛 종류 문자열 → 캐릭터 Override Controller(설계 126 §5.1). 키는 아군 직업("Warrior")과 적 타입("Marauder")을 함께 쓴다(설계 124 §5.2).
    /// 그림이 없는 종류는 null - 표시 쪽이 기존 도형으로 대체한다. 내용은 채택 내보내기가 채운다.
    /// 지금은 앞모습만 둔다 - 공격 방향(설계 127)이 모습·방향별 칸을 이 항목에 추가한다.
    /// </summary>
    [CreateAssetMenu(menuName = "Game/Unit Animator Library")]
    public class UnitAnimatorLibrary : ScriptableObject
    {
        [Serializable]
        public class Entry
        {
            [SerializeField] private string unitKind;
            [SerializeField] private AnimatorOverrideController front;

            public string UnitKind => unitKind;
            public AnimatorOverrideController Front => front;

            public Entry(string unitKind, AnimatorOverrideController front)
            {
                this.unitKind = unitKind;
                this.front = front;
            }
        }

        [SerializeField] private List<Entry> entries = new();

        public IReadOnlyList<Entry> Entries => entries;

        public AnimatorOverrideController Find(string unitKind)
        {
            if (string.IsNullOrEmpty(unitKind)) return null;
            foreach (var entry in entries)
                if (entry != null && entry.UnitKind == unitKind) return entry.Front;
            return null;
        }

        public void SetEntries(List<Entry> newEntries) => entries = newEntries ?? new List<Entry>();
    }
}
