using System;
using System.Collections.Generic;

namespace Game.Core
{
    /// <summary>제시 창의 한 줄 - 같은 품목은 한 줄로 묶는다.</summary>
    public sealed class ProbeOfferItem
    {
        public string ItemId;
        public string Name;
        public int Count;
        /// <summary>의뢰 화물이면 그 의뢰 제목들. 아니면 비어 있다.</summary>
        public IReadOnlyList<string> Quests = Array.Empty<string>();
    }

    public sealed class ProbeOfferSources
    {
        /// <summary>개인 쪽 인벤토리(장비·소모품·개인 물품) - 숙소 화면과 같은 목록.</summary>
        public readonly List<(IInventoryReader Reader, IInventoryArrangement Arrangement)> Personal = new();
        /// <summary>마차 무역품. 선택적.</summary>
        public ITradeGoodsInventoryRepository Cargo;
        public ITradeGoodsCargoSettlement CargoSettlement;
        public IGoldSpender Gold;
        public Func<string, bool> IsGoldItem = _ => false;
        public Func<string, int> PriceOf = _ => 0;
        public IQuestCargoWarnings Quests;
    }

    /// <summary>정탐에서 제시할 수 있는 것의 목록과 넘겨주기(설계 177 §5). 넘기기 직전 보유 여부는 제거 시도 결과로 안다.</summary>
    public sealed class ProbeOfferService
    {
        private readonly ProbeOfferSources sources;
        private readonly EventCargoGoods cargo;   // 임시 보관 → 적재 순 제거 규칙을 이벤트와 같게

        public ProbeOfferService(ProbeOfferSources sources)
        {
            this.sources = sources;
            if (sources.Cargo != null && sources.CargoSettlement != null) cargo = new EventCargoGoods(sources.Cargo, sources.CargoSettlement, sources.IsGoldItem, null);
        }

        /// <summary>개인 + 적재 디냘.</summary>
        public int MaxMoney => sources.Gold?.OwnedGold ?? 0;

        /// <param name="valuableOnly">금전 제시 - 가격이 있는 것만.</param>
        public List<ProbeOfferItem> ListItems(bool valuableOnly)
        {
            var list = new List<ProbeOfferItem>();
            var byId = new Dictionary<string, ProbeOfferItem>();
            foreach (var (reader, _) in sources.Personal) foreach (var item in reader.Items) Add(item.Definition);
            if (cargo != null)
            {
                foreach (var item in sources.Cargo.Items) Add(item.Definition);
                foreach (var item in sources.CargoSettlement.StagedItems) Add(item.Definition);
            }
            return list;

            void Add(IInventoryItemDefinition definition)
            {
                if (sources.IsGoldItem(definition.Id) || (valuableOnly && sources.PriceOf(definition.Id) <= 0)) return;
                if (!byId.TryGetValue(definition.Id, out var row))
                {
                    byId[definition.Id] = row = new ProbeOfferItem { ItemId = definition.Id, Name = definition.DisplayName };
                    if (sources.Quests != null) row.Quests = sources.Quests.Describe(new[] { definition.Id });
                    list.Add(row);
                }
                row.Count++;
            }
        }

        /// <summary>상대가 받아들인 것을 넘긴다. 그 사이 없어졌으면 false이고 아무것도 바뀌지 않는다.</summary>
        public bool TryHandOver(ProbeOffer offer) => offer.Kind switch
        {
            ProbeOfferKind.Money => sources.Gold != null && sources.Gold.TrySpend(offer.Amount),
            ProbeOfferKind.Item => TryRemovePersonal(offer.ItemId) || (cargo != null && cargo.TryRemove(offer.ItemId, 1, out _, out var removed) && removed == 1),
            _ => true,
        };

        private bool TryRemovePersonal(string itemId)
        {
            foreach (var (reader, arrangement) in sources.Personal)
            {
                foreach (var item in reader.Items)
                {
                    if (item.Definition.Id == itemId) return arrangement.TryDiscard(new[] { item.InstanceId });
                }
            }
            return false;
        }
    }
}
