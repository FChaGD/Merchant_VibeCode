namespace Game.Core
{
    /// <summary>
    /// 이벤트 개인 물품 지급(설계 140 §4) - 개수만큼 빈자리를 찾아(회전 허용) 넣는다. 자리가 없으면 넣지 않는다(임시 보관 등 부족 처리는 116 이연).
    /// 무역품(EventCargoGoods)과 달리 넘침·정리 화면이 없어 따로 둔다.
    /// </summary>
    public sealed class EventPersonalItems
    {
        private readonly IInventoryRepository inventory;
        private readonly IItemCatalogReader catalog;

        public EventPersonalItems(IInventoryRepository inventory, IItemCatalogReader catalog)
        {
            this.inventory = inventory;
            this.catalog = catalog;
        }

        /// <summary>없는 품목이면 false. 있으면 true와 넣은 개수(자리 부족이면 count보다 적다).</summary>
        public bool TryAdd(string itemId, int count, out string name, out int placed)
        {
            name = null;
            placed = 0;
            if (!catalog.TryGetDefinition(itemId, out var definition)) return false;
            name = definition.DisplayName;
            for (var i = 0; i < count; i++)
            {
                if (!InventoryAutoSorter.TryFindSlot(inventory.Sections, inventory.Items, definition, allowRotation: true, out var sectionId, out var position, out var turns)) break;
                if (!inventory.TryPlaceItem(definition, position, out _, turns, sectionId)) break;
                placed++;
            }
            return true;
        }
    }
}
