using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Shape = Game.Core.UnitVisualDefaultsPlan.Shape;

namespace Game.Core.Editor.Art
{
    /// <summary>
    /// 기본값 채우기 메뉴 - 유닛 종류별 시각 정의 항목을 라이브러리에 보장하고 비어 있는 아이콘·그림 대체 도형만 채운다(설계 130 §6.6).
    /// 어떤 종류를 어떤 도형으로 채울지는 런타임 순수 계산(UnitVisualDefaultsPlan)이 정하고(EditMode 테스트), 이 메뉴는 도형 에셋을 넣고 저장만 한다.
    /// 사용자가 인스펙터에서 바꾼 값(실제 아이콘 아트 등)은 덮어쓰지 않는다. 그림(front)은 채택 내보내기가 채운다.
    /// 스탯 테이블에만 있는 종류(새 직업·적 타입)는 기본 도형(□)으로 채우고 경고한다.
    /// Build Bootstrap·Build Battle Test Scene이 호출하므로 따로 실행할 일은 드물다.
    /// </summary>
    public static class UnitVisualDefaultsFiller
    {
        [MenuItem("Tools/Game/Art/Fill Unit Visual Defaults")]
        public static UnitAnimatorLibrary Fill()
        {
            var library = UnitAnimationExporter.LoadOrCreateLibrary();
            var plan = UnitVisualDefaultsPlan.Build(kind =>
            {
                var entry = library.FindEntry(kind);
                return (entry != null, entry?.Icon != null, entry?.ArtPlaceholder != null);
            }, TableKinds());
            if (plan.Count == 0) return library;

            var entries = library.Entries.Where(e => e != null).ToList();
            foreach (var fill in plan)
            {
                var entry = entries.FirstOrDefault(e => e.UnitKind == fill.Kind);
                if (entry == null)
                {
                    entry = new UnitAnimatorLibrary.Entry(fill.Kind, null, default);
                    entries.Add(entry);
                }
                entry.SetPlaceholders(fill.FillIcon ? Icon(fill.Shape) : entry.Icon, fill.FillPlaceholder ? White(fill.Shape) : entry.ArtPlaceholder);
            }
            library.SetEntries(entries.OrderBy(e => e.UnitKind, StringComparer.Ordinal).ToList());
            EditorUtility.SetDirty(library);
            AssetDatabase.SaveAssets();
            Debug.Log($"[유닛 시각 정의] 채운 항목: {string.Join(", ", plan.Select(f => f.Kind))}");
            var defaulted = plan.Where(f => f.IsDefaultShape).Select(f => f.Kind).ToList();
            if (defaulted.Count > 0)
                Debug.LogWarning($"[유닛 시각 정의] 도형 표에 없는 종류를 기본 도형(□)으로 채웠다: {string.Join(", ", defaulted)} - 필요하면 라이브러리 항목에서 아이콘·대체 도형을 바꿔라.");
            return library;
        }

        // 스탯 테이블의 직업·적 타입. 테이블이 없으면(새 프로젝트) 비어 있다.
        private static IEnumerable<string> TableKinds()
        {
            var characters = AssetDatabase.LoadAssetAtPath<CharacterStatsTableAsset>(TableAssetPaths.CharacterStatsTable);
            if (characters != null) foreach (var entry in characters.Entries) yield return entry.MercenaryClass;
            var enemies = AssetDatabase.LoadAssetAtPath<EnemyStatsTableAsset>(TableAssetPaths.EnemyStatsTable);
            if (enemies != null) foreach (var entry in enemies.Entries) yield return entry.EnemyType;
        }

        private static Sprite Icon(Shape shape) => shape switch
        {
            Shape.Triangle => FormationPlaceholderIcons.GetOrCreateTriangle(),
            Shape.Circle => FormationPlaceholderIcons.GetOrCreateCircle(),
            Shape.Pentagon => FormationPlaceholderIcons.GetOrCreatePentagon(),
            Shape.Hexagon => FormationPlaceholderIcons.GetOrCreateHexagon(),
            Shape.Diamond => FormationPlaceholderIcons.GetOrCreateDiamond(),
            _ => FormationPlaceholderIcons.GetOrCreateSquare(),
        };

        private static Sprite White(Shape shape) => shape switch
        {
            Shape.Triangle => FormationPlaceholderIcons.GetOrCreateWhiteTriangle(),
            Shape.Circle => FormationPlaceholderIcons.GetOrCreateWhiteCircle(),
            Shape.Pentagon => FormationPlaceholderIcons.GetOrCreateWhitePentagon(),
            Shape.Hexagon => FormationPlaceholderIcons.GetOrCreateWhiteHexagon(),
            Shape.Diamond => FormationPlaceholderIcons.GetOrCreateWhiteDiamond(),
            _ => FormationPlaceholderIcons.GetOrCreateWhiteSquare(),
        };
    }
}
