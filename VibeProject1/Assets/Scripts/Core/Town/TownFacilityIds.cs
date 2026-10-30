namespace Game.Core
{
    /// <summary>
    /// 마을 하위 시설 식별자(Docs/기획/시스템/24번 §3.2). 카테고리 소속·표시 순서·라벨은 TownFacilityCatalog가
    /// 한 곳에서 관리한다.
    /// </summary>
    public static class TownFacilityIds
    {
        public const string TradeGoodsMarket = "TradeGoodsMarket";
        public const string SpecialtyMarket = "SpecialtyMarket";
        public const string Pawnshop = "Pawnshop";
        public const string Inn = "Inn";
        public const string MercenaryContact = "MercenaryContact";
        public const string Tavern = "Tavern";
        public const string Blacksmith = "Blacksmith";
        public const string Stable = "Stable";
        public const string GeneralStore = "GeneralStore";
        public const string CityHall = "CityHall";
        public const string MerchantGuild = "MerchantGuild";
    }
}
