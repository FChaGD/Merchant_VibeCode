using System;
using System.Collections.Generic;

namespace Game.Core
{
    /// <summary>
    /// 기본값 채우기 메뉴(UnitVisualDefaultsFiller, 에디터)가 라이브러리 항목을 채울 계획 - 어떤 종류를 어떤 도형으로, 아이콘·대체 도형 중 무엇을 채울지(설계 130 §6.6).
    /// 에셋을 만지지 않는 순수 계산이라 EditMode로 검증한다(설계 130 검진 11번) - 메뉴는 이 계획대로 도형 에셋을 넣고 저장만 한다.
    /// 종류 → 도형 대응 표도 여기 한 곳에 둔다.
    /// </summary>
    public static class UnitVisualDefaultsPlan
    {
        public enum Shape { Square, Triangle, Circle, Pentagon, Hexagon, Diamond }

        // 표에 없는 종류(스탯 테이블에만 있는 새 직업·적 타입)의 기본 도형.
        public const Shape DefaultShape = Shape.Square;

        // 현행 도형 유지(설계 130 §6.6 표) - 아이콘과 대체 도형이 같은 모양, 색만 다르다(파랑 / 흰색).
        public static readonly IReadOnlyList<(string kind, Shape shape)> Defaults = new[]
        {
            ("Warrior", Shape.Square),
            ("Archer", Shape.Pentagon),
            ("ShieldBearer", Shape.Hexagon),
            ("Healer", Shape.Diamond), // 원은 시설이 쓴다
            ("Marauder", Shape.Square),
            ("Monster", Shape.Triangle),
            ("Adversary", Shape.Circle),
            (nameof(FormationUnitKind.Wagon), Shape.Triangle),
            (nameof(FormationUnitKind.Facility), Shape.Circle),
        };

        /// <summary>한 종류에 대한 채우기. FillIcon·FillPlaceholder 중 하나 이상이 참인 것만 계획에 들어간다.</summary>
        public readonly struct Fill
        {
            public Fill(string kind, Shape shape, bool isNewEntry, bool fillIcon, bool fillPlaceholder, bool isDefaultShape)
            {
                Kind = kind;
                Shape = shape;
                IsNewEntry = isNewEntry;
                FillIcon = fillIcon;
                FillPlaceholder = fillPlaceholder;
                IsDefaultShape = isDefaultShape;
            }

            public string Kind { get; }
            public Shape Shape { get; }
            public bool IsNewEntry { get; }
            public bool FillIcon { get; }
            public bool FillPlaceholder { get; }
            // 표에 없어 기본 도형으로 채운 종류 - 메뉴가 경고한다.
            public bool IsDefaultShape { get; }
        }

        /// <param name="existing">종류별 현재 항목 상태 - 항목이 없으면 exists false.</param>
        /// <param name="tableKinds">스탯 테이블의 직업·적 타입(빈 값·중복 허용).</param>
        public static List<Fill> Build(Func<string, (bool exists, bool hasIcon, bool hasPlaceholder)> existing, IEnumerable<string> tableKinds)
        {
            var fills = new List<Fill>();
            var known = new HashSet<string>();
            foreach (var (kind, shape) in Defaults)
            {
                known.Add(kind);
                Add(fills, existing, kind, shape, isDefaultShape: false);
            }
            if (tableKinds == null) return fills;
            foreach (var kind in tableKinds)
            {
                if (string.IsNullOrEmpty(kind) || !known.Add(kind)) continue;
                Add(fills, existing, kind, DefaultShape, isDefaultShape: true);
            }
            return fills;
        }

        private static void Add(List<Fill> fills, Func<string, (bool exists, bool hasIcon, bool hasPlaceholder)> existing, string kind, Shape shape, bool isDefaultShape)
        {
            var (exists, hasIcon, hasPlaceholder) = existing(kind);
            if (exists && hasIcon && hasPlaceholder) return;
            fills.Add(new Fill(kind, shape, !exists, !exists || !hasIcon, !exists || !hasPlaceholder, isDefaultShape));
        }
    }
}
