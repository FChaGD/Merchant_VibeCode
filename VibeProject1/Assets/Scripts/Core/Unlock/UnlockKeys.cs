using System.Collections.Generic;
using System.Linq;

namespace Game.Core
{
    /// <summary>
    /// 해금 단위 키(설계 137 §4.1). 테이블 Key 열과 1:1이다 - 임포터가 양쪽 누락·초과를 검사한다. 시설 키는 TownFacilityCatalog에서 파생해
    /// 시설이 늘어도 여기를 고치지 않는다. 패널은 소속 키 중 하나라도 해금되면 보인다(§4.2).
    /// </summary>
    public static class UnlockKeys
    {
        public const string Departure = "Departure";
        public const string Formation = "Formation";
        public const string Tactics = "Tactics";
        public const string ManualTalk = "ManualTalk";
        public const string MovementGauge = "MovementGauge";
        public const string CurrencyGold = "Currency.Gold";
        public const string CurrencyWagonCount = "Currency.WagonCount";
        public const string CurrencyUnitCount = "Currency.UnitCount";
        public const string CurrencyReputation = "Currency.Reputation";
        public const string Date = "Date";
        public const string InventoryTradeGoods = "Inventory.TradeGoods";
        public const string InventoryEquipment = "Inventory.Equipment";
        public const string InventoryConsumable = "Inventory.Consumable";
        public const string InventoryPersonalItem = "Inventory.PersonalItem";
        public const string MenuInfoTab = "Menu.InfoTab";
        public const string MenuKnowledgeTab = "Menu.KnowledgeTab";
        /// <summary>숙소 나가기·휴식 중단(설계 149 §6) - 잠겨 있으면 하루 강제 휴식.</summary>
        public const string InnLeave = "Inn.Leave";
        /// <summary>휴식 일수 조절 - 잠겨 있으면 1일 고정.</summary>
        public const string InnRestDays = "Inn.RestDays";
        /// <summary>디냘 변환 창(설계 149 §5.1).</summary>
        public const string GoldConversion = "GoldConversion";

        public const string PanelCurrency = "CurrencyPanel";
        public const string PanelInventoryShortcuts = "InventoryShortcuts";

        private const string FacilityPrefix = "Facility.";

        public static string Facility(string facilityId) => FacilityPrefix + facilityId;
        public static bool IsFacility(string key) => key != null && key.StartsWith(FacilityPrefix, System.StringComparison.Ordinal);

        private static readonly string[] CurrencyKeys = { CurrencyGold, CurrencyWagonCount, CurrencyUnitCount, CurrencyReputation };
        private static readonly string[] InventoryKeys = { InventoryTradeGoods, InventoryEquipment, InventoryConsumable, InventoryPersonalItem };

        public static readonly IReadOnlyList<string> All = new[] { Departure, Formation, Tactics, ManualTalk, MovementGauge }
            .Concat(CurrencyKeys)
            .Append(Date)
            .Concat(InventoryKeys)
            .Concat(TownFacilityCatalog.AllFacilityIds.Select(Facility))
            .Concat(new[] { MenuInfoTab, InnLeave, InnRestDays, GoldConversion, MenuKnowledgeTab })
            .ToArray();

        public static IReadOnlyList<string> KeysOfPanel(string panel) => panel switch
        {
            PanelCurrency => CurrencyKeys,
            PanelInventoryShortcuts => InventoryKeys,
            _ => System.Array.Empty<string>(),
        };

        public static bool IsKnownPanel(string panel) => panel == PanelCurrency || panel == PanelInventoryShortcuts;
    }
}
