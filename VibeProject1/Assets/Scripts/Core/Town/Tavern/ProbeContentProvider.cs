using System.Collections.Generic;
using UnityEngine;

namespace Game.Core
{
    public interface IProbeContentReader
    {
        ProbeTable Table { get; }
    }

    /// <summary>아이템 기본 가격 조회 - 인벤토리 품목 정의에는 가격이 없어 "가치 있는 아이템"을 가릴 수 없다. 가격이 없으면 0.</summary>
    public interface IItemPriceReader
    {
        int PriceOf(string itemId);
    }

    /// <summary>정탐 표와 제시 창이 쓰는 아이템 가격의 Bootstrap 상주 조회자(설계 177 §3). 자산이 없으면 빈 표 - 주점에 상대가 없을 뿐이다.</summary>
    public class ProbeContentProvider : MonoBehaviour, IProbeContentReader, IItemPriceReader, IManagedComponent
    {
        [SerializeField] private ProbeTableAsset table;
        [SerializeField] private List<ItemDefinitionTableAsset> itemTables = new();

        private readonly ProbeTable empty = new();

        public ProbeTable Table => table != null ? table.Table : empty;

        public void RegisterSelf(IDependencyRegistrar registrar)
        {
            registrar.Register<IProbeContentReader>(this);
            registrar.Register<IItemPriceReader>(this);
        }

        public void ResolveDependencies(IDependencyResolver registrar)
        {
            if (table == null) Debug.LogWarning($"{nameof(ProbeContentProvider)}: 정탐 표가 연결되지 않아 주점에 대화 상대가 없다(Tools > Game > Build Bootstrap Scene).");
        }

        public int PriceOf(string itemId)
        {
            foreach (var items in itemTables) if (items != null && items.TryGetEntry(itemId, out var entry)) return entry.Price;
            return 0;
        }
    }
}
