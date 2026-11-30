using System;
using System.Collections.Generic;
using UnityEngine;

namespace Game.Core
{
    /// <summary>
    /// 유닛 종류 문자열 → 캐릭터 Override Controller(설계 126 §5.1). 키는 아군 직업("Warrior")과 적 타입("Marauder")을 함께 쓴다(설계 124 §5.2).
    /// 그림이 없는 종류는 null - 표시 쪽이 기존 도형으로 대체한다. 내용은 채택 내보내기가 채운다.
    /// 방향별 공격 클립은 Override 안의 슬롯(Attack_Left·Attack_Right)으로 두고, 항목에는 기본 공격 클립의 그림 방향만 적는다(설계 127 §5.1) -
    /// Override 에셋에는 값을 붙일 수 없기 때문.
    /// </summary>
    [CreateAssetMenu(menuName = "Game/Unit Animator Library")]
    public class UnitAnimatorLibrary : ScriptableObject
    {
        [Serializable]
        public class Entry
        {
            [SerializeField] private string unitKind;
            [SerializeField] private AnimatorOverrideController front;
            // 기본 공격 클립 그림 방향 - 직렬화 기본값 Front(설계 126에서 만든 검사·도적 항목은 반전 없음 그대로).
            [SerializeField] private UnitArtFacing attackFacing;
            // 원거리 투사체 그림과 발사 위치(설계 128 §5.5) - 화살 임포트 메뉴가 채운다. 근거리·그림 없는 종류는 비어 있다.
            [SerializeField] private Sprite projectileSprite;
            [SerializeField] private Vector2 projectileLaunchOffset;

            public string UnitKind => unitKind;
            public AnimatorOverrideController Front => front;
            public UnitArtFacing AttackFacing => attackFacing;
            public Sprite ProjectileSprite => projectileSprite;
            public Vector2 ProjectileLaunchOffset => projectileLaunchOffset;

            public Entry(string unitKind, AnimatorOverrideController front, UnitArtFacing attackFacing)
            {
                this.unitKind = unitKind;
                this.front = front;
                this.attackFacing = attackFacing;
            }

            /// <summary>내보내기가 항목을 새로 만들 때 기존 투사체 그림을 잃지 않게 옮겨 담는다.</summary>
            public void SetProjectile(Sprite sprite, Vector2 launchOffset)
            {
                projectileSprite = sprite;
                projectileLaunchOffset = launchOffset;
            }
        }

        [SerializeField] private List<Entry> entries = new();

        public IReadOnlyList<Entry> Entries => entries;

        public AnimatorOverrideController Find(string unitKind) => FindEntry(unitKind)?.Front;

        public Entry FindEntry(string unitKind)
        {
            if (string.IsNullOrEmpty(unitKind)) return null;
            foreach (var entry in entries)
                if (entry != null && entry.UnitKind == unitKind) return entry;
            return null;
        }

        public void SetEntries(List<Entry> newEntries) => entries = newEntries ?? new List<Entry>();
    }
}
