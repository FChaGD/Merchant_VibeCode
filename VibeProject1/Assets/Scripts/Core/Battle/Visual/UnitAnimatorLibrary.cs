using System;
using System.Collections.Generic;
using UnityEngine;

namespace Game.Core
{
    /// <summary>
    /// 유닛 종류 문자열 → 캐릭터 Override Controller(설계 126 §5.1). 키는 아군 직업("Warrior")과 적 타입("Marauder")을 함께 쓴다(설계 124 §5.2).
    /// 그림(front)이 없는 종류는 null - 표시 쪽이 같은 항목의 그림 대체 도형을 쓴다. 그림은 채택 내보내기가 채운다.
    /// 방향별 클립은 Override 안의 슬롯(Idle/Walk/Attack × _Left·_Right)으로 두고, 항목에는 상태별 기본 클립의 그림 방향만 적는다(설계 127 §5.1, 129 §5.1) -
    /// Override 에셋에는 값을 붙일 수 없기 때문.
    /// 유닛 종류의 시각 정의는 이 항목 하나다(설계 130) - 아이콘 에셋(목록·팔레트)과 그림 대체 도형(그림이 없을 때 그림 자리)도 여기에 둔다.
    /// 그림이 없는 종류(방패병·괴수·적대자·마차·시설)도 항목을 갖고 front만 비어 있다. 빈 값은 기본값 채우기 메뉴(UnitVisualDefaultsFiller)가 채운다.
    /// </summary>
    [CreateAssetMenu(menuName = "Game/Unit Animator Library")]
    public class UnitAnimatorLibrary : ScriptableObject
    {
        [Serializable]
        public class Entry
        {
            [SerializeField] private string unitKind;
            [SerializeField] private AnimatorOverrideController front;
            // 기본 공격 클립 그림 방향 - 직렬화 기본값 Front(설계 126에서 만든 검사·도적 항목은 반전 없음 그대로). 필드 이름은 기존 값 보존을 위해 유지.
            [SerializeField] private UnitArtFacing attackFacing;
            // 기본 대기·걷기 클립 그림 방향(설계 129 §5.1) - 직렬화 기본값 Front라 기존 항목은 반전 없음 그대로.
            [SerializeField] private UnitArtFacing idleFacing;
            [SerializeField] private UnitArtFacing walkFacing;
            // 원거리 투사체 그림과 발사 위치(설계 128 §5.5) - 화살 임포트 메뉴가 채운다. 근거리·그림 없는 종류는 비어 있다.
            [SerializeField] private Sprite projectileSprite;
            [SerializeField] private Vector2 projectileLaunchOffset;
            // 아이콘 에셋(설계 130 §6.1) - 완성 색 그대로 표시한다(색을 곱하지 않음). 실제 아트로 바뀌어도 색이 어긋나지 않게.
            [SerializeField] private Sprite icon;
            // 그림 대체 도형 - 흰색, 표시 쪽이 색을 곱한다(정비창 파랑·전투 진영 색). 아이콘과 따로 둬 아이콘을 아트로 바꿔도 그림 자리는 도형 유지.
            [SerializeField] private Sprite artPlaceholder;
            // 외형 후보(설계 150 §6.1) - 이 종류의 유닛이 대신 쓸 수 있는 그림 전용 항목 이름. 자기 자신은 적지 않아도 항상 후보다.
            // 적 타입을 늘리지 않고 그림만 여러 벌 두기 위한 것 - 능력치·퀘스트는 원래 종류 이름을 쓴다.
            [SerializeField] private List<string> variantKinds = new();

            public string UnitKind => unitKind;
            public AnimatorOverrideController Front => front;
            public UnitArtFacing AttackFacing => attackFacing;
            public UnitArtFacings Facings => new(idleFacing, walkFacing, attackFacing);
            public Sprite ProjectileSprite => projectileSprite;
            public Vector2 ProjectileLaunchOffset => projectileLaunchOffset;
            public Sprite Icon => icon;
            public Sprite ArtPlaceholder => artPlaceholder;
            public IReadOnlyList<string> VariantKinds => variantKinds;

            public Entry(string unitKind, AnimatorOverrideController front, UnitArtFacings facings)
            {
                this.unitKind = unitKind;
                this.front = front;
                idleFacing = facings.Idle;
                walkFacing = facings.Walk;
                attackFacing = facings.Attack;
            }

            /// <summary>화살 그림 임포트 메뉴(UnitProjectileImporter)가 채운다.</summary>
            public void SetProjectile(Sprite sprite, Vector2 launchOffset)
            {
                projectileSprite = sprite;
                projectileLaunchOffset = launchOffset;
            }

            internal void SetArt(AnimatorOverrideController newFront, UnitArtFacings facings)
            {
                front = newFront;
                idleFacing = facings.Idle;
                walkFacing = facings.Walk;
                attackFacing = facings.Attack;
            }

            public void SetVariantKinds(IEnumerable<string> kinds) => variantKinds = new List<string>(kinds);

            /// <summary>기본값 채우기 메뉴가 빈 값을 채운다.</summary>
            public void SetPlaceholders(Sprite newIcon, Sprite newArtPlaceholder)
            {
                icon = newIcon;
                artPlaceholder = newArtPlaceholder;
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

        /// <summary>
        /// 채택 내보내기용 - 그림(Override)과 그림 방향만 바꾼다. 기존 항목은 그 자리에서 고쳐 화살 그림·아이콘·그림 대체 도형 등 다른 값이
        /// 그대로 남는다(설계 130 후속). 예전에는 항목을 새로 만들며 값을 하나씩 옮겨 담아, 필드가 늘 때마다 옮길 줄을 빠뜨릴 위험이 있었다.
        /// 없는 종류면 새 항목을 종류 이름 순서로 끼운다.
        /// </summary>
        public void SetArt(string unitKind, AnimatorOverrideController front, UnitArtFacings facings)
        {
            var entry = FindEntry(unitKind);
            if (entry != null)
            {
                entry.SetArt(front, facings);
                return;
            }
            entries.RemoveAll(e => e == null);
            entries.Add(new Entry(unitKind, front, facings));
            entries.Sort((a, b) => string.CompareOrdinal(a.UnitKind, b.UnitKind));
        }
    }
}
