using System;
using System.Collections.Generic;
using System.Linq;

namespace Game.Core
{
    /// <summary>지금 물어볼 수 있는 키워드 하나와 물어볼 상대들.</summary>
    public sealed class JournalKeyword
    {
        public string Id { get; }
        public string Name { get; }
        public IReadOnlyList<string> Askees { get; }
        public JournalKeyword(string id, string name, IReadOnlyList<string> askees) { Id = id; Name = name; Askees = askees; }
    }

    /// <summary>대화 대상들이 가진 키워드를 키워드별로 모은다(설계 159 §4.3). 대화 목록과 같은 상태를 읽어 얻고 잃는 시점이 어긋나지 않는다.</summary>
    public static class JournalKeywordSource
    {
        public static IReadOnlyList<JournalKeyword> Collect(IReadOnlyList<TalkTarget> targets, IPlayerTalkStateReader state, Func<string, string> nameOf)
        {
            var askees = new Dictionary<string, List<string>>();
            var orders = new Dictionary<string, int>();
            foreach (var target in targets)
            {
                foreach (var held in state.KeywordsOf(target.Id))
                {
                    if (!askees.TryGetValue(held.KeywordId, out var names))
                    {
                        askees[held.KeywordId] = names = new List<string>();
                        orders[held.KeywordId] = held.Order;
                    }
                    names.Add(target.Name);
                    orders[held.KeywordId] = Math.Min(orders[held.KeywordId], held.Order);
                }
            }
            return askees.OrderBy(p => orders[p.Key]).Select(p => new JournalKeyword(p.Key, nameOf(p.Key) ?? p.Key, p.Value)).ToList();
        }
    }
}
