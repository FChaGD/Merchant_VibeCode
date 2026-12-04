using UnityEngine;

namespace Game.Core
{
    /// <summary>
    /// 사물 그림 조회(설계 141 §7) - `item:아이템Id`는 아이템 테이블 아이콘, `wagon:종류Id`는 마차 아이콘. 마차 아이콘은 종류 구분 없이 마차 공용 아이콘이다(현행 아이콘 계약).
    /// </summary>
    public static class OpeningObjectSprites
    {
        public static Sprite Of(string id, IItemCatalogReader items, ICaravanAssetIconReader wagonIcons)
        {
            if (string.IsNullOrEmpty(id)) return null;
            if (id.StartsWith(SpeakerPresentation.ItemPrefix))
            {
                return items != null && items.TryGetDefinition(id.Substring(SpeakerPresentation.ItemPrefix.Length), out var def) ? def.Icon : null;
            }
            if (id.StartsWith(SpeakerPresentation.WagonPrefix)) return wagonIcons?.GetKindIcon(FormationUnitKind.Wagon);
            return null;
        }
    }
}
