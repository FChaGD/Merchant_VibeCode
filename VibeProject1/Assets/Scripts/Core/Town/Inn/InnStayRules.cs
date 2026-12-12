using System.Collections.Generic;

namespace Game.Core
{
    /// <summary>
    /// 숙소 화면 제한(설계 149 §6). 첫날 밤의 "휴식만 누를 수 있는 숙소"(148 §3)를 별도 상태 없이 해금 키로 나타낸다 - 조건이 이력에서 계산되므로 따로 저장·초기화할 것이 없다.
    /// 해금 판정이 없으면 전부 열린 것으로 본다(현행 동작).
    /// </summary>
    public readonly struct InnStayRules
    {
        /// <summary>거짓이면 나가기·휴식 중단을 숨기고 랜덤 휴식 이벤트를 내지 않는다.</summary>
        public bool CanLeave { get; }
        /// <summary>거짓이면 1일 고정.</summary>
        public bool CanChangeDays { get; }

        private InnStayRules(bool canLeave, bool canChangeDays)
        {
            CanLeave = canLeave;
            CanChangeDays = canChangeDays;
        }

        public static InnStayRules Read(IUnlockReader unlocks)
            => unlocks == null ? new InnStayRules(true, true) : new InnStayRules(unlocks.IsUnlocked(UnlockKeys.InnLeave), unlocks.IsUnlocked(UnlockKeys.InnRestDays));

        /// <summary>물품 탭은 그 인벤토리가 해금돼야 보인다. 키가 없는 탭은 항상 보인다.</summary>
        public static bool IsTabVisible(string popupId, IUnlockReader unlocks)
        {
            var key = popupId switch
            {
                InventoryPopupIds.Equipment => UnlockKeys.InventoryEquipment,
                InventoryPopupIds.Consumable => UnlockKeys.InventoryConsumable,
                InventoryPopupIds.PersonalItem => UnlockKeys.InventoryPersonalItem,
                _ => null,
            };
            return key == null || unlocks == null || unlocks.IsUnlocked(key);
        }

        /// <summary>열 때 고를 탭 - 기본 탭이 잠겼으면 보이는 첫 탭, 전부 잠겼으면 -1.</summary>
        public static int PickTab(IReadOnlyList<string> popupIds, int defaultIndex, IUnlockReader unlocks)
        {
            if (IsTabVisible(popupIds[defaultIndex], unlocks)) return defaultIndex;
            for (var i = 0; i < popupIds.Count; i++) if (IsTabVisible(popupIds[i], unlocks)) return i;
            return -1;
        }
    }
}
